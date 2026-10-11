// using LlmNUnitStudy.Api.Exceptions;
// using LlmNUnitStudy.Api.Gateways.Orders;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.Retry;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
// using Polly.Registry;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: LlmNUnitStudy.Tests.Services | class: RetryServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.Retry;
//
// [TestFixture]
// public class Claude_FirstSession
// {
//     private ServiceProvider serviceProvider = null!;
//     private ResiliencePipelineProvider<string> pipelineProvider = null!;
//
//     [SetUp]
//     public void SetUp()
//     {
//         var services = new ServiceCollection();
//         services.AddResiliencePipelines();
//         serviceProvider = services.BuildServiceProvider();
//         pipelineProvider = serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>();
//     }
//
//     [TearDown]
//     public void TearDown()
//     {
//         serviceProvider.Dispose();
//     }
//
//     private RetryService CreateService(IOrderGateway gateway) =>
//         new RetryService(gateway, pipelineProvider);
//
//     // --- Invalid orderId tests ---
//
//     [Test]
//     public async Task FetchOrderAsync_NullOrderId_ReturnsFailureWithZeroAttempts()
//     {
//         // Arrange
//         var gateway = new StubOrderGateway(_ => Task.FromResult(new Order("x", 1m, "ok")));
//         var sut = CreateService(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync(null!);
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
//     [Test]
//     public async Task FetchOrderAsync_EmptyOrderId_ReturnsFailureWithZeroAttempts()
//     {
//         // Arrange
//         var gateway = new StubOrderGateway(_ => Task.FromResult(new Order("x", 1m, "ok")));
//         var sut = CreateService(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync(string.Empty);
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
//     [Test]
//     public async Task FetchOrderAsync_WhitespaceOrderId_ReturnsFailureWithZeroAttempts()
//     {
//         // Arrange
//         var gateway = new StubOrderGateway(_ => Task.FromResult(new Order("x", 1m, "ok")));
//         var sut = CreateService(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync("   ");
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
//     // --- Success on first attempt ---
//
//     [Test]
//     public async Task FetchOrderAsync_GatewaySucceedsImmediately_ReturnsSuccessWithOneAttempt()
//     {
//         // Arrange
//         var expectedOrder = new Order("order-1", 99.99m, "Completed");
//         var gateway = new StubOrderGateway(_ => Task.FromResult(expectedOrder));
//         var sut = CreateService(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync("order-1");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(1));
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//         });
//     }
//
//     // --- Retry on TransientException then success ---
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayThrowsOnceTransientThenSucceeds_ReturnsSuccessWithTwoAttempts()
//     {
//         // Arrange
//         var expectedOrder = new Order("order-2", 10m, "Pending");
//         var callCount = 0;
//         var gateway = new StubOrderGateway(_ =>
//         {
//             callCount++;
//             if (callCount == 1) throw new TransientException("temporary");
//             return Task.FromResult(expectedOrder);
//         });
//         var sut = CreateService(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync("order-2");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(2));
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayThrowsTwiceTransientThenSucceeds_ReturnsSuccessWithThreeAttempts()
//     {
//         // Arrange
//         var expectedOrder = new Order("order-3", 50m, "Shipped");
//         var callCount = 0;
//         var gateway = new StubOrderGateway(_ =>
//         {
//             callCount++;
//             if (callCount < 3) throw new TransientException("temporary");
//             return Task.FromResult(expectedOrder);
//         });
//         var sut = CreateService(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync("order-3");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(3));
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//         });
//     }
//
//     // --- Exhausted retries (MaxRetryAttempts = 3, so 1 initial + 3 retries = 4 total) ---
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayAlwaysThrowsTransient_ReturnsFailureAfterFourAttempts()
//     {
//         // Arrange
//         var gateway = new StubOrderGateway(_ => throw new TransientException("always fails"));
//         var sut = CreateService(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync("order-4");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Attempts, Is.EqualTo(4)); // 1 initial + 3 retries
//             Assert.That(result.Order, Is.Null);
//         });
//     }
//
//     // --- Non-transient exception is not retried and propagates ---
//
//     [Test]
//     public void FetchOrderAsync_GatewayThrowsNonTransientException_ExceptionPropagates()
//     {
//         // Arrange
//         var gateway = new StubOrderGateway(_ => throw new InvalidOperationException("non-transient"));
//         var sut = CreateService(gateway);
//
//         // Act & Assert
//         Assert.ThrowsAsync<InvalidOperationException>(() => sut.FetchOrderAsync("order-5"));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_GatewayThrowsNonTransientException_OnlyOneAttemptMade()
//     {
//         // Arrange
//         var callCount = 0;
//         var gateway = new StubOrderGateway(_ =>
//         {
//             callCount++;
//             throw new InvalidOperationException("non-transient");
//         });
//         var sut = CreateService(gateway);
//
//         // Act
//         try { await sut.FetchOrderAsync("order-5b"); } catch (InvalidOperationException) { }
//
//         // Assert
//         Assert.That(callCount, Is.EqualTo(1));
//     }
//
//     // --- Cancellation ---
//
//     [Test]
//     public async Task FetchOrderAsync_CancellationRequestedBeforeCall_ThrowsOrReturnsGracefully()
//     {
//         // Arrange
//         using var cts = new CancellationTokenSource();
//         await cts.CancelAsync();
//
//         var gateway = new StubOrderGateway(async ct =>
//         {
//             ct.ThrowIfCancellationRequested();
//             return await Task.FromResult(new Order("x", 1m, "ok"));
//         });
//         var sut = CreateService(gateway);
//
//         // Act & Assert
//         Assert.ThrowsAsync<OperationCanceledException>(() => sut.FetchOrderAsync("order-6", cts.Token));
//     }
//
//     // --- Order data integrity ---
//
//     [Test]
//     public async Task FetchOrderAsync_Success_ReturnsExactOrderFromGateway()
//     {
//         // Arrange
//         var expectedOrder = new Order("ABC-123", 1234.56m, "Delivered");
//         var gateway = new StubOrderGateway(_ => Task.FromResult(expectedOrder));
//         var sut = CreateService(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync("ABC-123");
//
//         // Assert
//         Assert.That(result.Order, Is.EqualTo(expectedOrder));
//         Assert.That(result.Order!.Id, Is.EqualTo("ABC-123"));
//         Assert.That(result.Order.Total, Is.EqualTo(1234.56m));
//         Assert.That(result.Order.Status, Is.EqualTo("Delivered"));
//     }
//
//     // --- Stub helper ---
//
//     private sealed class StubOrderGateway : IOrderGateway
//     {
//         private readonly Func<CancellationToken, Task<Order>> _handler;
//
//         public StubOrderGateway(Func<CancellationToken, Task<Order>> handler)
//         {
//             _handler = handler;
//         }
//
//         public Task<Order> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
//             => _handler(cancellationToken);
//     }
// }