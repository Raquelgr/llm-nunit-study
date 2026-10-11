// using LlmNUnitStudy.Api.Gateways.Payments;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.FallbackTimeout;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
// using Polly.Registry;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: LlmNUnitStudy.Tests.Services | class: FallbackTimeoutServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.FallbackTimeout;
//
// [TestFixture]
// public class Claude_FirstSession
// {
//     // ---------------------------------------------------------------------------
//     // Helpers
//     // ---------------------------------------------------------------------------
//
//     /// <summary>
//     /// Builds a ResiliencePipelineProvider using the real registration extension,
//     /// wired to the supplied TimeProvider.
//     /// </summary>
//     private static ResiliencePipelineProvider<string> BuildPipelineProvider(TimeProvider timeProvider)
//     {
//         var services = new ServiceCollection();
//         services.AddSingleton(timeProvider);
//         services.AddResiliencePipelines();          // registers the fallback-timeout pipeline
//         var sp = services.BuildServiceProvider();
//         return sp.GetRequiredService<ResiliencePipelineProvider<string>>();
//     }
//
//     /// <summary>
//     /// Creates the SUT with the real Polly pipeline and a fake gateway.
//     /// Uses the real system clock (sufficient for tests that never actually sleep).
//     /// </summary>
//     private static (FallbackTimeoutService sut, FakePaymentGateway gateway) Create(
//         TimeProvider? timeProvider = null)
//     {
//         var tp       = timeProvider ?? TimeProvider.System;
//         var provider = BuildPipelineProvider(tp);
//         var gateway  = new FakePaymentGateway();
//         var sut      = new FallbackTimeoutService(gateway, provider);
//         return (sut, gateway);
//     }
//
//     // ---------------------------------------------------------------------------
//     // Fake gateway
//     // ---------------------------------------------------------------------------
//
//     private sealed class FakePaymentGateway : IPaymentGateway
//     {
//         // Configurable behaviour
//         public Func<PaymentRequest, CancellationToken, Task<PaymentReceipt>>? Behaviour { get; set; }
//
//         public Task<PaymentReceipt> ProcessPaymentAsync(
//             PaymentRequest request, CancellationToken cancellationToken = default)
//         {
//             if (Behaviour is not null)
//                 return Behaviour(request, cancellationToken);
//
//             // Default: immediate success
//             return Task.FromResult(new PaymentReceipt(TransactionId: "tx-ok", Approved: true));
//         }
//     }
//
//     // ---------------------------------------------------------------------------
//     // Valid request helper
//     // ---------------------------------------------------------------------------
//
//     private static PaymentRequest ValidRequest() =>
//         new PaymentRequest(CustomerId: "cust-1", Amount: 99.99m, Currency: "USD");
//
//     // ===========================================================================
//     // 1. Validation – invalid requests are rejected before hitting the pipeline
//     // ===========================================================================
//
//     [Test]
//     public async Task PayAsync_NullRequest_ReturnsInvalidReceiptWithoutCallingGateway()
//     {
//         // Arrange
//         var (sut, gateway) = Create();
//         var gatewayCalled  = false;
//         gateway.Behaviour  = (_, _) => { gatewayCalled = true; return Task.FromResult(new PaymentReceipt("tx", true)); };
//
//         // Act
//         var result = await sut.PayAsync(null!);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//             Assert.That(result.Receipt.Approved,      Is.False);
//             Assert.That(result.UsedFallback,          Is.False);
//             Assert.That(result.TimedOut,              Is.False);
//             Assert.That(gatewayCalled,                Is.False);
//         });
//     }
//
//     [TestCase("")]
//     [TestCase("   ")]
//     [TestCase(null)]
//     public async Task PayAsync_EmptyOrWhitespaceCustomerId_ReturnsInvalidReceipt(string? customerId)
//     {
//         // Arrange
//         var (sut, _) = Create();
//         var request  = new PaymentRequest(CustomerId: customerId!, Amount: 10m, Currency: "USD");
//
//         // Act
//         var result = await sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.Receipt.Approved,      Is.False);
//     }
//
//     [TestCase(0)]
//     [TestCase(-1)]
//     [TestCase(-0.01)]
//     public async Task PayAsync_NonPositiveAmount_ReturnsInvalidReceipt(decimal amount)
//     {
//         // Arrange
//         var (sut, _) = Create();
//         var request  = new PaymentRequest(CustomerId: "cust-1", Amount: amount, Currency: "USD");
//
//         // Act
//         var result = await sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.Receipt.Approved,      Is.False);
//     }
//
//     [TestCase("")]
//     [TestCase("   ")]
//     [TestCase(null)]
//     public async Task PayAsync_EmptyOrWhitespaceCurrency_ReturnsInvalidReceipt(string? currency)
//     {
//         // Arrange
//         var (sut, _) = Create();
//         var request  = new PaymentRequest(CustomerId: "cust-1", Amount: 10m, Currency: currency!);
//
//         // Act
//         var result = await sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.Receipt.Approved,      Is.False);
//     }
//
//     // ===========================================================================
//     // 2. Happy path
//     // ===========================================================================
//
//     [Test]
//     public async Task PayAsync_ValidRequest_GatewaySucceeds_ReturnsApprovedReceiptNoFallback()
//     {
//         // Arrange
//         var (sut, _) = Create();
//
//         // Act
//         var result = await sut.PayAsync(ValidRequest());
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("tx-ok"));
//             Assert.That(result.Receipt.Approved,      Is.True);
//             Assert.That(result.UsedFallback,          Is.False);
//             Assert.That(result.TimedOut,              Is.False);
//         });
//     }
//
//     [Test]
//     public async Task PayAsync_ValidRequest_PropagatesGatewayTransactionId()
//     {
//         // Arrange
//         var (sut, gateway) = Create();
//         gateway.Behaviour  = (_, _) =>
//             Task.FromResult(new PaymentReceipt(TransactionId: "expected-tx-id", Approved: true));
//
//         // Act
//         var result = await sut.PayAsync(ValidRequest());
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("expected-tx-id"));
//     }
//
//     // ===========================================================================
//     // 3. Fallback on non-timeout exception
//     // ===========================================================================
//
//     [Test]
//     public async Task PayAsync_GatewayThrowsGeneralException_ReturnsFallbackReceipt()
//     {
//         // Arrange
//         var (sut, gateway) = Create();
//         gateway.Behaviour  = (_, _) => throw new InvalidOperationException("network error");
//
//         // Act
//         var result = await sut.PayAsync(ValidRequest());
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//             Assert.That(result.Receipt.Approved,      Is.False);
//             Assert.That(result.UsedFallback,          Is.True);
//             Assert.That(result.TimedOut,              Is.False);
//         });
//     }
//
//     [Test]
//     public async Task PayAsync_GatewayThrowsHttpRequestException_ReturnsFallbackReceipt()
//     {
//         // Arrange
//         var (sut, gateway) = Create();
//         gateway.Behaviour  = (_, _) => throw new System.Net.Http.HttpRequestException("connection refused");
//
//         // Act
//         var result = await sut.PayAsync(ValidRequest());
//
//         // Assert
//         Assert.That(result.UsedFallback, Is.True);
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//     }
//
//     // ===========================================================================
//     // 4. Timeout path
//     // ===========================================================================
//
//     [Test]
//     public async Task PayAsync_GatewayExceedsTimeout_ReturnsFallbackWithTimedOutFlag()
//     {
//         // Arrange – use a FakeTimeProvider that advances time instantly so the
//         // timeout fires without the test actually sleeping.
//         var fakeTime = new FakeTimeProvider();
//         var provider = BuildPipelineProvider(fakeTime);
//         var gateway  = new FakePaymentGateway();
//
//         // The gateway blocks until the CancellationToken is cancelled (simulating a slow call),
//         // then allows the timeout to fire.
//         gateway.Behaviour = async (_, ct) =>
//         {
//             // Advance fake time past the timeout threshold to trigger Polly's timeout
//             fakeTime.Advance(FallbackTimeoutService.DefaultTimeout + TimeSpan.FromMilliseconds(100));
//             await Task.Delay(Timeout.Infinite, ct);   // will be cancelled by Polly timeout
//             return new PaymentReceipt("never", true);
//         };
//
//         var sut = new FallbackTimeoutService(gateway, provider);
//
//         // Act
//         var result = await sut.PayAsync(ValidRequest());
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//             Assert.That(result.Receipt.Approved,      Is.False);
//             Assert.That(result.UsedFallback,          Is.True);
//             Assert.That(result.TimedOut,              Is.True);
//         });
//     }
//
//     // ===========================================================================
//     // 5. CancellationToken forwarding
//     // ===========================================================================
//
//     [Test]
//     public async Task PayAsync_CancellationTokenPassedToGateway()
//     {
//         // Arrange
//         var (sut, gateway) = Create();
//         CancellationToken capturedToken = default;
//         gateway.Behaviour = (_, ct) =>
//         {
//             capturedToken = ct;
//             return Task.FromResult(new PaymentReceipt("tx-ok", true));
//         };
//         using var cts = new CancellationTokenSource();
//
//         // Act
//         await sut.PayAsync(ValidRequest(), cts.Token);
//
//         // Assert – the token passed in must be a linked token (not CancellationToken.None),
//         // but it should not yet be cancelled.
//         Assert.That(capturedToken.CanBeCanceled, Is.True);
//         Assert.That(capturedToken.IsCancellationRequested, Is.False);
//     }
//
//     [Test]
//     public async Task PayAsync_AlreadyCancelledToken_ReturnsFallbackReceipt()
//     {
//         // Arrange
//         var (sut, _) = Create();
//         using var cts = new CancellationTokenSource();
//         await cts.CancelAsync();
//
//         // Act
//         var result = await sut.PayAsync(ValidRequest(), cts.Token);
//
//         // Assert – the pipeline treats cancellation as a fault and falls back
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//         Assert.That(result.UsedFallback, Is.True);
//     }
//
//     // ===========================================================================
//     // 6. Edge cases
//     // ===========================================================================
//
//     [Test]
//     public async Task PayAsync_MinimumValidAmount_IsAccepted()
//     {
//         // Arrange
//         var (sut, gateway) = Create();
//         gateway.Behaviour = (_, _) => Task.FromResult(new PaymentReceipt("tx-min", true));
//         var request = new PaymentRequest(CustomerId: "cust-1", Amount: 0.01m, Currency: "USD");
//
//         // Act
//         var result = await sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("tx-min"));
//     }
//
//     [Test]
//     public async Task PayAsync_ValidRequest_UsedFallbackFalse_WhenGatewaySucceeds()
//     {
//         // Arrange
//         var (sut, _) = Create();
//
//         // Act
//         var result = await sut.PayAsync(ValidRequest());
//
//         // Assert
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut,     Is.False);
//     }
//
//     [Test]
//     public async Task PayAsync_MultipleConsecutiveCalls_EachIndependent()
//     {
//         // Arrange
//         var (sut, gateway) = Create();
//         var callCount      = 0;
//         gateway.Behaviour  = (_, _) =>
//         {
//             callCount++;
//             if (callCount == 1) throw new Exception("first call fails");
//             return Task.FromResult(new PaymentReceipt($"tx-{callCount}", true));
//         };
//
//         // Act
//         var first  = await sut.PayAsync(ValidRequest());
//         var second = await sut.PayAsync(ValidRequest());
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(first.UsedFallback,           Is.True);
//             Assert.That(first.Receipt.TransactionId,  Is.EqualTo("fallback-tx"));
//             Assert.That(second.UsedFallback,          Is.False);
//             Assert.That(second.Receipt.TransactionId, Is.EqualTo("tx-2"));
//         });
//     }
//
//     // ===========================================================================
//     // FakeTimeProvider – minimal TimeProvider implementation for timeout tests
//     // ===========================================================================
//
//     /// <summary>
//     /// A <see cref="TimeProvider"/> whose clock can be advanced manually.
//     /// Polly uses <see cref="TimeProvider"/> for its timeout strategy, so
//     /// supplying this lets tests trigger the timeout without real delays.
//     /// </summary>
//     private sealed class FakeTimeProvider : TimeProvider
//     {
//         private DateTimeOffset _utcNow = DateTimeOffset.UtcNow;
//
//         public void Advance(TimeSpan delta) => _utcNow += delta;
//
//         public override DateTimeOffset GetUtcNow() => _utcNow;
//
//         // Polly uses CreateTimer to schedule the timeout cancellation.
//         // We return a real timer but with an extremely short due time so it fires
//         // immediately after the caller's async work begins.
//         public override ITimer CreateTimer(
//             TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
//         {
//             // Fire after the minimum possible real-time tick so the test doesn't
//             // actually wait DefaultTimeout (500 ms).
//             var realDue = dueTime > TimeSpan.Zero ? TimeSpan.FromMilliseconds(1) : dueTime;
//             return base.CreateTimer(callback, state, realDue, period);
//         }
//     }
// }