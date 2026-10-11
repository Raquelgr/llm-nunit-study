// using LlmNUnitStudy.Api.Exceptions;
// using LlmNUnitStudy.Api.Gateways.Notifications;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.CircuitBreaker;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
// using NUnit.Framework.Legacy;
// using Polly.Registry;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: LlmNUnitStudy.Api.Tests.Services.CircuitBreaker | class: CircuitBreakerServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.CircuitBreaker;
//
// [TestFixture]
// public class Gemini_FirstSession
// {
//     private FakeNotificationGateway _fakeNotificationGateway;
//     private ICircuitBreakerStateHolder _stateHolder;
//     private ResiliencePipelineProvider<string> _pipelineProvider;
//     private FakeTimeProvider _fakeTimeProvider;
//     private CircuitBreakerService _sut;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _fakeNotificationGateway = new FakeNotificationGateway();
//         _stateHolder = new CircuitBreakerStateHolder();
//         _fakeTimeProvider = new FakeTimeProvider();
//
//         var services = new ServiceCollection();
//         services.AddSingleton<TimeProvider>(_fakeTimeProvider);
//         services.AddSingleton(_stateHolder);
//         services.AddResiliencePipelines();
//
//         var serviceProvider = services.BuildServiceProvider();
//         _pipelineProvider = serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>();
//
//         _sut = new CircuitBreakerService(_fakeNotificationGateway, _stateHolder, _pipelineProvider);
//     }
//
//     [Test]
//     public async Task NotifyAsync_WithValidMessage_DeliversSuccessfullyAndReturnsClosedState()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _fakeNotificationGateway.SetupSuccess(true);
//
//         // Act
//         var result = await _sut.NotifyAsync(message, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.True);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [TestCase(null, "Subject", "Body")]
//     [TestCase("", "Subject", "Body")]
//     [TestCase("   ", "Subject", "Body")]
//     [TestCase("user@example.com", null, "Body")]
//     [TestCase("user@example.com", "", "Body")]
//     [TestCase("user@example.com", "   ", "Body")]
//     [TestCase("user@example.com", "Subject", null)]
//     [TestCase("user@example.com", "Subject", "")]
//     [TestCase("user@example.com", "Subject", "   ")]
//     public async Task NotifyAsync_WithInvalidMessage_ReturnsNotDeliveredWithoutInvokingGateway(string recipient, string subject, string body)
//     {
//         // Arrange
//         var message = recipient == null && subject == null && body == null ? null : new NotificationMessage(recipient, subject, body);
//
//         // Act
//         var result = await _sut.NotifyAsync(message, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(_fakeNotificationGateway.CallCount, Is.Zero);
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenTransientExceptionOccurs_ReturnsNotDeliveredAndKeepsCircuitClosedIfUnderThreshold()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _fakeNotificationGateway.SetupException(new TransientException("Temporary error"));
//
//         // Act
//         var result = await _sut.NotifyAsync(message, CancellationToken.None);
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
//     public async Task NotifyAsync_WhenFailureRatioExceeded_BreaksCircuitAndTransitionsToOpenState()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _fakeNotificationGateway.SetupException(new TransientException("Temporary error"));
//
//         // Act & Assert - Circuit Breaker configuration: FailureRatio 0.5, MinimumThroughput 4
//         // Execute 4 failing calls to trigger the circuit breaker opening
//         var result1 = await _sut.NotifyAsync(message, CancellationToken.None);
//         var result2 = await _sut.NotifyAsync(message, CancellationToken.None);
//         var result3 = await _sut.NotifyAsync(message, CancellationToken.None);
//         var result4 = await _sut.NotifyAsync(message, CancellationToken.None);
//
//         // The 5th execution should immediately catch BrokenCircuitException and return BrokeCircuit = true
//         var result5 = await _sut.NotifyAsync(message, CancellationToken.None);
//
//         Assert.Multiple(() =>
//         {
//             Assert.That(result1.BrokeCircuit, Is.False);
//             Assert.That(result2.BrokeCircuit, Is.False);
//             Assert.That(result3.BrokeCircuit, Is.False);
//             Assert.That(result4.BrokeCircuit, Is.False);
//
//             Assert.That(result5.Delivered, Is.False);
//             Assert.That(result5.BrokeCircuit, Is.True);
//             Assert.That(result5.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//             Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenCircuitIsOpen_TransitionsToHalfOpenAfterBreakDuration()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _fakeNotificationGateway.SetupException(new TransientException("Temporary error"));
//
//         // Trigger Open State (4 failures)
//         await _sut.NotifyAsync(message, CancellationToken.None);
//         await _sut.NotifyAsync(message, CancellationToken.None);
//         await _sut.NotifyAsync(message, CancellationToken.None);
//         await _sut.NotifyAsync(message, CancellationToken.None);
//
//         ClassicAssert.AreEqual(CircuitBreakerState.Open, _sut.CurrentState);
//
//         // Act - Advance time past BreakDuration (500ms)
//         _fakeTimeProvider.Advance(TimeSpan.FromMilliseconds(501));
//
//         // Next execution triggers the pipeline to check state and move to HalfOpen
//         _fakeNotificationGateway.SetupSuccess(true);
//         var result = await _sut.NotifyAsync(message, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.True);
//             Assert.That(result.BrokeCircuit, Is.False);
//             // After a successful action in HalfOpen, Polly configuration automatically closes the circuit again
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenInHalfOpenAndCallFails_ReopensCircuit()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _fakeNotificationGateway.SetupException(new TransientException("Temporary error"));
//
//         // Trigger Open State
//         await _sut.NotifyAsync(message, CancellationToken.None);
//         await _sut.NotifyAsync(message, CancellationToken.None);
//         await _sut.NotifyAsync(message, CancellationToken.None);
//         await _sut.NotifyAsync(message, CancellationToken.None);
//
//         // Advance time to allow Half-Open transition
//         _fakeTimeProvider.Advance(TimeSpan.FromMilliseconds(501));
//
//         // Keep gateway failing so the trial call in Half-Open fails
//         _fakeNotificationGateway.SetupException(new TransientException("Persistent temporary error"));
//
//         // Act
//         var result = await _sut.NotifyAsync(message, CancellationToken.None);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             // The initial trial action throws TransientException, which Polly catches, triggers OnOpened, and propagates out as TransientException or re-breaks.
//             // Under Polly v8, a failing trial call in HalfOpen immediately transitions back to Open.
//             Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//         });
//     }
//
//     #region Test Fakes
//
//     private class FakeNotificationGateway : INotificationGateway
//     {
//         private bool _nextResult;
//         private Exception _exceptionToThrow;
//
//         public int CallCount { get; private set; }
//
//         public void SetupSuccess(bool result)
//         {
//             _nextResult = result;
//             _exceptionToThrow = null;
//         }
//
//         public void SetupException(Exception exception)
//         {
//             _exceptionToThrow = exception;
//         }
//
//         public Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
//         {
//             CallCount++;
//
//             if (_exceptionToThrow != null)
//             {
//                 throw _exceptionToThrow;
//             }
//
//             return Task.FromResult(_nextResult);
//         }
//     }
//
//     private class FakeTimeProvider : TimeProvider
//     {
//         private DateTimeOffset _utcNow = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
//
//         public override DateTimeOffset GetUtcNow() => _utcNow;
//
//         public void Advance(TimeSpan duration)
//         {
//             _utcNow = _utcNow.Add(duration);
//         }
//     }
//
//     #endregion
// }