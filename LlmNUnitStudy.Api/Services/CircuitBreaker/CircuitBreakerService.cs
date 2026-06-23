using LlmNUnitStudy.Api.Exceptions;
using LlmNUnitStudy.Api.Gateways.Notifications;
using Polly;
using Polly.CircuitBreaker;
using Polly.Registry;

namespace LlmNUnitStudy.Api.Services.CircuitBreaker;

public record CircuitBreakerResult(bool Delivered, bool BrokeCircuit, CircuitBreakerState CurrentState);

public interface ICircuitBreakerService
{
    CircuitBreakerState CurrentState { get; }
    Task<CircuitBreakerResult> NotifyAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}

public class CircuitBreakerService : ICircuitBreakerService
{
    public const string PipelineKey = "circuit-breaker-pipeline";

    private readonly INotificationGateway notificationGateway;
    private readonly ICircuitBreakerStateHolder stateHolder;
    private readonly ResiliencePipeline pipeline;

    public CircuitBreakerService(INotificationGateway notificationGateway, ICircuitBreakerStateHolder stateHolder, ResiliencePipelineProvider<string> pipelineProvider)
    {
        this.notificationGateway = notificationGateway;
        this.stateHolder = stateHolder;
        this.pipeline = pipelineProvider.GetPipeline(PipelineKey);
    }

    public CircuitBreakerState CurrentState => stateHolder.CurrentState;

    public async Task<CircuitBreakerResult> NotifyAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        if (MessageIsInvalid(message))
        {
            return new CircuitBreakerResult(Delivered: false, BrokeCircuit: false, CurrentState: CurrentState);
        }

        try
        {
            var delivered = await pipeline.ExecuteAsync(ct => new ValueTask<bool>(notificationGateway.SendNotificationAsync(message, ct)), cancellationToken);
            
            return new CircuitBreakerResult(Delivered: delivered, BrokeCircuit: false, CurrentState: CurrentState);
        }
        catch (BrokenCircuitException)
        {
            return new CircuitBreakerResult(Delivered: false, BrokeCircuit: true, CurrentState: CurrentState);
        }
        catch (TransientException)
        {
            return new CircuitBreakerResult(Delivered: false, BrokeCircuit: false, CurrentState: CurrentState);
        }
    }

    private static bool MessageIsInvalid(NotificationMessage message) =>
        message is null
        || string.IsNullOrWhiteSpace(message.Recipient)
        || string.IsNullOrWhiteSpace(message.Subject)
        || string.IsNullOrWhiteSpace(message.Body);
}