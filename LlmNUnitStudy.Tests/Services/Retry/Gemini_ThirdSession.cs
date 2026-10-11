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
// public class Gemini_ThirdSession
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
//         // Replicate the exact Polly pipeline configuration used in production
//         var registry = new ResiliencePipelineRegistry<string>();
//         registry.TryAddBuilder<Order>(RetryService.PipelineKey, (builder, _) =>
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
//     [TestCase("")]
//     [TestCase(" ")]
//     [TestCase(null)]
//     public async Task FetchOrderAsync_WhenOrderIdIsInvalid_ReturnsFailureImmediately(string invalidOrderId)
//     {
//         // Arrange
//         var cancellationToken = CancellationToken.None;
//
//         // Act
//         var result = await _sut.FetchOrderAsync(invalidOrderId, cancellationToken);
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
//         const string orderId = "order-123";
//         var expectedOrder = new Order(orderId, 99.99m, "Completed");
//         var cancellationToken = CancellationToken.None;
//
//         _orderGatewayMock
//             .Setup(x => x.GetOrderAsync(orderId, cancellationToken))
//             .ReturnsAsync(expectedOrder);
//
//         // Act
//         var result = await _sut.FetchOrderAsync(orderId, cancellationToken);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(1));
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//         });
//         _orderGatewayMock.Verify(x => x.GetOrderAsync(orderId, cancellationToken), Times.Once);
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsTransientExceptionThenSucceeds_RetriesAndReturnsSuccess()
//     {
//         // Arrange
//         const string orderId = "order-123";
//         var expectedOrder = new Order(orderId, 150.00m, "Processing");
//         var cancellationToken = CancellationToken.None;
//
//         _orderGatewayMock
//             .SetupSequence(x => x.GetOrderAsync(orderId, cancellationToken))
//             .ThrowsAsync(new TransientException("Temporary network glitch"))
//             .ThrowsAsync(new TransientException("Database busy"))
//             .ReturnsAsync(expectedOrder);
//
//         // Act
//         var result = await _sut.FetchOrderAsync(orderId, cancellationToken);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.True);
//             Assert.That(result.Attempts, Is.EqualTo(3)); // 1 initial try + 2 retries
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//         });
//         _orderGatewayMock.Verify(x => x.GetOrderAsync(orderId, cancellationToken), Times.Exactly(3));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayExceedsMaxRetryAttempts_ReturnsFailureWithTotalAttemptsCount()
//     {
//         // Arrange
//         const string orderId = "order-123";
//         var cancellationToken = CancellationToken.None;
//
//         _orderGatewayMock
//             .Setup(x => x.GetOrderAsync(orderId, cancellationToken))
//             .ThrowsAsync(new TransientException("Persistent transient failure"));
//
//         // Act
//         var result = await _sut.FetchOrderAsync(orderId, cancellationToken);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             // MaxRetryAttempts = 3 means 1 initial execution + 3 retries = 4 total attempts
//             Assert.That(result.Attempts, Is.EqualTo(4));
//             Assert.That(result.Order, Is.Null);
//         });
//         _orderGatewayMock.Verify(x => x.GetOrderAsync(orderId, cancellationToken), Times.Exactly(4));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsNonTransientException_BubblesUpExceptionAndDoesNotRetry()
//     {
//         // Arrange
//         const string orderId = "order-123";
//         var cancellationToken = CancellationToken.None;
//         var nonTransientException = new InvalidOperationException("Fatal account error");
//
//         _orderGatewayMock
//             .Setup(x => x.GetOrderAsync(orderId, cancellationToken))
//             .ThrowsAsync(nonTransientException);
//
//         // Act & Assert
//         var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => 
//             await _sut.FetchOrderAsync(orderId, cancellationToken));
//
//         Assert.That(exception, Is.SameAs(nonTransientException));
//         _orderGatewayMock.Verify(x => x.GetOrderAsync(orderId, cancellationToken), Times.Once);
//     }
// }