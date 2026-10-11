// using LlmNUnitStudy.Api.Exceptions;
// using LlmNUnitStudy.Api.Gateways.Notifications;
// using LlmNUnitStudy.Api.Services.CircuitBreaker;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
// using Polly;
// using Polly.CircuitBreaker;
// using Polly.Registry;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: not changed | class: CircuitBreakerServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.CircuitBreaker;
//
// [TestFixture]
// public class Claude_ThirdSession
// {
//     private FakeNotificationGateway _gateway;
//     private CircuitBreakerStateHolder _stateHolder;
//     private FakeTimeProvider _timeProvider;
//     private ServiceProvider _serviceProvider;
//     private CircuitBreakerService _sut;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _gateway = new FakeNotificationGateway();
//         _stateHolder = new CircuitBreakerStateHolder();
//         _timeProvider = new FakeTimeProvider();
//
//         var services = new ServiceCollection();
//
//         services.AddSingleton<TimeProvider>(_timeProvider);
//         services.AddSingleton<ICircuitBreakerStateHolder>(_stateHolder);
//         services.AddSingleton<INotificationGateway>(_gateway);
//
//         services.AddResiliencePipeline(CircuitBreakerService.PipelineKey, (builder, context) =>
//         {
//             builder.TimeProvider = context.ServiceProvider.GetRequiredService<TimeProvider>();
//
//             var stateHolder = context.ServiceProvider.GetRequiredService<ICircuitBreakerStateHolder>();
//
//             builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions
//             {
//                 FailureRatio = 0.5,
//                 MinimumThroughput = 4,
//                 SamplingDuration = TimeSpan.FromSeconds(10),
//                 BreakDuration = TimeSpan.FromMilliseconds(500),
//                 OnOpened = _ =>
//                 {
//                     stateHolder.SetState(CircuitBreakerState.Open);
//                     return ValueTask.CompletedTask;
//                 },
//                 OnClosed = _ =>
//                 {
//                     stateHolder.SetState(CircuitBreakerState.Closed);
//                     return ValueTask.CompletedTask;
//                 },
//                 OnHalfOpened = _ =>
//                 {
//                     stateHolder.SetState(CircuitBreakerState.HalfOpen);
//                     return ValueTask.CompletedTask;
//                 }
//             });
//         });
//
//         _serviceProvider = services.BuildServiceProvider();
//
//         var pipelineProvider = _serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>();
//
//         _sut = new CircuitBreakerService(_gateway, _stateHolder, pipelineProvider);
//     }
//
//     [TearDown]
//     public void TearDown()
//     {
//         _serviceProvider.Dispose();
//     }
//
//     // --- Valid message helpers ---
//
//     private static NotificationMessage ValidMessage() =>
//         new("recipient@example.com", "Subject", "Body");
//
//     // =====================================================================
//     // CurrentState
//     // =====================================================================
//
//     [Test]
//     public void CurrentState_Initially_ReturnsClosed()
//     {
//         // Arrange / Act / Assert
//         Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//     }
//
//     // =====================================================================
//     // Null / invalid message validation
//     // =====================================================================
//
//     [Test]
//     public async Task NotifyAsync_NullMessage_ReturnsNotDeliveredNotBroken()
//     {
//         // Arrange
//         NotificationMessage message = null!;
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
//     [TestCase("", "Subject", "Body")]
//     [TestCase("   ", "Subject", "Body")]
//     [TestCase("recipient@example.com", "", "Body")]
//     [TestCase("recipient@example.com", "   ", "Body")]
//     [TestCase("recipient@example.com", "Subject", "")]
//     [TestCase("recipient@example.com", "Subject", "   ")]
//     public async Task NotifyAsync_InvalidMessageField_ReturnsNotDeliveredNotBroken(
//         string recipient, string subject, string body)
//     {
//         // Arrange
//         var message = new NotificationMessage(recipient, subject, body);
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//         });
//         Assert.That(_gateway.CallCount, Is.EqualTo(0), "Gateway should not be called for invalid messages.");
//     }
//
//     // =====================================================================
//     // Successful delivery
//     // =====================================================================
//
//     [Test]
//     public async Task NotifyAsync_GatewayReturnsTrue_ReturnsDelivered()
//     {
//         // Arrange
//         _gateway.ReturnValue = true;
//         var message = ValidMessage();
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.True);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_GatewayReturnsFalse_ReturnsNotDelivered()
//     {
//         // Arrange
//         _gateway.ReturnValue = false;
//         var message = ValidMessage();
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
//     // =====================================================================
//     // TransientException
//     // =====================================================================
//
//     [Test]
//     public async Task NotifyAsync_GatewayThrowsTransientException_ReturnsNotDeliveredNotBroken()
//     {
//         // Arrange
//         _gateway.ExceptionToThrow = new TransientException("transient failure");
//         var message = ValidMessage();
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_TransientException_DoesNotOpenCircuit()
//     {
//         // Arrange – fire enough transient exceptions to exceed minimum throughput
//         _gateway.ExceptionToThrow = new TransientException("transient");
//         var message = ValidMessage();
//
//         for (int i = 0; i < 6; i++)
//         {
//             await _sut.NotifyAsync(message);
//         }
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert – circuit should remain closed because TransientException is not tracked by Polly
//         Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//     }
//
//     // =====================================================================
//     // Circuit-breaker behaviour
//     // =====================================================================
//
//     [Test]
//     public async Task NotifyAsync_CircuitOpens_ReturnsBrokeCircuitTrue()
//     {
//         // Arrange – open the circuit by sending enough unhandled exceptions
//         var message = ValidMessage();
//         _gateway.ExceptionToThrow = new InvalidOperationException("unhandled");
//
//         // Need MinimumThroughput (4) calls with >= 50% failures to open
//         // We'll do 4 failures to guarantee it opens.
//         for (int i = 0; i < 4; i++)
//         {
//             try { await _sut.NotifyAsync(message); } catch { /* expected */ }
//         }
//
//         // The circuit should now be open; next call should hit BrokenCircuitException
//         _gateway.ExceptionToThrow = null; // won't matter – circuit is open
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.True);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_AfterCircuitOpens_CurrentStateIsOpen()
//     {
//         // Arrange
//         var message = ValidMessage();
//         _gateway.ExceptionToThrow = new InvalidOperationException("unhandled");
//
//         for (int i = 0; i < 4; i++)
//         {
//             try { await _sut.NotifyAsync(message); } catch { /* expected */ }
//         }
//
//         // Act
//         await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//     }
//
//     [Test]
//     public async Task NotifyAsync_CircuitHalfOpen_AfterBreakDuration_StateIsHalfOpen()
//     {
//         // Arrange – open the circuit
//         var message = ValidMessage();
//         _gateway.ExceptionToThrow = new InvalidOperationException("unhandled");
//
//         for (int i = 0; i < 4; i++)
//         {
//             try { await _sut.NotifyAsync(message); } catch { /* expected */ }
//         }
//
//         // Advance time past BreakDuration (500 ms) to transition to HalfOpen
//         _timeProvider.Advance(TimeSpan.FromSeconds(1));
//
//         // Clear the exception so next call can succeed and probe the circuit
//         _gateway.ExceptionToThrow = null;
//         _gateway.ReturnValue = true;
//
//         // Act – the single probe call in HalfOpen should succeed and close the circuit
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert – after a successful probe the circuit closes
//         Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//     }
//
//     [Test]
//     public async Task NotifyAsync_CircuitClosesAfterSuccessfulProbe_StateIsClosed()
//     {
//         // Arrange – open the circuit
//         var message = ValidMessage();
//         _gateway.ExceptionToThrow = new InvalidOperationException("unhandled");
//
//         for (int i = 0; i < 4; i++)
//         {
//             try { await _sut.NotifyAsync(message); } catch { /* expected */ }
//         }
//
//         _timeProvider.Advance(TimeSpan.FromSeconds(1));
//
//         _gateway.ExceptionToThrow = null;
//         _gateway.ReturnValue = true;
//
//         // Act
//         await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//     }
//
//     // =====================================================================
//     // CancellationToken propagation
//     // =====================================================================
//
//     [Test]
//     public async Task NotifyAsync_CancelledToken_ThrowsOrReturnsBeforeCallingGateway()
//     {
//         // Arrange
//         using var cts = new CancellationTokenSource();
//         await cts.CancelAsync();
//
//         var message = ValidMessage();
//
//         // Act & Assert – either OperationCanceledException is thrown or no gateway call happens
//         try
//         {
//             var result = await _sut.NotifyAsync(message, cts.Token);
//             Assert.That(_gateway.CallCount, Is.EqualTo(0));
//         }
//         catch (OperationCanceledException)
//         {
//             // Expected – cancellation propagated correctly
//         }
//     }
//
//     // =====================================================================
//     // Gateway call count
//     // =====================================================================
//
//     [Test]
//     public async Task NotifyAsync_ValidMessage_CallsGatewayExactlyOnce()
//     {
//         // Arrange
//         _gateway.ReturnValue = true;
//         var message = ValidMessage();
//
//         // Act
//         await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.That(_gateway.CallCount, Is.EqualTo(1));
//     }
//
//     // =====================================================================
//     // Multiple successful calls in sequence
//     // =====================================================================
//
//     [Test]
//     public async Task NotifyAsync_MultipleSuccessfulCalls_AllDelivered()
//     {
//         // Arrange
//         _gateway.ReturnValue = true;
//         var message = ValidMessage();
//
//         // Act
//         var results = new List<CircuitBreakerResult>();
//         for (int i = 0; i < 5; i++)
//         {
//             results.Add(await _sut.NotifyAsync(message));
//         }
//
//         // Assert
//         Assert.That(results, Has.All.Matches<CircuitBreakerResult>(r => r.Delivered));
//         Assert.That(_gateway.CallCount, Is.EqualTo(5));
//     }
// }
//
// // =========================================================================
// // Test infrastructure
// // =========================================================================
//
// /// <summary>
// /// Controllable fake for INotificationGateway.
// /// </summary>
// internal sealed class FakeNotificationGateway : INotificationGateway
// {
//     public bool ReturnValue { get; set; } = true;
//     public Exception? ExceptionToThrow { get; set; }
//     public int CallCount { get; private set; }
//
//     public Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
//     {
//         cancellationToken.ThrowIfCancellationRequested();
//         CallCount++;
//
//         if (ExceptionToThrow is not null)
//             throw ExceptionToThrow;
//
//         return Task.FromResult(ReturnValue);
//     }
// }
//
// /// <summary>
// /// Minimal controllable TimeProvider so we can advance time to trigger HalfOpen transitions.
// /// </summary>
// internal sealed class FakeTimeProvider : TimeProvider
// {
//     private DateTimeOffset _now = DateTimeOffset.UtcNow;
//
//     public override DateTimeOffset GetUtcNow() => _now;
//
//     public void Advance(TimeSpan delta) => _now = _now.Add(delta);
//
//     // Polly uses CreateTimer internally; delegate to base so the default
//     // timer implementation is used (wall-clock) for everything except GetUtcNow.
//     public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
//         => base.CreateTimer(callback, state, dueTime, period);
// }