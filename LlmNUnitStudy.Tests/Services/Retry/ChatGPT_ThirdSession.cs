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
// // Original -> namespace: not changed | class: RetryServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.Retry;
//
// [TestFixture]
// public class ChatGPT_ThirdSession
// {
//     [Test]
//     public async Task FetchOrderAsync_WhenOrderIdIsNull_ReturnsFailureWithoutCallingGateway()
//     {
//         // Arrange
//         var gateway = new FakeOrderGateway();
//         var service = CreateService(gateway);
//
//         // Act
//         var result = await service.FetchOrderAsync(null!);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Attempts, Is.EqualTo(0));
//             Assert.That(result.Order, Is.Null);
//             Assert.That(gateway.CallCount, Is.EqualTo(0));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenOrderIdIsWhitespace_ReturnsFailureWithoutCallingGateway()
//     {
//         // Arrange
//         var gateway = new FakeOrderGateway();
//         var service = CreateService(gateway);
//
//         // Act
//         var result = await service.FetchOrderAsync("   ");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Attempts, Is.EqualTo(0));
//             Assert.That(result.Order, Is.Null);
//             Assert.That(gateway.CallCount, Is.EqualTo(0));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewaySucceedsImmediately_ReturnsSuccessAfterOneAttempt()
//     {
//         // Arrange
//         var expectedOrder = new Order("order-1", 123.45m, "Completed");
//
//         var gateway = new FakeOrderGateway
//         {
//             Handler = (_, _) => Task.FromResult(expectedOrder)
//         };
//
//         var service = CreateService(gateway);
//
//         // Act
//         var result = await service.FetchOrderAsync(expectedOrder.Id);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(1));
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//             Assert.That(gateway.CallCount, Is.EqualTo(1));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayFailsTwiceThenSucceeds_ReturnsSuccessAfterThreeAttempts()
//     {
//         // Arrange
//         var expectedOrder = new Order("order-2", 50m, "Paid");
//
//         var gateway = new FakeOrderGateway();
//         gateway.Handler = (_, _) =>
//         {
//             gateway.CallCount++;
//
//             return gateway.CallCount switch
//             {
//                 1 => Task.FromException<Order>(new TransientException("First failure")),
//                 2 => Task.FromException<Order>(new TransientException("Second failure")),
//                 _ => Task.FromResult(expectedOrder)
//             };
//         };
//
//         var service = CreateService(gateway);
//
//         gateway.CallCount = 0;
//
//         // Act
//         var result = await service.FetchOrderAsync(expectedOrder.Id);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(3));
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//             Assert.That(gateway.CallCount, Is.EqualTo(3));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayAlwaysThrowsTransientException_ReturnsFailureAfterFourAttempts()
//     {
//         // Arrange
//         var gateway = new FakeOrderGateway
//         {
//             Handler = (_, _) => Task.FromException<Order>(new TransientException("Transient"))
//         };
//
//         var service = CreateService(gateway);
//
//         // Act
//         var result = await service.FetchOrderAsync("order-3");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Attempts, Is.EqualTo(4));
//             Assert.That(result.Order, Is.Null);
//             Assert.That(gateway.CallCount, Is.EqualTo(4));
//         });
//     }
//
//     [Test]
//     public void FetchOrderAsync_WhenGatewayThrowsNonTransientException_PropagatesException()
//     {
//         // Arrange
//         var gateway = new FakeOrderGateway
//         {
//             Handler = (_, _) => Task.FromException<Order>(new InvalidOperationException("Fatal"))
//         };
//
//         var service = CreateService(gateway);
//
//         // Act & Assert
//         var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
//             await service.FetchOrderAsync("order-4"));
//
//         Assert.Multiple(() =>
//         {
//             Assert.That(ex!.Message, Is.EqualTo("Fatal"));
//             Assert.That(gateway.CallCount, Is.EqualTo(1));
//         });
//     }
//
//     private static RetryService CreateService(IOrderGateway gateway)
//     {
//         var services = new ServiceCollection();
//
//         services.AddResiliencePipelines();
//
//         var provider = services.BuildServiceProvider();
//
//         var pipelineProvider = provider.GetRequiredService<ResiliencePipelineProvider<string>>();
//
//         return new RetryService(gateway, pipelineProvider);
//     }
//
//     private sealed class FakeOrderGateway : IOrderGateway
//     {
//         public int CallCount { get; set; }
//
//         public Func<string, CancellationToken, Task<Order>>? Handler { get; set; }
//
//         public async Task<Order> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
//         {
//             CallCount++;
//
//             if (Handler is null)
//             {
//                 throw new InvalidOperationException("Handler not configured.");
//             }
//
//             return await Handler(orderId, cancellationToken);
//         }
//     }
// }