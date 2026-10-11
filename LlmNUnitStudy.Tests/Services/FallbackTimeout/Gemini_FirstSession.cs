// using LlmNUnitStudy.Api.Gateways.Payments;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.FallbackTimeout;
// using Microsoft.Extensions.DependencyInjection;
// using Microsoft.Extensions.Time.Testing;
// using Moq;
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
// public class Gemini_FirstSession
// {
//     private Mock<IPaymentGateway> _paymentGatewayMock;
//     private ServiceProvider _serviceProvider;
//     private ResiliencePipelineProvider<string> _pipelineProvider;
//     private FallbackTimeoutService _sut;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _paymentGatewayMock = new Mock<IPaymentGateway>(MockBehavior.Strict);
//
//         var services = new ServiceCollection();
//         services.AddSingleton(_paymentGatewayMock.Object);
//         services.AddSingleton<TimeProvider, FakeTimeProvider>();
//         services.AddResiliencePipelines();
//
//         _serviceProvider = services.BuildServiceProvider();
//         _pipelineProvider = _serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>();
//         _sut = new FallbackTimeoutService(_paymentGatewayMock.Object, _pipelineProvider);
//     }
//
//     [TearDown]
//     public void TearDown()
//     {
//         _serviceProvider?.Dispose();
//     }
//
//     [Test]
//     public async Task PayAsync_WhenRequestIsNull_ReturnsInvalidRequestResultWithoutExecutingPipeline()
//     {
//         // Arrange
//         PaymentRequest request = null!;
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//         });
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
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//         });
//     }
//
//     [TestCase("")]
//     [TestCase(" ")]
//     [TestCase(null)]
//     public async Task PayAsync_WhenCurrencyIsInvalid_ReturnsInvalidRequestResult(string invalidCurrency)
//     {
//         // Arrange
//         var request = new PaymentRequest("cust_123", 100.00m, invalidCurrency);
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//         });
//     }
//
//     [TestCase(0)]
//     [TestCase(-10.50)]
//     public async Task PayAsync_WhenAmountIsZeroOrNegative_ReturnsInvalidRequestResult(decimal invalidAmount)
//     {
//         // Arrange
//         var request = new PaymentRequest("cust_123", invalidAmount, "USD");
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//         });
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewaySucceedsWithinTimeout_ReturnsSuccessfulReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust_123", 100.00m, "USD");
//         var expectedReceipt = new PaymentReceipt("tx_success_999", true);
//
//         _paymentGatewayMock
//             .Setup(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()))
//             .ReturnsAsync(expectedReceipt);
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("tx_success_999"));
//             Assert.That(result.Receipt.Approved, Is.True);
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//         });
//         _paymentGatewayMock.Verify(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()), Times.Once);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewayThrowsGenericException_TriggersFallbackAndReturnsFallbackReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust_123", 100.00m, "USD");
//
//         _paymentGatewayMock
//             .Setup(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(new InvalidOperationException("Gateway unavailable"));
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.True);
//             Assert.That(result.TimedOut, Is.False);
//         });
//         _paymentGatewayMock.Verify(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()), Times.Once);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewayTimesOut_TriggersTimeoutAndReturnsFallbackReceiptWithTimedOutTrue()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust_123", 100.00m, "USD");
//         var fakeTimeProvider = (FakeTimeProvider)_serviceProvider.GetRequiredService<TimeProvider>();
//
//         _paymentGatewayMock
//             .Setup(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()))
//             .Returns(async (PaymentRequest _, CancellationToken ct) =>
//             {
//                 // Simulate waiting until the Polly timeout pipeline strategy triggers
//                 fakeTimeProvider.Advance(FallbackTimeoutService.DefaultTimeout.Add(TimeSpan.FromMilliseconds(10)));
//                 
//                 // Yield control back to execution context and respect cancellation token
//                 while (!ct.IsCancellationRequested)
//                 {
//                     await Task.Delay(1, ct);
//                 }
//                 
//                 throw new OperationCanceledException(ct);
//             });
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.True);
//             Assert.That(result.TimedOut, Is.True);
//         });
//         _paymentGatewayMock.Verify(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()), Times.Once);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewayThrowsTimeoutRejectedExceptionDirectly_ReturnsFallbackReceiptWithTimedOutTrue()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust_123", 100.00m, "USD");
//
//         _paymentGatewayMock
//             .Setup(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(new TimeoutRejectedException("Explicit timeout exception"));
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.True);
//             Assert.That(result.TimedOut, Is.True);
//         });
//         _paymentGatewayMock.Verify(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()), Times.Once);
//     }
// }