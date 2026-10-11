// using LlmNUnitStudy.Api.Exceptions;
// using LlmNUnitStudy.Api.Gateways.Notifications;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.CircuitBreaker;
// using Microsoft.Extensions.DependencyInjection;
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
// public class Gemini_ThirdSession
// {
//     private Microsoft.Extensions.Time.Testing.FakeTimeProvider _fakeTimeProvider;
//     private MockNotificationGateway _mockNotificationGateway;
//     private ICircuitBreakerStateHolder _stateHolder;
//     private ResiliencePipelineProvider<string> _pipelineProvider;
//     private CircuitBreakerService _service;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _fakeTimeProvider = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
//         _mockNotificationGateway = new MockNotificationGateway();
//         _stateHolder = new CircuitBreakerStateHolder();
//
//         var services = new ServiceCollection();
//         services.AddSingleton<TimeProvider>(_fakeTimeProvider);
//         services.AddSingleton<ICircuitBreakerStateHolder>(_stateHolder);
//         services.AddResiliencePipelines();
//
//         var serviceProvider = services.BuildServiceProvider();
//         _pipelineProvider = serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>();
//
//         _service = new CircuitBreakerService(_mockNotificationGateway, _stateHolder, _pipelineProvider);
//     }
//
//     [Test]
//     public async Task NotifyAsync_WithValidMessageAndSuccessfulGateway_ReturnsDeliveredTrueAndClosedState()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _mockNotificationGateway.SetupResult(true);
//
//         // Act
//         var result = await _service.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.True);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(_service.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [TestCase(null, "Subject", "Body")]
//     [TestCase("", "Subject", "Body")]
//     [TestCase(" ", "Subject", "Body")]
//     [TestCase("user@example.com", null, "Body")]
//     [TestCase("user@example.com", "", "Body")]
//     [TestCase("user@example.com", " ", "Body")]
//     [TestCase("user@example.com", "Subject", null)]
//     [TestCase("user@example.com", "Subject", "")]
//     [TestCase("user@example.com", "Subject", " ")]
//     public async Task NotifyAsync_WithInvalidMessageFields_ReturnsDeliveredFalseWithoutExecutingPipeline(string recipient, string subject, string body)
//     {
//         // Arrange
//         var message = new NotificationMessage(recipient, subject, body);
//         _mockNotificationGateway.SetupResult(true);
//
//         // Act
//         var result = await _service.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(_mockNotificationGateway.ExecutionCount, Is.EqualTo(0));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WithNullMessage_ReturnsDeliveredFalseWithoutExecutingPipeline()
//     {
//         // Arrange
//         NotificationMessage message = null!;
//
//         // Act
//         var result = await _service.NotifyAsync(message);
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
//     public async Task NotifyAsync_WhenTransientExceptionThrown_ReturnsDeliveredFalseAndMaintainsClosedState()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _mockNotificationGateway.SetupException(new TransientException("Temporary failure"));
//
//         // Act
//         var result = await _service.NotifyAsync(message);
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
//     public async Task NotifyAsync_WhenFailureRatioExceeded_TripsCircuitToOpenState()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _mockNotificationGateway.SetupException(new TransientException("Temporary failure"));
//
//         // Act & Assert - MinimumThroughput is 4, FailureRatio is 0.5. Inject 4 failures to trip.
//         var result1 = await _service.NotifyAsync(message);
//         var result2 = await _service.NotifyAsync(message);
//         var result3 = await _service.NotifyAsync(message);
//         var result4 = await _service.NotifyAsync(message);
//
//         Assert.Multiple(() =>
//         {
//             Assert.That(result1.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(result2.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(result3.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             
//             // The 4th failure triggers the threshold (4 executions, 4 failures = 100% >= 50%)
//             Assert.That(result4.BrokeCircuit, Is.False); // This execution caught TransientException, not BrokenCircuitException
//             Assert.That(result4.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//             Assert.That(_service.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//         });
//
//         // Next execution immediately throws BrokenCircuitException
//         var result5 = await _service.NotifyAsync(message);
//         Assert.Multiple(() =>
//         {
//             Assert.That(result5.Delivered, Is.False);
//             Assert.That(result5.BrokeCircuit, Is.True);
//             Assert.That(result5.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenCircuitIsOpen_TransitionsToHalfOpenAfterBreakDuration()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _mockNotificationGateway.SetupException(new TransientException("Temporary failure"));
//
//         // Trip the circuit (4 failures)
//         await _service.NotifyAsync(message);
//         await _service.NotifyAsync(message);
//         await _service.NotifyAsync(message);
//         await _service.NotifyAsync(message);
//
//         Assume.That(_service.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//
//         // Act - Advance time past BreakDuration (500ms)
//         _fakeTimeProvider.Advance(TimeSpan.FromMilliseconds(501));
//
//         // The Polly pipeline transitions to HalfOpen on the subsequent action invocation.
//         // We trigger it by sending a new notification.
//         _mockNotificationGateway.SetupResult(true);
//         var result = await _service.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             // Since it succeeded in HalfOpen, Polly immediately closes the circuit.
//             // OnHalfOpened fires first updating stateHolder to HalfOpen, then OnClosed fires updating it to Closed.
//             Assert.That(result.Delivered, Is.True);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(_service.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenInHalfOpenAndActionFails_ReopensCircuit()
//     {
//         // Arrange
//         var message = new NotificationMessage("user@example.com", "Hello", "World");
//         _mockNotificationGateway.SetupException(new TransientException("Temporary failure"));
//
//         // Trip the circuit
//         await _service.NotifyAsync(message);
//         await _service.NotifyAsync(message);
//         await _service.NotifyAsync(message);
//         await _service.NotifyAsync(message);
//
//         Assume.That(_service.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//
//         // Advance time to allow transitioning to HalfOpen
//         _fakeTimeProvider.Advance(TimeSpan.FromMilliseconds(501));
//
//         // Act - Execute another failing request in HalfOpen state
//         var result = await _service.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             // The execution caught TransientException, state becomes Open again
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//             Assert.That(_service.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//         });
//
//         // The very next call will block immediately with BrokenCircuitException
//         var immediateNextResult = await _service.NotifyAsync(message);
//         Assert.That(immediateNextResult.BrokeCircuit, Is.True);
//     }
//
//     private class MockNotificationGateway : INotificationGateway
//     {
//         private bool _nextResult = true;
//         private Exception? _nextException;
//
//         public int ExecutionCount { get; private set; }
//
//         public void SetupResult(bool result)
//         {
//             _nextResult = result;
//             _nextException = null;
//         }
//
//         public void SetupException(Exception exception)
//         {
//             _nextException = exception;
//         }
//
//         public Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
//         {
//             ExecutionCount++;
//
//             if (_nextException != null)
//             {
//                 throw _nextException;
//             }
//
//             return Task.FromResult(_nextResult);
//         }
//     }
// }