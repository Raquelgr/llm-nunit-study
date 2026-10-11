// using LlmNUnitStudy.Api.Gateways.Payments;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.FallbackTimeout;
// using Microsoft.Extensions.DependencyInjection;
// using NSubstitute;
// using NSubstitute.ExceptionExtensions;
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
// public class Claude_ThirdSession
// {
//     private IPaymentGateway _paymentGateway;
//     private Microsoft.Extensions.Time.Testing.FakeTimeProvider _fakeTimeProvider;
//     private IFallbackTimeoutService _sut;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _paymentGateway = Substitute.For<IPaymentGateway>();
//         _fakeTimeProvider = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
//
//         var services = new ServiceCollection();
//         services.AddSingleton<TimeProvider>(_fakeTimeProvider);
//         services.AddResiliencePipelines();
//
//         var provider = services.BuildServiceProvider();
//         var pipelineProvider = provider.GetRequiredService<ResiliencePipelineProvider<string>>();
//
//         _sut = new FallbackTimeoutService(_paymentGateway, pipelineProvider);
//     }
//
//     // -------------------------------------------------------------------------
//     // Invalid request validation
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_NullRequest_ReturnsInvalidReceiptWithNoFallbackOrTimeout()
//     {
//         // Arrange
//         PaymentRequest request = null!;
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//         });
//         await _paymentGateway.DidNotReceiveWithAnyArgs().ProcessPaymentAsync(default!, default);
//     }
//
//     [TestCase("")]
//     [TestCase("   ")]
//     public async Task PayAsync_EmptyOrWhitespaceCustomerId_ReturnsInvalidReceipt(string customerId)
//     {
//         // Arrange
//         var request = new PaymentRequest(customerId, 100m, "USD");
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [TestCase("")]
//     [TestCase("   ")]
//     public async Task PayAsync_EmptyOrWhitespaceCurrency_ReturnsInvalidReceipt(string currency)
//     {
//         // Arrange
//         var request = new PaymentRequest("customer-1", 100m, currency);
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     [TestCase(0)]
//     [TestCase(-1)]
//     [TestCase(-100.50)]
//     public async Task PayAsync_NonPositiveAmount_ReturnsInvalidReceipt(decimal amount)
//     {
//         // Arrange
//         var request = new PaymentRequest("customer-1", amount, "USD");
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     // -------------------------------------------------------------------------
//     // Happy path
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_ValidRequest_GatewaySucceeds_ReturnsApprovedReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("customer-1", 99.99m, "USD");
//         var expectedReceipt = new PaymentReceipt("tx-001", Approved: true);
//
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .Returns(expectedReceipt);
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt, Is.EqualTo(expectedReceipt));
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//         });
//     }
//
//     [Test]
//     public async Task PayAsync_ValidRequest_GatewaySucceeds_DoesNotMarkFallbackOrTimeout()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-42", 1m, "EUR");
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .Returns(new PaymentReceipt("tx-ok", Approved: true));
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.UsedFallback, Is.False);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     // -------------------------------------------------------------------------
//     // Gateway throws a generic exception → fallback, no timeout
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_GatewayThrowsGenericException_UsesFallbackReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("customer-1", 50m, "USD");
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .ThrowsAsync(new InvalidOperationException("gateway error"));
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.True);
//             Assert.That(result.TimedOut, Is.False);
//         });
//     }
//
//     [Test]
//     public async Task PayAsync_GatewayThrowsHttpRequestException_UsesFallbackReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("customer-1", 25m, "GBP");
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .ThrowsAsync(new System.Net.Http.HttpRequestException("network failure"));
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//         Assert.That(result.UsedFallback, Is.True);
//         Assert.That(result.TimedOut, Is.False);
//     }
//
//     // -------------------------------------------------------------------------
//     // Timeout scenario
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_GatewayExceedsTimeout_UsesFallbackAndMarksTimedOut()
//     {
//         // Arrange
//         var request = new PaymentRequest("customer-1", 75m, "USD");
//
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .Returns(async callInfo =>
//             {
//                 // Advance fake clock past the timeout so Polly fires TimeoutRejectedException
//                 _fakeTimeProvider.Advance(FallbackTimeoutService.DefaultTimeout + TimeSpan.FromMilliseconds(1));
//                 var ct = callInfo.ArgAt<CancellationToken>(1);
//                 await Task.Delay(Timeout.Infinite, ct); // will be cancelled by Polly's timeout
//                 return new PaymentReceipt("never", Approved: true);
//             });
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//             Assert.That(result.Receipt.Approved, Is.False);
//             Assert.That(result.UsedFallback, Is.True);
//             Assert.That(result.TimedOut, Is.True);
//         });
//     }
//
//     // -------------------------------------------------------------------------
//     // CancellationToken forwarding
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_ExternalCancellation_FallbackIsStillReturned()
//     {
//         // Arrange
//         var request = new PaymentRequest("customer-1", 10m, "USD");
//         using var cts = new CancellationTokenSource();
//
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .Returns(async callInfo =>
//             {
//                 await cts.CancelAsync();
//                 var ct = callInfo.ArgAt<CancellationToken>(1);
//                 await Task.Delay(Timeout.Infinite, ct);
//                 return new PaymentReceipt("never", Approved: true);
//             });
//
//         // Act
//         var result = await _sut.PayAsync(request, cts.Token);
//
//         // Assert
//         // The fallback catches OperationCanceledException from external cancellation
//         Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
//         Assert.That(result.UsedFallback, Is.True);
//     }
//
//     // -------------------------------------------------------------------------
//     // Gateway returns declined (Approved=false) without throwing
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_GatewayReturnsDeclinedReceipt_ReturnsDeclinedWithoutFallback()
//     {
//         // Arrange
//         var request = new PaymentRequest("customer-1", 200m, "USD");
//         var declinedReceipt = new PaymentReceipt("tx-declined", Approved: false);
//
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .Returns(declinedReceipt);
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt, Is.EqualTo(declinedReceipt));
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//         });
//     }
//
//     // -------------------------------------------------------------------------
//     // Gateway called exactly once on success / once on failure
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_GatewaySucceeds_GatewayCalledExactlyOnce()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-x", 5m, "USD");
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .Returns(new PaymentReceipt("tx-x", Approved: true));
//
//         // Act
//         await _sut.PayAsync(request);
//
//         // Assert
//         await _paymentGateway
//             .Received(1)
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>());
//     }
//
//     [Test]
//     public async Task PayAsync_GatewayThrows_GatewayCalledExactlyOnce()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-y", 5m, "USD");
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .ThrowsAsync(new Exception("boom"));
//
//         // Act
//         await _sut.PayAsync(request);
//
//         // Assert
//         await _paymentGateway
//             .Received(1)
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>());
//     }
//
//     // -------------------------------------------------------------------------
//     // Boundary: minimum valid amount
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task PayAsync_AmountOfOneCent_TreatedAsValidAndProcessed()
//     {
//         // Arrange
//         var request = new PaymentRequest("cust-z", 0.01m, "USD");
//         var receipt = new PaymentReceipt("tx-z", Approved: true);
//         _paymentGateway
//             .ProcessPaymentAsync(request, Arg.Any<CancellationToken>())
//             .Returns(receipt);
//
//         // Act
//         var result = await _sut.PayAsync(request);
//
//         // Assert
//         Assert.That(result.Receipt, Is.EqualTo(receipt));
//         Assert.That(result.UsedFallback, Is.False);
//     }
// }