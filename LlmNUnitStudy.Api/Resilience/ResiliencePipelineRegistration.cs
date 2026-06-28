using LlmNUnitStudy.Api.Exceptions;
using LlmNUnitStudy.Api.Gateways.Orders;
using LlmNUnitStudy.Api.Gateways.Payments;
using LlmNUnitStudy.Api.Services.CircuitBreaker;
using LlmNUnitStudy.Api.Services.FallbackTimeout;
using LlmNUnitStudy.Api.Services.Retry;
using Polly;
using Polly.CircuitBreaker;
using Polly.Fallback;
using Polly.Retry;
using Polly.Timeout;

namespace LlmNUnitStudy.Api.Resilience;

public static class ResiliencePipelineRegistration
{
    public static IServiceCollection AddResiliencePipelines(this IServiceCollection services)
    {
        services.AddResiliencePipeline<string, Order>(RetryService.PipelineKey, builder =>
        {
            builder.AddRetry(new RetryStrategyOptions<Order>
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Constant,
                Delay = TimeSpan.Zero,
                ShouldHandle = new PredicateBuilder<Order>().Handle<TransientException>()
            });
        });

        services.AddResiliencePipeline<string, PaymentReceipt>(FallbackTimeoutService.PipelineKey, (builder, context) =>
        {
            builder.TimeProvider = context.ServiceProvider.GetRequiredService<TimeProvider>();

            builder
                .AddFallback(new FallbackStrategyOptions<PaymentReceipt>
                {
                    ShouldHandle = new PredicateBuilder<PaymentReceipt>()
                        .Handle<TimeoutRejectedException>()
                        .Handle<Exception>(),
                    FallbackAction = _ => Outcome.FromResultAsValueTask(new PaymentReceipt(TransactionId: "fallback-tx", Approved: false))
                })
                .AddTimeout(new TimeoutStrategyOptions { Timeout = FallbackTimeoutService.DefaultTimeout });
        });

        services.AddResiliencePipeline(CircuitBreakerService.PipelineKey, (builder, context) =>
        {
            builder.TimeProvider = context.ServiceProvider.GetRequiredService<TimeProvider>();

            var stateHolder = context.ServiceProvider.GetRequiredService<ICircuitBreakerStateHolder>();

            builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = 0.5,
                MinimumThroughput = 4,
                SamplingDuration = TimeSpan.FromSeconds(10),
                BreakDuration = TimeSpan.FromMilliseconds(500),
                OnOpened = _ =>
                {
                    stateHolder.SetState(CircuitBreakerState.Open);
                    return ValueTask.CompletedTask;
                },
                OnClosed = _ =>
                {
                    stateHolder.SetState(CircuitBreakerState.Closed);
                    return ValueTask.CompletedTask;
                },
                OnHalfOpened = _ =>
                {
                    stateHolder.SetState(CircuitBreakerState.HalfOpen);
                    return ValueTask.CompletedTask;
                }
            });
        });

        return services;
    }
}
