// using LlmNUnitStudy.Api.Exceptions;
// using LlmNUnitStudy.Api.Gateways.Orders;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.Retry;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: LlmNUnitStudy.Tests.Services | class: RetryServiceTests   
//
// namespace LlmNUnitStudy.Tests.Services.Retry;
//
// [TestFixture]
// public class Claude_SecondSession
// {
//     private IRetryService retryService = null!;
//     private MockOrderGateway mockGateway = null!;
//
//     [SetUp]
//     public void SetUp()
//     {
//         mockGateway = new MockOrderGateway();
//
//         var services = new ServiceCollection();
//         services.AddResiliencePipelines();
//         services.AddSingleton<IOrderGateway>(mockGateway);
//         services.AddSingleton<IRetryService, RetryService>();
//
//         var provider = services.BuildServiceProvider();
//         retryService = provider.GetRequiredService<IRetryService>();
//     }
//
//     // ── Invalid orderId ──────────────────────────────────────────────────────
//
//     [TestCase(null)]
//     [TestCase("")]
//     [TestCase("   ")]
//     public async Task FetchOrderAsync_InvalidOrderId_ReturnsFailureWithZeroAttempts(string? orderId)
//     {
//         // Arrange – nothing to configure; gateway should never be called
//
//         // Act
//         var result = await retryService.FetchOrderAsync(orderId!);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Attempts, Is.EqualTo(0));
//             Assert.That(result.Order, Is.Null);
//         });
//     }
//
//     [TestCase(null)]
//     [TestCase("")]
//     [TestCase("   ")]
//     public async Task FetchOrderAsync_InvalidOrderId_GatewayIsNeverCalled(string? orderId)
//     {
//         // Arrange
//         // Act
//         await retryService.FetchOrderAsync(orderId!);
//
//         // Assert
//         Assert.That(mockGateway.CallCount, Is.EqualTo(0));
//     }
//
//     // ── Successful first attempt ─────────────────────────────────────────────
//
//     [Test]
//     public async Task FetchOrderAsync_GatewaySucceedsFirstAttempt_ReturnsSuccess()
//     {
//         // Arrange
//         var expected = new Order("ord-1", 99.99m, "Confirmed");
//         mockGateway.SetResult(expected);
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-1");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Order, Is.EqualTo(expected));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewaySucceedsFirstAttempt_ExactlyOneAttemptMade()
//     {
//         // Arrange
//         mockGateway.SetResult(new Order("ord-1", 99.99m, "Confirmed"));
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-1");
//
//         // Assert
//         Assert.That(result.Attempts, Is.EqualTo(1));
//     }
//
//     // ── Transient failure then success ───────────────────────────────────────
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayFailsOnceThenSucceeds_ReturnsSuccess()
//     {
//         // Arrange
//         var expected = new Order("ord-2", 50m, "Pending");
//         mockGateway.SetTransientFailuresThenSuccess(failureCount: 1, expected);
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-2");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Order, Is.EqualTo(expected));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayFailsOnceThenSucceeds_TwoAttemptsMade()
//     {
//         // Arrange
//         var expected = new Order("ord-2", 50m, "Pending");
//         mockGateway.SetTransientFailuresThenSuccess(failureCount: 1, expected);
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-2");
//
//         // Assert
//         Assert.That(result.Attempts, Is.EqualTo(2));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayFailsTwiceThenSucceeds_ReturnsSuccess()
//     {
//         // Arrange
//         var expected = new Order("ord-3", 150m, "Shipped");
//         mockGateway.SetTransientFailuresThenSuccess(failureCount: 2, expected);
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-3");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Order, Is.EqualTo(expected));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayFailsTwiceThenSucceeds_ThreeAttemptsMade()
//     {
//         // Arrange
//         var expected = new Order("ord-3", 150m, "Shipped");
//         mockGateway.SetTransientFailuresThenSuccess(failureCount: 2, expected);
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-3");
//
//         // Assert
//         Assert.That(result.Attempts, Is.EqualTo(3));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayFailsMaxRetryTimesThenSucceeds_ReturnsSuccess()
//     {
//         // Arrange – pipeline allows 3 retries (4 total attempts)
//         var expected = new Order("ord-4", 200m, "Delivered");
//         mockGateway.SetTransientFailuresThenSuccess(failureCount: 3, expected);
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-4");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Order, Is.EqualTo(expected));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayFailsMaxRetryTimesThenSucceeds_FourAttemptsMade()
//     {
//         // Arrange
//         var expected = new Order("ord-4", 200m, "Delivered");
//         mockGateway.SetTransientFailuresThenSuccess(failureCount: 3, expected);
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-4");
//
//         // Assert
//         Assert.That(result.Attempts, Is.EqualTo(4));
//     }
//
//     // ── Exhausted retries ────────────────────────────────────────────────────
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayAlwaysThrowsTransientException_ReturnsFailure()
//     {
//         // Arrange – always throws; pipeline exhausts 3 retries
//         mockGateway.SetAlwaysThrowsTransient();
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-5");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Order, Is.Null);
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayAlwaysThrowsTransientException_FourAttemptsMade()
//     {
//         // Arrange – 1 initial + 3 retries = 4 total
//         mockGateway.SetAlwaysThrowsTransient();
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-5");
//
//         // Assert
//         Assert.That(result.Attempts, Is.EqualTo(4));
//     }
//
//     // ── Non-transient (unexpected) exception ─────────────────────────────────
//
//     [Test]
//     public void FetchOrderAsync_GatewayThrowsNonTransientException_ExceptionPropagates()
//     {
//         // Arrange
//         mockGateway.SetThrowsException(new InvalidOperationException("fatal"));
//
//         // Act & Assert
//         Assert.ThrowsAsync<InvalidOperationException>(
//             () => retryService.FetchOrderAsync("ord-6"));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayThrowsNonTransientException_OnlyOneAttemptMade()
//     {
//         // Arrange
//         mockGateway.SetThrowsException(new InvalidOperationException("fatal"));
//
//         // Act
//         try { await retryService.FetchOrderAsync("ord-6"); } catch { /* expected */ }
//
//         // Assert – pipeline should not retry non-transient exceptions
//         Assert.That(mockGateway.CallCount, Is.EqualTo(1));
//     }
//
//     // ── Cancellation ─────────────────────────────────────────────────────────
//
//     [Test]
//     public void FetchOrderAsync_CancelledToken_ThrowsOperationCanceledException()
//     {
//         // Arrange
//         mockGateway.SetAlwaysThrowsTransient();
//         using var cts = new CancellationTokenSource();
//         cts.Cancel();
//
//         // Act & Assert
//         Assert.ThrowsAsync<OperationCanceledException>(
//             () => retryService.FetchOrderAsync("ord-7", cts.Token));
//     }
//
//     // ── Order data integrity ──────────────────────────────────────────────────
//
//     [Test]
//     public async Task FetchOrderAsync_GatewaySucceeds_ReturnedOrderMatchesGatewayResponse()
//     {
//         // Arrange
//         var expected = new Order("ord-8", 1234.56m, "Processing");
//         mockGateway.SetResult(expected);
//
//         // Act
//         var result = await retryService.FetchOrderAsync("ord-8");
//
//         // Assert
//         Assert.That(result.Order, Is.EqualTo(expected));
//     }
// }
//
// // ── Test double ───────────────────────────────────────────────────────────────
//
// internal sealed class MockOrderGateway : IOrderGateway
// {
//     private Func<Task<Order>>? _behavior;
//     public int CallCount { get; private set; }
//
//     public void SetResult(Order order) =>
//         _behavior = () => Task.FromResult(order);
//
//     public void SetAlwaysThrowsTransient() =>
//         _behavior = () => throw new TransientException("transient");
//
//     public void SetThrowsException(Exception ex) =>
//         _behavior = () => throw ex;
//
//     public void SetTransientFailuresThenSuccess(int failureCount, Order successOrder)
//     {
//         var remaining = failureCount;
//         _behavior = () =>
//         {
//             if (remaining > 0)
//             {
//                 remaining--;
//                 throw new TransientException("transient");
//             }
//             return Task.FromResult(successOrder);
//         };
//     }
//
//     public Task<Order> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
//     {
//         cancellationToken.ThrowIfCancellationRequested();
//         CallCount++;
//         return _behavior?.Invoke() ?? throw new InvalidOperationException("MockOrderGateway behavior not configured.");
//     }
// }