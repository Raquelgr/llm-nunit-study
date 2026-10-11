// using LlmNUnitStudy.Api.Gateways.Payments;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.FallbackTimeout;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
// using Polly.Registry;
// using Polly.Timeout;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: LlmNUnitStudy.Api.Tests.Services.FallbackTimeout | class: FallbackTimeoutServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.FallbackTimeout;
//
// [TestFixture]
// public class Gemini_SecondSession
// {
//     private ServiceProvider _serviceProvider;
//     private ResiliencePipelineProvider<string> _pipelineProvider;
//     private Microsoft.Extensions.Time.Testing.FakeTimeProvider _fakeTimeProvider;
//     private MockPaymentGateway _mockPaymentGateway;
//     private FallbackTimeoutService _sut;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _fakeTimeProvider = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
//         _mockPaymentGateway = new MockPaymentGateway();
//
//         var services = new ServiceCollection();
//         services.AddSingleton<TimeProvider>(_fakeTimeProvider);
//         services.AddResiliencePipelines();
//
//         _serviceProvider = services.BuildServiceProvider();
//         _pipelineProvider = _serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>();
//         
//         _sut = new FallbackTimeoutService(_mockPaymentGateway, _pipelineProvider);
//     }
//
//     [TearDown]
//     public void TearDown()
//     {
//         _serviceProvider?.Dispose();
//     }
//
//     [Test]
//     public async Task PayAsync_WhenRequestIsNull_ReturnsInvalidRequestResult()
//     {
//         // Arrange
//         PaymentRequest request = null!;
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result, Is.Not.Null);
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [TestCase("")]
//     [TestCase(" ")]
//     [TestCase(null)]
//     public async Task PayAsync_WhenCustomerIdIsInvalid_ReturnsInvalidRequestResult(string invalidCustomerId)
//     {
//         // Arrange
//         var request = new PaymentRequest(invalidCustomerId, 100.00m, "USD");
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [TestCase("")]
//     [TestCase(" ")]
//     [TestCase(null)]
//     public async Task PayAsync_WhenCurrencyIsInvalid_ReturnsInvalidRequestResult(string invalidCurrency)
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-123", 100.00m, invalidCurrency);
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [TestCase(0)]
//     [TestCase(-10.50)]
//     public async Task PayAsync_WhenAmountIsZeroOrNegative_ReturnsInvalidRequestResult(double invalidAmount)
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-123", (decimal)invalidAmount, "USD");
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewaySucceedsWithinTimeout_ReturnsSuccessfulReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-123", 100.00m, "USD");
//         var expectedReceipt = new PaymentReceipt("tx-success-123", true);
//         
//         _mockPaymentGateway.SetupCallback((_, _) => Task.FromResult(expectedReceipt));
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("tx-success-123"));
//         Assert.That(result.Receipt.Approved, Is.True);
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewayThrowsGenericException_TriggersFallbackAndSetsUsedFallbackTrue()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-123", 100.00m, "USD");
//         
//         _mockPaymentGateway.SetupCallback((_, _) => throw new InvalidOperationException("Gateway down"));
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.True);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewayTimesOut_TriggersPollyTimeoutAndReturnsFallbackWithTimedOutTrue()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-123", 100.00m, "USD");
//         var tcs = new TaskCompletionSource<PaymentReceipt>();
//
//         _mockPaymentGateway.SetupCallback(async (req, ct) =>
//         {
//             using (ct.Register(() => tcs.TrySetException(new TimeoutRejectedException())))
//             {
//                 _fakeTimeProvider.Advance(FallbackTimeoutService.DefaultTimeout.Add(TimeSpan.FromMilliseconds(10)));
//                 return await tcs.Task;
//             }
//         });
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.True);
//         Assert.That(result.TimedOut, Is.True);
//     }
//
//     private class MockPaymentGateway : IPaymentGateway
//     {
//         private Func<PaymentRequest, CancellationToken, Task<PaymentReceipt>>? _callback;
//
//         public void SetupCallback(Func<PaymentRequest, CancellationToken, Task<PaymentReceipt>> callback)
//         {
//             _callback = callback;
//         }
//
//         public Task<PaymentReceipt> ProcessPaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default)
//         {
//             if (_callback is null)
//             {
//                 return Task.FromResult(new PaymentReceipt("default-mock-id", true));
//             }
//
//             return _callback(request, cancellationToken);
//         }
//     }
// }