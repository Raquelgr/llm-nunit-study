using LlmNUnitStudy.Api.Exceptions;
using LlmNUnitStudy.Api.Gateways.Orders;
using Polly;
using Polly.Registry;

namespace LlmNUnitStudy.Api.Services.Retry;

public record RetryResult(bool Success, int Attempts, Order? Order);

public interface IRetryService
{
    Task<RetryResult> FetchOrderAsync(string orderId, CancellationToken cancellationToken = default);
}

public class RetryService : IRetryService
{
    public const string PipelineKey = "retry-pipeline";

    private readonly IOrderGateway orderGateway;
    private readonly ResiliencePipeline<Order> pipeline;

    public RetryService(IOrderGateway orderGateway, ResiliencePipelineProvider<string> pipelineProvider)
    {
        this.orderGateway = orderGateway;
        this.pipeline = pipelineProvider.GetPipeline<Order>(PipelineKey);
    }

    public async Task<RetryResult> FetchOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        if (OrderIdIsInvalid(orderId))
        {
            return new RetryResult(Success: false, Attempts: 0, Order: null);
        }

        var attemptCount = 0;

        try
        {
            var order = await pipeline.ExecuteAsync(async ct =>
            {
                attemptCount++;
                return await orderGateway.GetOrderAsync(orderId, ct);
            }, cancellationToken);

            return new RetryResult(Success: true, Attempts: attemptCount, Order: order);
        }
        catch (TransientException)
        {
            return new RetryResult(Success: false, Attempts: attemptCount, Order: null);
        }
    }

    private static bool OrderIdIsInvalid(string orderId) => string.IsNullOrWhiteSpace(orderId);
}
