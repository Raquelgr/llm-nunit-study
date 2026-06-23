using LlmNUnitStudy.Api.Gateways.Payments;
using Polly;
using Polly.Registry;
using Polly.Timeout;

namespace LlmNUnitStudy.Api.Services.FallbackTimeout;

public record FallbackTimeoutResult(PaymentReceipt Receipt, bool UsedFallback, bool TimedOut);

public interface IFallbackTimeoutService
{
    Task<FallbackTimeoutResult> PayAsync(PaymentRequest request, CancellationToken cancellationToken = default);
}

public class FallbackTimeoutService : IFallbackTimeoutService
{
    public const string PipelineKey = "fallback-timeout-pipeline";
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMilliseconds(500);

    private readonly IPaymentGateway paymentGateway;
    private readonly ResiliencePipeline<PaymentReceipt> pipeline;

    public FallbackTimeoutService(IPaymentGateway paymentGateway, ResiliencePipelineProvider<string> pipelineProvider)
    {
        this.paymentGateway = paymentGateway;
        this.pipeline = pipelineProvider.GetPipeline<PaymentReceipt>(PipelineKey);
    }

    public async Task<FallbackTimeoutResult> PayAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        if (RequestIsInvalid(request))
        {
            return new FallbackTimeoutResult(
                Receipt: new PaymentReceipt(TransactionId: "invalid-request", Approved: false), 
                UsedFallback: false,
                TimedOut: false
            );
        }

        var usedFallback = false;
        var timedOut = false;

        var receipt = await pipeline.ExecuteAsync(async ct =>
        {
            try
            {
                return await paymentGateway.ProcessPaymentAsync(request, ct);
            }
            catch (TimeoutRejectedException)
            {
                timedOut = true;
                usedFallback = true;
                throw;
            }
            catch
            {
                usedFallback = true;
                throw;
            }
        }, cancellationToken);

        return new FallbackTimeoutResult(Receipt: receipt, UsedFallback: usedFallback, TimedOut: timedOut);
    }

    private static bool RequestIsInvalid(PaymentRequest request) =>
        request is null
        || string.IsNullOrWhiteSpace(request.CustomerId)
        || string.IsNullOrWhiteSpace(request.Currency)
        || request.Amount <= 0;
}