// using LlmNUnitStudy.Api.Gateways.Payments;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.FallbackTimeout;
// using Microsoft.Extensions.DependencyInjection;
// using Moq;
// using NUnit.Framework;
// using Polly.Registry;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: LlmNUnitStudy.Api.Tests.Services.FallbackTimeout | class: FallbackTimeoutServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.FallbackTimeout;
//
// [TestFixture]
// public class Gemini_ThirdSession
// {
//     private Mock<IPaymentGateway> _paymentGatewayMock;
//     private Mock<TimeProvider> _timeProviderMock;
//     private IFallbackTimeoutService _sut;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _paymentGatewayMock = new Mock<IPaymentGateway>(MockBehavior.Strict);
//         _timeProviderMock = new Mock<TimeProvider>();
//
//         var services = new ServiceCollection();
//         services.AddSingleton(_paymentGatewayMock.Object);
//         services.AddSingleton(_timeProviderMock.Object);
//         services.AddResiliencePipelines();
//
//         var serviceProvider = services.BuildServiceProvider();
//         var pipelineProvider = serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>();
//
//         _sut = new FallbackTimeoutService(_paymentGatewayMock.Object, pipelineProvider);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenRequestIsValidAndGatewaySucceeds_ReturnsSuccessfulResultWithoutFallback()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-123", 100.00m, "USD");
//         var expectedReceipt = new PaymentReceipt("tx-success", true);
//
//         _paymentGatewayMock
//             .Setup(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()))
//             .ReturnsAsync(expectedReceipt);
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result, Is.Not.Null);
//         Assert.That(result.Receipt, Is.EqualTo(expectedReceipt));
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [TestCase(null, 10.0, "USD", Description = "Null CustomerId")]
//     [TestCase("", 10.0, "USD", Description = "Empty CustomerId")]
//     [TestCase(" ", 10.0, "USD", Description = "Whitespace CustomerId")]
//     [TestCase("cust-123", 0.0, "USD", Description = "Zero Amount")]
//     [TestCase("cust-123", -5.0, "USD", Description = "Negative Amount")]
//     [TestCase("cust-123", 10.0, null, Description = "Null Currency")]
//     [TestCase("cust-123", 10.0, "", Description = "Empty Currency")]
//     [TestCase("cust-123", 10.0, " ", Description = "Whitespace Currency")]
//     public async Task PayAsync_WhenRequestIsInvalid_ReturnsInvalidRequestReceiptWithoutInvokingGateway(string customerId, double amount, string currency)
//     {
//         // Arrange
//         var request = new PaymentRequest(customerId, (decimal)amount, currency);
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
//         
//         _paymentGatewayMock.Verify(g => g.ProcessPaymentAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()), Times.Never);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenRequestIsNull_ReturnsInvalidRequestReceiptWithoutInvokingGateway()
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
//
//         _paymentGatewayMock.Verify(g => g.ProcessPaymentAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()), Times.Never);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewayThrowsException_TriggersFallbackAndReturnsFallbackReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-123", 50.00m, "EUR");
//
//         _paymentGatewayMock
//             .Setup(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(new InvalidOperationException("Gateway communication failure"));
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result, Is.Not.Null);
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.True);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewayTimesOutViaPolly_TriggersFallbackAndReturnsTimedOutResult()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-123", 75.00m, "GBP");
//
//         _paymentGatewayMock
//             .Setup(g => g.ProcessPaymentAsync(request, It.IsAny<CancellationToken>()))
//             .Returns(async (PaymentRequest req, CancellationToken ct) =>
//             {
//                 // Simulate gateway stalling until Polly's timeout triggers
//                 await Task.Delay(TimeSpan.FromMilliseconds(1000), ct);
//                 return new PaymentReceipt("tx-never-reached", true);
//             });
//
//         // Setup TimeProvider to advance past Polly's timeout boundary
//         _timeProviderMock
//             .Setup(t => t.CreateTimer(It.IsAny<TimerCallback>(), It.IsAny<object>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
//             .Returns((TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period) =>
//             {
//                 var timerMock = new Mock<ITimer>();
//                 // Instantly invoke the timeout callback to simulate timeout elapsing
//                 Task.Run(() => callback(state));
//                 return timerMock.Object;
//             });
//
//         // Act
//         var result = await _sut.PayAsync(request, CancellationToken.None);
//
//         // Assert
//         Assert.That(result, Is.Not.Null);
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//         Assert.That(result.Receipt.Approved, Is.False);
//         Assert.That(result.UsedFallback, Is.True);
//         Assert.That(result.TimedOut, Is.True);
//     }
// }