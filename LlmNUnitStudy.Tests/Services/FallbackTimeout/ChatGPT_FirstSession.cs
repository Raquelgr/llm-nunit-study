// using LlmNUnitStudy.Api.Gateways.Payments;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.FallbackTimeout;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: not changed | class: FallbackTimeoutServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.FallbackTimeout;
//
// [TestFixture]
// public class ChatGPT_FirstSession
// {
//     private ServiceProvider serviceProvider = null!;
//     private FakePaymentGateway gateway = null!;
//     private IFallbackTimeoutService sut = null!;
//
//     [SetUp]
//     public void SetUp()
//     {
//         var services = new ServiceCollection();
//
//         services.AddSingleton(TimeProvider.System);
//
//         gateway = new FakePaymentGateway();
//         services.AddSingleton<IPaymentGateway>(gateway);
//
//         services.AddResiliencePipelines();
//         services.AddSingleton<IFallbackTimeoutService, FallbackTimeoutService>();
//
//         serviceProvider = services.BuildServiceProvider();
//
//         sut = serviceProvider.GetRequiredService<IFallbackTimeoutService>();
//     }
//
//     [TearDown]
//     public void TearDown()
//     {
//         serviceProvider.Dispose();
//     }
//
//     [Test]
//     public async Task PayAsync_WhenRequestIsValidAndGatewaySucceeds_ReturnsGatewayReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("customer", 100m, "USD");
//
//         gateway.Handler = (_, _) => Task.FromResult(new PaymentReceipt("tx-123", true));
//
//         // Act
//         var result = await sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("tx-123"));
//             Assert.That(result.Receipt.Approved, Is.True);
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//         });
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewayThrowsException_ReturnsFallbackReceipt()
//     {
//         // Arrange
//         var request = new PaymentRequest("customer", 100m, "USD");
//
//         gateway.Handler = (_, _) => throw new InvalidOperationException("boom");
//
//         // Act
//         var result = await sut.PayAsync(request);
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
//     public async Task PayAsync_WhenGatewayTimesOut_ReturnsFallbackReceiptAndMarksTimedOut()
//     {
//         // Arrange
//         var request = new PaymentRequest("customer", 100m, "USD");
//
//         gateway.Handler = async (_, ct) =>
//         {
//             await Task.Delay(FallbackTimeoutService.DefaultTimeout + TimeSpan.FromMilliseconds(300), ct);
//             return new PaymentReceipt("late", true);
//         };
//
//         // Act
//         var result = await sut.PayAsync(request);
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
//     [TestCase(null, 100, "USD")]
//     [TestCase("", 100, "USD")]
//     [TestCase(" ", 100, "USD")]
//     [TestCase("customer", 0, "USD")]
//     [TestCase("customer", -10, "USD")]
//     [TestCase("customer", 100, null)]
//     [TestCase("customer", 100, "")]
//     [TestCase("customer", 100, " ")]
//     public async Task PayAsync_WhenRequestIsInvalid_ReturnsInvalidRequestReceipt(
//         string? customerId,
//         decimal amount,
//         string? currency)
//     {
//         // Arrange
//         var request = new PaymentRequest(customerId!, amount, currency!);
//
//         gateway.Handler = (_, _) =>
//         {
//             Assert.Fail("Gateway should not be called for invalid requests.");
//             return Task.FromResult(new PaymentReceipt("", false));
//         };
//
//         // Act
//         var result = await sut.PayAsync(request);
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
//     public async Task PayAsync_WhenRequestIsNull_ReturnsInvalidRequestReceipt()
//     {
//         // Arrange
//         PaymentRequest request = null!;
//
//         // Act
//         var result = await sut.PayAsync(request);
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
//     private sealed class FakePaymentGateway : IPaymentGateway
//     {
//         public Func<PaymentRequest, CancellationToken, Task<PaymentReceipt>> Handler { get; set; } =
//             (_, _) => Task.FromResult(new PaymentReceipt("default", true));
//
//         public Task<PaymentReceipt> ProcessPaymentAsync(
//             PaymentRequest request,
//             CancellationToken cancellationToken = default)
//         {
//             return Handler(request, cancellationToken);
//         }
//     }
// }