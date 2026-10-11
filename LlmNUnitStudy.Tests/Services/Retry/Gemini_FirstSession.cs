// using LlmNUnitStudy.Api.Exceptions;
// using LlmNUnitStudy.Api.Gateways.Orders;
// using LlmNUnitStudy.Api.Services.Retry;
// using Moq;
// using NUnit.Framework;
// using Polly;
// using Polly.Registry;
// using Polly.Retry;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: LlmNUnitStudy.Api.Tests.Services.Retry | class: RetryServiceTests   
//
// namespace LlmNUnitStudy.Tests.Services.Retry;
//
// [TestFixture]
// public class Gemini_FirstSession
// {
//     private Mock<IOrderGateway> _orderGatewayMock;
//     private ResiliencePipelineProvider<string> _pipelineProvider;
//     private RetryService _sut;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _orderGatewayMock = new Mock<IOrderGateway>();
//
//         // Build a real Polly v8 pipeline matching the production configuration
//         var registry = new ResiliencePipelineRegistry<string>();
//         registry.TryAddBuilder<Order>(RetryService.PipelineKey, (builder, context) =>
//         {
//             builder.AddRetry(new RetryStrategyOptions<Order>
//             {
//                 MaxRetryAttempts = 3,
//                 BackoffType = DelayBackoffType.Constant,
//                 Delay = TimeSpan.Zero,
//                 ShouldHandle = new PredicateBuilder<Order>().Handle<TransientException>()
//             });
//         });
//
//         _pipelineProvider = registry;
//         _sut = new RetryService(_orderGatewayMock.Object, _pipelineProvider);
//     }
//
//     [TestCase(null)]
//     [TestCase("")]
//     [TestCase(" ")]
//     public async Task FetchOrderAsync_WhenOrderIdIsInvalid_ReturnsUnsuccessfulResultImmediately(string invalidOrderId)
//     {
//         // Arrange & Act
//         var result = await _sut.FetchOrderAsync(invalidOrderId, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Attempts, Is.EqualTo(0));
//             Assert.That(result.Order, Is.Null);
//         });
//         _orderGatewayMock.Verify(x => x.GetOrderAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewaySucceedsFirstTime_ReturnsSuccessWithOneAttempt()
//     {
//         // Arrange
//         var orderId = "ORD-123";
//         var expectedOrder = new Order(orderId, 99.99m, "Completed");
//
//         _orderGatewayMock
//             .Setup(x => x.GetOrderAsync(orderId, It.IsAny<CancellationToken>()))
//             .ReturnsAsync(expectedOrder);
//
//         // Act
//         var result = await _sut.FetchOrderAsync(orderId, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(1));
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//         });
//         _orderGatewayMock.Verify(x => x.GetOrderAsync(orderId, It.IsAny<CancellationToken>()), Times.Once);
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsTransientExceptionThenSucceeds_ReturnsSuccessWithCorrectAttemptCount()
//     {
//         // Arrange
//         var orderId = "ORD-123";
//         var expectedOrder = new Order(orderId, 45.50m, "Processing");
//
//         _orderGatewayMock
//             .SetupSequence(x => x.GetOrderAsync(orderId, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(new TransientException("Temporary network glitch"))
//             .ThrowsAsync(new TransientException("Database busy"))
//             .ReturnsAsync(expectedOrder);
//
//         // Act
//         var result = await _sut.FetchOrderAsync(orderId, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(3)); // 1 initial + 2 retries
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//         });
//         _orderGatewayMock.Verify(x => x.GetOrderAsync(orderId, It.IsAny<CancellationToken>()), Times.Exactly(3));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayExceedsMaxRetryAttempts_ReturnsFailureWithTotalAttemptsCount()
//     {
//         // Arrange
//         var orderId = "ORD-123";
//
//         _orderGatewayMock
//             .Setup(x => x.GetOrderAsync(orderId, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(new TransientException("Persistent downstream failure"));
//
//         // Act
//         var result = await _sut.FetchOrderAsync(orderId, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Attempts, Is.EqualTo(4)); // 1 initial attempt + 3 retries
//             Assert.That(result.Order, Is.Null);
//         });
//         _orderGatewayMock.Verify(x => x.GetOrderAsync(orderId, It.IsAny<CancellationToken>()), Times.Exactly(4));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsNonTransientException_BubblesUpExceptionAndDoesNotRetry()
//     {
//         // Arrange
//         var orderId = "ORD-123";
//         var nonTransientException = new InvalidOperationException("Fatal account misconfiguration");
//
//         _orderGatewayMock
//             .Setup(x => x.GetOrderAsync(orderId, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(nonTransientException);
//
//         // Act & Assert
//         var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => 
//             await _sut.FetchOrderAsync(orderId, CancellationToken.None));
//
//         Assert.That(exception, Is.SameAs(nonTransientException));
//         _orderGatewayMock.Verify(x => x.GetOrderAsync(orderId, It.IsAny<CancellationToken>()), Times.Once);
//     }
// }