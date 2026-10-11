// using LlmNUnitStudy.Api.Exceptions;
// using LlmNUnitStudy.Api.Gateways.Notifications;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.CircuitBreaker;
// using Microsoft.Extensions.DependencyInjection;
// using Moq;
// using NUnit.Framework;
// using Polly.Registry;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: LlmNUnitStudy.Api.Tests.Services.CircuitBreaker | class: CircuitBreakerServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.CircuitBreaker;
//
// [TestFixture]
// public class Gemini_SecondSession
// {
//     private Mock<INotificationGateway> _notificationGatewayMock;
//     private ICircuitBreakerStateHolder _stateHolder;
//     private Microsoft.Extensions.Time.Testing.FakeTimeProvider _fakeTimeProvider;
//     private ResiliencePipelineProvider<string> _pipelineProvider;
//     private CircuitBreakerService _sut;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _notificationGatewayMock = new Mock<INotificationGateway>(MockBehavior.Strict);
//         _stateHolder = new CircuitBreakerStateHolder();
//         _fakeTimeProvider = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
//
//         var services = new ServiceCollection();
//         services.AddSingleton<TimeProvider>(_fakeTimeProvider);
//         services.AddSingleton<ICircuitBreakerStateHolder>(_stateHolder);
//         services.AddResiliencePipelines();
//
//         var serviceProvider = services.BuildServiceProvider();
//         _pipelineProvider = serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>();
//
//         _sut = new CircuitBreakerService(_notificationGatewayMock.Object, _stateHolder, _pipelineProvider);
//     }
//
//     [Test]
//     public void CurrentState_ShouldReflectStateHolderState()
//     {
//         // Arrange
//         _stateHolder.SetState(CircuitBreakerState.Open);
//
//         // Act
//         var result = _sut.CurrentState;
//
//         // Assert
//         Assert.That(result, Is.EqualTo(CircuitBreakerState.Open));
//     }
//
//     [TestCase(null, "Subject", "Body")]
//     [TestCase("", "Subject", "Body")]
//     [TestCase(" ", "Subject", "Body")]
//     [TestCase("Recipient", null, "Body")]
//     [TestCase("Recipient", "", "Body")]
//     [TestCase("Recipient", " ", "Body")]
//     [TestCase("Recipient", "Subject", null)]
//     [TestCase("Recipient", "Subject", "")]
//     [TestCase("Recipient", "Subject", " ")]
//     public async Task NotifyAsync_WhenMessageIsInvalid_ShouldReturnUndeliveredWithoutBreakingCircuit(string recipient, string subject, string body)
//     {
//         // Arrange
//         var invalidMessage = new NotificationMessage(recipient, subject, body);
//
//         // Act
//         var result = await _sut.NotifyAsync(invalidMessage);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenMessageIsNull_ShouldReturnUndeliveredWithoutBreakingCircuit()
//     {
//         // Arrange & Act
//         var result = await _sut.NotifyAsync(null!);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [TestCase(true)]
//     [TestCase(false)]
//     public async Task NotifyAsync_WhenGatewaySucceeds_ShouldReturnGatewayResult(bool gatewayResponse)
//     {
//         // Arrange
//         var message = new NotificationMessage("user@test.com", "Hello", "World");
//         
//         _notificationGatewayMock
//             .Setup(g => g.SendNotificationAsync(message, It.IsAny<CancellationToken>()))
//             .ReturnsAsync(gatewayResponse);
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.EqualTo(gatewayResponse));
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenGatewayThrowsTransientException_ShouldReturnUndeliveredAndCaptureExceptionInPolly()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@test.com", "Hello", "World");
//
//         _notificationGatewayMock
//             .Setup(g => g.SendNotificationAsync(message, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(new TransientException("Temporary network issue"));
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenFailureRatioThresholdIsMet_ShouldOpenCircuit()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@test.com", "Hello", "World");
//
//         _notificationGatewayMock
//             .Setup(g => g.SendNotificationAsync(message, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(new TransientException("Transient failure"));
//
//         // Act & Assert - Execute 4 requests (MinimumThroughput threshold)
//         // With FailureRatio = 0.5, 2 failures out of 4 requests will satisfy the threshold.
//         // We will execute all 4 as failures to guarantee the opening criteria.
//         
//         var result1 = await _sut.NotifyAsync(message);
//         var result2 = await _sut.NotifyAsync(message);
//         var result3 = await _sut.NotifyAsync(message);
//         var result4 = await _sut.NotifyAsync(message);
//
//         // The 5th request should immediately hit the open circuit breaker without invoking the gateway
//         var result5 = await _sut.NotifyAsync(message);
//
//         Assert.Multiple(() =>
//         {
//             Assert.That(result1.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(result4.CurrentState, Is.EqualTo(CircuitBreakerState.Open), "Circuit should change to Open after meeting failure thresholds.");
//             Assert.That(result5.Delivered, Is.False);
//             Assert.That(result5.BrokeCircuit, Is.True);
//             Assert.That(result5.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//         });
//         
//         _notificationGatewayMock.Verify(g => g.SendNotificationAsync(message, It.IsAny<CancellationToken>()), Times.Exactly(4));
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenCircuitIsOpenAndBreakDurationExpires_ShouldTransitionToHalfOpen()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@test.com", "Hello", "World");
//
//         _notificationGatewayMock
//             .Setup(g => g.SendNotificationAsync(message, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(new TransientException("Transient failure"));
//
//         // Force circuit to Open state (4 consecutive failures)
//         await _sut.NotifyAsync(message);
//         await _sut.NotifyAsync(message);
//         await _sut.NotifyAsync(message);
//         await _sut.NotifyAsync(message);
//
//         Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//
//         // Act - Advance time past BreakDuration (500ms)
//         _fakeTimeProvider.Advance(TimeSpan.FromMilliseconds(501));
//
//         // Setup gateway to succeed for the half-open trial action
//         _notificationGatewayMock
//             .Setup(g => g.SendNotificationAsync(message, It.IsAny<CancellationToken>()))
//             .ReturnsAsync(true);
//
//         // This trial call moves the strategy execution internally, matching standard Polly v8 mechanics
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.True);
//             Assert.That(result.BrokeCircuit, Is.False);
//             // Successful action in HalfOpen transitions it straight back to Closed
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenCircuitIsHalfOpenAndActionFails_ShouldReopenCircuit()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@test.com", "Hello", "World");
//
//         _notificationGatewayMock
//             .Setup(g => g.SendNotificationAsync(message, It.IsAny<CancellationToken>()))
//             .ThrowsAsync(new TransientException("Transient failure"));
//
//         // Force circuit to Open state
//         await _sut.NotifyAsync(message);
//         await _sut.NotifyAsync(message);
//         await _sut.NotifyAsync(message);
//         await _sut.NotifyAsync(message);
//
//         // Move into timeframe allowed for Half-Open activation
//         _fakeTimeProvider.Advance(TimeSpan.FromMilliseconds(501));
//
//         // Act - Next execution fails while trying to close/test the pipeline
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False); // Caught as TransientException, not BrokenCircuitException
//             Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open), "Circuit should switch back to Open upon trial failure.");
//         });
//     }
// }