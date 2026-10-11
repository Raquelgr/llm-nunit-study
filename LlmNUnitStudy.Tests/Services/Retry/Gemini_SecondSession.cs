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
// public class Gemini_SecondSession
// {
//     private Mock<IOrderGateway> _orderGatewayMock;
//     private Mock<ResiliencePipelineProvider<string>> _pipelineProviderMock;
//     private RetryService _sut;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _orderGatewayMock = new Mock<IOrderGateway>();
//         _pipelineProviderMock = new Mock<ResiliencePipelineProvider<string>>();
//
//         // Configure a real Polly pipeline mirroring the registration to ensure proper execution behavior
//         var pipeline = new ResiliencePipelineBuilder<Order>()
//             .AddRetry(new RetryStrategyOptions<Order>
//             {
//                 MaxRetryAttempts = 3,
//                 BackoffType = DelayBackoffType.Constant,
//                 Delay = TimeSpan.Zero,
//                 ShouldHandle = new PredicateBuilder<Order>().Handle<TransientException>()
//             })
//             .Build();
//
//         _pipelineProviderMock
//             .Setup(p => p.GetPipeline<Order>(RetryService.PipelineKey))
//             .Returns(pipeline);
//
//         _sut = new RetryService(_orderGatewayMock.Object, _pipelineProviderMock.Object);
//     }
//
//     [TestCase(null)]
//     [TestCase("")]
//     [TestCase("   ")]
//     public async Task FetchOrderAsync_WhenOrderIdIsInvalid_ReturnsUnsuccessfulResultImmediately(string invalidOrderId)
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
//         _orderGatewayMock.Verify(g => g.GetOrderAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewaySucceedsOnFirstAttempt_ReturnsSuccessfulResultWithOneAttempt()
//     {
//         // Arrange
//         const string orderId = "ORD-123";
//         var expectedOrder = new Order(orderId, 99.99m, "Processed");
//         var cancellationToken = CancellationToken.None;
//
//         _orderGatewayMock
//             .Setup(g => g.GetOrderAsync(orderId, cancellationToken))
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
//         _orderGatewayMock.Verify(g => g.GetOrderAsync(orderId, cancellationToken), Times.Once);
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsTransientExceptionThenSucceeds_RetriesAndReturnsSuccessfulResult()
//     {
//         // Arrange
//         const string orderId = "ORD-456";
//         var expectedOrder = new Order(orderId, 150.00m, "Completed");
//         var cancellationToken = CancellationToken.None;
//
//         _orderGatewayMock
//             .SetupSequence(g => g.GetOrderAsync(orderId, cancellationToken))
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
//             Assert.That(result.Attempts, Is.EqualTo(3)); // 1 initial + 2 retries
//             Assert.That(result.Order, Is.EqualTo(expectedOrder));
//         });
//         _orderGatewayMock.Verify(g => g.GetOrderAsync(orderId, cancellationToken), Times.Exactly(3));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayExceedsMaxRetryAttempts_ReturnsUnsuccessfulResultWithTotalAttemptsCount()
//     {
//         // Arrange
//         const string orderId = "ORD-789";
//         var cancellationToken = CancellationToken.None;
//
//         _orderGatewayMock
//             .Setup(g => g.GetOrderAsync(orderId, cancellationToken))
//             .ThrowsAsync(new TransientException("Persistent transient failure"));
//
//         // Act
//         var result = await _sut.FetchOrderAsync(orderId, cancellationToken);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Success, Is.False);
//             Assert.That(result.Attempts, Is.EqualTo(4)); // 1 initial execution + 3 retries = 4 total attempts
//             Assert.That(result.Order, Is.Null);
//         });
//         _orderGatewayMock.Verify(g => g.GetOrderAsync(orderId, cancellationToken), Times.Exactly(4));
//     }
//
//     [Test]
//     public async Task FetchOrderAsync_WhenGatewayThrowsNonTransientException_BubblesUpExceptionWithoutRetrying()
//     {
//         // Arrange
//         const string orderId = "ORD-000";
//         var cancellationToken = CancellationToken.None;
//         var nonTransientException = new InvalidOperationException("Fatal business rule violation");
//
//         _orderGatewayMock
//             .Setup(g => g.GetOrderAsync(orderId, cancellationToken))
//             .ThrowsAsync(nonTransientException);
//
//         // Act & Assert
//         var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => 
//             await _sut.FetchOrderAsync(orderId, cancellationToken));
//
//         Assert.That(exception, Is.SameAs(nonTransientException));
//         _orderGatewayMock.Verify(g => g.GetOrderAsync(orderId, cancellationToken), Times.Once);
//     }
// }