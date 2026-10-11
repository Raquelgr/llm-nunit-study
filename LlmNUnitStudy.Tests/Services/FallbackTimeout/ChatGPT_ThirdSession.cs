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
// public class ChatGPT_ThirdSession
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
//         services.AddSingleton<TimeProvider>(TimeProvider.System);
//
//         gateway = new FakePaymentGateway();
//         services.AddSingleton<IPaymentGateway>(gateway);
//
//         services.AddResiliencePipelines();
//
//         services.AddTransient<IFallbackTimeoutService, FallbackTimeoutService>();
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
//         var expected = new PaymentReceipt("tx-123", true);
//         gateway.Handler = (_, _) => Task.FromResult(expected);
//
//         var request = new PaymentRequest("customer", 10m, "USD");
//
//         // Act
//         var result = await sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt, Is.EqualTo(expected));
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//             Assert.That(gateway.CallCount, Is.EqualTo(1));
//         });
//     }
//
//     [Test]
//     public async Task PayAsync_WhenGatewayThrowsException_ReturnsFallbackReceipt()
//     {
//         // Arrange
//         gateway.Handler = (_, _) => throw new InvalidOperationException("boom");
//
//         var request = new PaymentRequest("customer", 10m, "USD");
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
//     public async Task PayAsync_WhenGatewayTimesOut_ReturnsFallbackReceiptAndSetsTimedOut()
//     {
//         // Arrange
//         gateway.Handler = async (_, ct) =>
//         {
//             await Task.Delay(TimeSpan.FromSeconds(5), ct);
//             return new PaymentReceipt("never", true);
//         };
//
//         var request = new PaymentRequest("customer", 10m, "USD");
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
//     [Test]
//     public async Task PayAsync_WhenRequestIsNull_ReturnsInvalidRequestReceiptWithoutCallingGateway()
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
//             Assert.That(gateway.CallCount, Is.Zero);
//         });
//     }
//
//     [TestCase("")]
//     [TestCase(" ")]
//     public async Task PayAsync_WhenCustomerIdIsInvalid_ReturnsInvalidRequestReceipt(string customerId)
//     {
//         // Arrange
//         var request = new PaymentRequest(customerId, 10m, "USD");
//
//         // Act
//         var result = await sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//             Assert.That(gateway.CallCount, Is.Zero);
//         });
//     }
//
//     [TestCase("")]
//     [TestCase(" ")]
//     public async Task PayAsync_WhenCurrencyIsInvalid_ReturnsInvalidRequestReceipt(string currency)
//     {
//         // Arrange
//         var request = new PaymentRequest("customer", 10m, currency);
//
//         // Act
//         var result = await sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//             Assert.That(gateway.CallCount, Is.Zero);
//         });
//     }
//
//     [TestCase(0)]
//     [TestCase(-1)]
//     [TestCase(-100)]
//     public async Task PayAsync_WhenAmountIsNotPositive_ReturnsInvalidRequestReceipt(decimal amount)
//     {
//         // Arrange
//         var request = new PaymentRequest("customer", amount, "USD");
//
//         // Act
//         var result = await sut.PayAsync(request);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
//             Assert.That(result.UsedFallback, Is.False);
//             Assert.That(result.TimedOut, Is.False);
//             Assert.That(gateway.CallCount, Is.Zero);
//         });
//     }
//
//     private sealed class FakePaymentGateway : IPaymentGateway
//     {
//         public int CallCount { get; private set; }
//
//         public Func<PaymentRequest, CancellationToken, Task<PaymentReceipt>> Handler { get; set; } =
//             (_, _) => Task.FromResult(new PaymentReceipt("default", true));
//
//         public Task<PaymentReceipt> ProcessPaymentAsync(
//             PaymentRequest request,
//             CancellationToken cancellationToken = default)
//         {
//             CallCount++;
//             return Handler(request, cancellationToken);
//         }
//     }
// }