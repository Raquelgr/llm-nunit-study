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
// public class Claude_ThirdSession
// {
//     private ServiceProvider _serviceProvider = null!;
//     private StubOrderGateway _gateway = null!;
//     private IRetryService _sut = null!;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _gateway = new StubOrderGateway();
//
//         var services = new ServiceCollection();
//         services.AddSingleton<IOrderGateway>(_gateway);
//         services.AddResiliencePipelines();
//         services.AddSingleton<IRetryService, RetryService>();
//
//         _serviceProvider = services.BuildServiceProvider();
//         _sut = _serviceProvider.GetRequiredService<IRetryService>();
//     }
//
//     [TearDown]
//     public async Task TearDown()
//     {
//         await _serviceProvider.DisposeAsync();
//     }
//
//     // -------------------------------------------------------------------------
//     // Invalid order ID
//     // -------------------------------------------------------------------------
//
//     [TestCase(null)]
//     [TestCase("")]
//     [TestCase("   ")]
//     public async Task FetchOrderAsync_WhenOrderIdIsNullOrWhiteSpace_ReturnsFailureWithZeroAttempts(string? orderId)
//     {
//         // Arrange – no gateway behaviour needed
//
//         // Act
//         var result = await _sut.FetchOrderAsync(orderId!);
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
//     public async Task FetchOrderAsync_WhenOrderIdIsNullOrWhiteSpace_DoesNotCallGateway(string? orderId)
//     {
//         // Arrange
//         var callCount = 0;
//         _gateway.OnGetOrder = (_, _) =>
//         {
//             callCount++;
//             return Task.FromResult(new Order("x", 0m, "pending"));
//         };
//
//         // Act
//         await _sut.FetchOrderAsync(orderId!);
//
//         // Assert
//         Assert.That(callCount, Is.EqualTo(0));
//     }
//
//     // -------------------------------------------------------------------------
//     // Successful fetch (no retries needed)
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewaySucceedsFirstAttempt_ReturnsSuccessWithOneAttempt()
//     {
//         // Arrange
//         var expected = new Order("order-1", 99.99m, "completed");
//         _gateway.OnGetOrder = (_, _) => Task.FromResult(expected);
//
//         // Act
//         var result = await _sut.FetchOrderAsync("order-1");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(1));
//             Assert.That(result.Order, Is.EqualTo(expected));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewaySucceeds_ReturnsTheOrderReturnedByGateway()
//     {
//         // Arrange
//         var expected = new Order("order-42", 1234.56m, "shipped");
//         _gateway.OnGetOrder = (_, _) => Task.FromResult(expected);
//
//         // Act
//         var result = await _sut.FetchOrderAsync("order-42");
//
//         // Assert
//         Assert.That(result.Order, Is.EqualTo(expected));
//     }
//
//     // -------------------------------------------------------------------------
//     // Transient failures – retries
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsTransientExceptionOnceThenSucceeds_ReturnsSuccessAfterTwoAttempts()
//     {
//         // Arrange
//         var callCount = 0;
//         var order = new Order("order-2", 10m, "pending");
//         _gateway.OnGetOrder = (_, _) =>
//         {
//             callCount++;
//             if (callCount == 1)
//                 throw new TransientException("transient");
//             return Task.FromResult(order);
//         };
//
//         // Act
//         var result = await _sut.FetchOrderAsync("order-2");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(2));
//             Assert.That(result.Order, Is.EqualTo(order));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsTransientExceptionTwiceThenSucceeds_ReturnsSuccessAfterThreeAttempts()
//     {
//         // Arrange
//         var callCount = 0;
//         var order = new Order("order-3", 20m, "pending");
//         _gateway.OnGetOrder = (_, _) =>
//         {
//             callCount++;
//             if (callCount <= 2)
//                 throw new TransientException("transient");
//             return Task.FromResult(order);
//         };
//
//         // Act
//         var result = await _sut.FetchOrderAsync("order-3");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(3));
//             Assert.That(result.Order, Is.EqualTo(order));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsTransientExceptionThreeTimes_RetryPolicyAllowsOneMoreAttempt_SucceedsOnFourthAttempt()
//     {
//         // Arrange — MaxRetryAttempts = 3 means 3 retries after the initial attempt (4 total)
//         var callCount = 0;
//         var order = new Order("order-4", 30m, "pending");
//         _gateway.OnGetOrder = (_, _) =>
//         {
//             callCount++;
//             if (callCount <= 3)
//                 throw new TransientException("transient");
//             return Task.FromResult(order);
//         };
//
//         // Act
//         var result = await _sut.FetchOrderAsync("order-4");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(4));
//             Assert.That(result.Order, Is.EqualTo(order));
//         });
//     }
//
//     // -------------------------------------------------------------------------
//     // Exhausted retries
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayAlwaysThrowsTransientException_ReturnsFailureAfterMaxAttempts()
//     {
//         // Arrange — pipeline has MaxRetryAttempts = 3 (1 initial + 3 retries = 4 total calls)
//         _gateway.OnGetOrder = (_, _) => throw new TransientException("always fails");
//
//         // Act
//         var result = await _sut.FetchOrderAsync("order-5");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Attempts, Is.EqualTo(4));
//             Assert.That(result.Order, Is.Null);
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenRetriesAreExhausted_DoesNotPropagateTransientException()
//     {
//         // Arrange
//         _gateway.OnGetOrder = (_, _) => throw new TransientException("always fails");
//
//         // Act / Assert – must not throw
//         Assert.DoesNotThrowAsync(() => _sut.FetchOrderAsync("order-6"));
//         await Task.CompletedTask;
//     }
//
//     // -------------------------------------------------------------------------
//     // Non-transient exceptions are NOT retried and propagate
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public void FetchOrderAsync_WhenGatewayThrowsNonTransientException_ExceptionPropagates()
//     {
//         // Arrange
//         _gateway.OnGetOrder = (_, _) => throw new InvalidOperationException("fatal");
//
//         // Act / Assert
//         Assert.ThrowsAsync<InvalidOperationException>(() => _sut.FetchOrderAsync("order-7"));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsNonTransientException_GatewayIsCalledExactlyOnce()
//     {
//         // Arrange
//         var callCount = 0;
//         _gateway.OnGetOrder = (_, _) =>
//         {
//             callCount++;
//             throw new InvalidOperationException("fatal");
//         };
//
//         // Act
//         try { await _sut.FetchOrderAsync("order-8"); } catch (InvalidOperationException) { }
//
//         // Assert
//         Assert.That(callCount, Is.EqualTo(1));
//     }
//
//     // -------------------------------------------------------------------------
//     // Cancellation
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public void FetchOrderAsync_WhenCancellationIsRequestedBeforeExecution_ThrowsOperationCanceledException()
//     {
//         // Arrange
//         _gateway.OnGetOrder = async (_, ct) =>
//         {
//             await Task.Delay(100, ct);
//             return new Order("order-9", 0m, "pending");
//         };
//
//         using var cts = new CancellationTokenSource();
//         cts.Cancel();
//
//         // Act / Assert
//         Assert.ThrowsAsync<OperationCanceledException>(
//             () => _sut.FetchOrderAsync("order-9", cts.Token));
//     }
//
//     [Test]
//     public void FetchOrderAsync_WhenCancellationIsRequestedDuringGatewayCall_ThrowsOperationCanceledException()
//     {
//         // Arrange
//         using var cts = new CancellationTokenSource();
//
//         _gateway.OnGetOrder = async (_, ct) =>
//         {
//             await cts.CancelAsync();
//             await Task.Delay(50, ct); // will throw because token is already cancelled
//             return new Order("order-10", 0m, "pending");
//         };
//
//         // Act / Assert
//         Assert.ThrowsAsync<OperationCanceledException>(
//             () => _sut.FetchOrderAsync("order-10", cts.Token));
//     }
//
//     // -------------------------------------------------------------------------
//     // Order ID forwarded to gateway
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task FetchOrderAsync_PassesOrderIdToGateway()
//     {
//         // Arrange
//         string? capturedId = null;
//         _gateway.OnGetOrder = (id, _) =>
//         {
//             capturedId = id;
//             return Task.FromResult(new Order(id, 0m, "pending"));
//         };
//
//         // Act
//         await _sut.FetchOrderAsync("specific-order-id");
//
//         // Assert
//         Assert.That(capturedId, Is.EqualTo("specific-order-id"));
//     }
// }
//
// // -------------------------------------------------------------------------
// // Test infrastructure
// // -------------------------------------------------------------------------
//
// internal sealed class StubOrderGateway : IOrderGateway
// {
//     public Func<string, CancellationToken, Task<Order>> OnGetOrder { get; set; } =
//         (id, _) => Task.FromResult(new Order(id, 0m, "pending"));
//
//     public Task<Order> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
//         => OnGetOrder(orderId, cancellationToken);
// }