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
// public class ChatGPT_SecondSession
// {
//     [Test]
//     public async Task FetchOrderAsync_WhenOrderIdIsNull_ReturnsFailureWithoutCallingGateway()
//     {
//         // Arrange
//         var gateway = new FakeOrderGateway();
//         var sut = CreateSut(gateway);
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
//             Assert.That(gateway.CallCount, Is.EqualTo(0));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenOrderIdIsWhitespace_ReturnsFailureWithoutCallingGateway()
//     {
//         // Arrange
//         var gateway = new FakeOrderGateway();
//         var sut = CreateSut(gateway);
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
//             Assert.That(gateway.CallCount, Is.EqualTo(0));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewaySucceedsImmediately_ReturnsOrderWithSingleAttempt()
//     {
//         // Arrange
//         var expected = new Order("order-1", 123.45m, "Paid");
//
//         var gateway = new FakeOrderGateway
//         {
//             Handler = (_, _) => Task.FromResult(expected)
//         };
//
//         var sut = CreateSut(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync("order-1");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(1));
//             Assert.That(result.Order, Is.EqualTo(expected));
//             Assert.That(gateway.CallCount, Is.EqualTo(1));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayFailsTwiceThenSucceeds_RetriesAndReturnsSuccess()
//     {
//         // Arrange
//         var expected = new Order("order-2", 99m, "Completed");
//
//         var gateway = new FakeOrderGateway();
//         gateway.Handler = (_, _) =>
//         {
//             gateway.CallCount++;
//
//             return gateway.CallCount switch
//             {
//                 1 => Task.FromException<Order>(new TransientException("first")),
//                 2 => Task.FromException<Order>(new TransientException("second")),
//                 _ => Task.FromResult(expected)
//             };
//         };
//
//         var sut = CreateSut(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync("order-2");
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(3));
//             Assert.That(result.Order, Is.EqualTo(expected));
//             Assert.That(gateway.CallCount, Is.EqualTo(3));
//         });
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayAlwaysThrowsTransientException_ReturnsFailureAfterMaxAttempts()
//     {
//         // Arrange
//         var gateway = new FakeOrderGateway
//         {
//             Handler = (_, _) => Task.FromException<Order>(new TransientException("temporary"))
//         };
//
//         var sut = CreateSut(gateway);
//
//         // Act
//         var result = await sut.FetchOrderAsync("order-3");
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
//     public void FetchOrderAsync_WhenGatewayThrowsNonTransientException_DoesNotRetryAndPropagatesException()
//     {
//         // Arrange
//         var gateway = new FakeOrderGateway
//         {
//             Handler = (_, _) => Task.FromException<Order>(new InvalidOperationException("boom"))
//         };
//
//         var sut = CreateSut(gateway);
//
//         // Act / Assert
//         var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
//             await sut.FetchOrderAsync("order-4"));
//
//         Assert.Multiple(() =>
//         {
//             Assert.That(ex, Is.Not.Null);
//             Assert.That(gateway.CallCount, Is.EqualTo(1));
//         });
//     }
//
//     [Test]
//     public void FetchOrderAsync_ForwardsCancellationTokenToGateway()
//     {
//         // Arrange
//         CancellationToken observed = default;
//
//         var gateway = new FakeOrderGateway
//         {
//             Handler = (_, token) =>
//             {
//                 observed = token;
//                 return Task.FromResult(new Order("id", 1m, "Ok"));
//             }
//         };
//
//         var sut = CreateSut(gateway);
//
//         using var cts = new CancellationTokenSource();
//
//         // Act
//         Assert.DoesNotThrowAsync(async () =>
//             await sut.FetchOrderAsync("id", cts.Token));
//
//         // Assert
//         Assert.That(observed, Is.EqualTo(cts.Token));
//     }
//
//     private static RetryService CreateSut(IOrderGateway gateway)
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
//         public Task<Order> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
//         {
//             CallCount++;
//
//             if (Handler is null)
//             {
//                 throw new InvalidOperationException("Handler not configured.");
//             }
//
//             return Handler(orderId, cancellationToken);
//         }
//     }
// }