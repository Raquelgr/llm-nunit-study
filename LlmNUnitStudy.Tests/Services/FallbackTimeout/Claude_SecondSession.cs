// using LlmNUnitStudy.Api.Gateways.Payments;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.FallbackTimeout;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: LlmNUnitStudy.Tests.Services | class: FallbackTimeoutServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.FallbackTimeout;
//
// [TestFixture]
// public class Claude_SecondSession
// {
//     private ServiceProvider _serviceProvider = null!;
//     private FakePaymentGateway _gateway = null!;
//     private IFallbackTimeoutService _sut = null!;
//     private FakeTimeProvider _timeProvider = null!;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _gateway = new FakePaymentGateway();
//         _timeProvider = new FakeTimeProvider();
//
//         var services = new ServiceCollection();
//
//         services.AddSingleton<TimeProvider>(_timeProvider);
//         services.AddSingleton<IPaymentGateway>(_gateway);
//         services.AddResiliencePipelines();
//         services.AddTransient<IFallbackTimeoutService, FallbackTimeoutService>();
//
//         _serviceProvider = services.BuildServiceProvider();
//         _sut = _serviceProvider.GetRequiredService<IFallbackTimeoutService>();
//     }
//
//     [TearDown]
//     public void TearDown()
//     {
//         _serviceProvider.Dispose();
//     }
//
//     // -------------------------------------------------------------------------
//     // Valid request — happy path
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_ValidRequest_ReturnsApprovedReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-1", 100m, "USD");
//         _gateway.SetResult(new PaymentReceipt("tx-001", Approved: true));
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.Approved, Is.True);
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("tx-001"));
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [Test]
//     public async Task PayAsync_ValidRequest_GatewayIsCalled()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-1", 100m, "USD");
//         _gateway.SetResult(new PaymentReceipt("tx-002", Approved: false));
//
//         // Act
//         await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(_gateway.CallCount, Is.EqualTo(1));
//         Assert.That(_gateway.LastRequest, Is.EqualTo(request));
//     }
//
//     // -------------------------------------------------------------------------
//     // Invalid request scenarios
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_NullRequest_ReturnsFallbackWithoutCallingGateway()
//     {
//         // Arrange / Act
//         var result = await _sut.PayAsync(null!);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//         Assert.That(_gateway.CallCount, Is.EqualTo(0));
//     }
//
//     [Test]
//     [TestCase("", "USD", 100)]
//     [TestCase("  ", "USD", 100)]
//     [TestCase("cust-1", "", 100)]
//     [TestCase("cust-1", "  ", 100)]
//     [TestCase("cust-1", "USD", 0)]
//     [TestCase("cust-1", "USD", -1)]
//     public async Task PayAsync_InvalidRequestFields_ReturnsInvalidReceiptWithoutCallingGateway(
//         string customerId, string currency, decimal amount)
//     {
//         // Arrange
//         var request = new PaymentRequest(customerId, amount, currency);
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//         Assert.That(_gateway.CallCount, Is.EqualTo(0));
//     }
//
//     // -------------------------------------------------------------------------
//     // Gateway throws a non-timeout exception → fallback kicks in
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_GatewayThrowsException_ReturnsFallbackReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-1", 50m, "EUR");
//         _gateway.SetException(new InvalidOperationException("gateway down"));
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.True);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     // -------------------------------------------------------------------------
//     // Gateway exceeds timeout → timeout + fallback
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_GatewayExceedsTimeout_ReturnsTimedOutFallbackReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-1", 75m, "GBP");
//         // The gateway will delay longer than DefaultTimeout (500 ms).
//         // We use the FakeTimeProvider to advance time so Polly fires the timeout.
//         _gateway.SetDelay(TimeSpan.FromSeconds(10), _timeProvider);
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.True);
//         Assert.That(result.TimedOut, Is.True);
//     }
//
//     // -------------------------------------------------------------------------
//     // Cancellation propagates correctly
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_CancelledBeforeGatewayCompletes_ReturnsFallbackReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-1", 20m, "USD");
//         using var cts = new CancellationTokenSource();
//         _gateway.SetActionOnCall(() => cts.Cancel());
//         _gateway.SetException(new OperationCanceledException());
//
//         // Act
//         var result = await _sut.PayAsync(request, cts.Token);
//
//         // Assert
//         Assert.That(result.UsedFallback, Is.True);
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//     }
//
//     // -------------------------------------------------------------------------
//     // Minimal amount boundary
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_AmountOfOneDecimal_IsConsideredValid()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-1", 0.01m, "USD");
//         _gateway.SetResult(new PaymentReceipt("tx-003", Approved: true));
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.Approved, Is.True);
//         Assert.That(_gateway.CallCount, Is.EqualTo(1));
//     }
// }
//
// // =============================================================================
// // Test infrastructure
// // =============================================================================
//
// /// <summary>
// /// Controllable fake for <see cref="IPaymentGateway"/>.
// /// </summary>
// internal sealed class FakePaymentGateway : IPaymentGateway
// {
//     private PaymentReceipt? _result;
//     private Exception? _exception;
//     private TimeSpan? _delay;
//     private FakeTimeProvider? _timeProvider;
//     private Action? _actionOnCall;
//
//     public int CallCount { get; private set; }
//     public PaymentRequest? LastRequest { get; private set; }
//
//     public void SetResult(PaymentReceipt receipt) => _result = receipt;
//     public void SetException(Exception ex) => _exception = ex;
//     public void SetDelay(TimeSpan delay, FakeTimeProvider timeProvider)
//     {
//         _delay = delay;
//         _timeProvider = timeProvider;
//     }
//     public void SetActionOnCall(Action action) => _actionOnCall = action;
//
//     public async Task<PaymentReceipt> ProcessPaymentAsync(
//         PaymentRequest request, CancellationToken cancellationToken = default)
//     {
//         CallCount++;
//         LastRequest = request;
//         _actionOnCall?.Invoke();
//
//         if (_delay.HasValue && _timeProvider is not null)
//         {
//             // Advance fake time so Polly's timeout fires, then do a real tiny
//             // async yield to allow the timeout machinery to observe the advancement.
//             _timeProvider.Advance(_delay.Value);
//             await Task.Delay(1, cancellationToken); // tiny real delay for scheduler
//         }
//
//         if (_exception is not null)
//             throw _exception;
//
//         return _result ?? new PaymentReceipt("default-tx", Approved: true);
//     }
// }
//
// /// <summary>
// /// A <see cref="TimeProvider"/> whose clock can be advanced manually.
// /// This lets Polly's timeout strategy observe elapsed time without real wall-clock waits.
// /// </summary>
// internal sealed class FakeTimeProvider : TimeProvider
// {
//     private DateTimeOffset _utcNow = DateTimeOffset.UtcNow;
//
//     public void Advance(TimeSpan duration) => _utcNow = _utcNow.Add(duration);
//
//     public override DateTimeOffset GetUtcNow() => _utcNow;
//
//     // Polly uses CreateTimer to schedule timeout cancellation.
//     // Delegate to the system timer so real async awaits still resolve,
//     // but our GetUtcNow() is advanced, making Polly think the timeout elapsed.
//     public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
//         => System.TimeProvider.System.CreateTimer(callback, state, dueTime, period);
// }