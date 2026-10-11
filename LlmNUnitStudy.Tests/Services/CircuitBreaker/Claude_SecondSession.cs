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
// public class Claude_SecondSession
// {
//     private FakeNotificationGateway _gateway = null!;
//     private CircuitBreakerStateHolder _stateHolder = null!;
//     private FakeTimeProvider _timeProvider = null!;
//
//     private const string Recipient = "user@example.com";
//     private const string Subject = "Test Subject";
//     private const string Body = "Test Body";
//
//     private static readonly NotificationMessage ValidMessage = new(Recipient, Subject, Body);
//
//     // Circuit breaker config mirrors ResiliencePipelineRegistration:
//     // FailureRatio = 0.5, MinimumThroughput = 4, SamplingDuration = 10s, BreakDuration = 500ms
//     private const int MinimumThroughput = 4;
//
//     private CircuitBreakerService BuildService(Action<CircuitBreakerStrategyOptions>? configure = null)
//     {
//         var services = new ServiceCollection();
//         services.AddSingleton<TimeProvider>(_timeProvider);
//         services.AddSingleton<ICircuitBreakerStateHolder>(_stateHolder);
//
//         services.AddResiliencePipeline(CircuitBreakerService.PipelineKey, (builder, context) =>
//         {
//             builder.TimeProvider = context.ServiceProvider.GetRequiredService<TimeProvider>();
//             var holder = context.ServiceProvider.GetRequiredService<ICircuitBreakerStateHolder>();
//
//             var options = new CircuitBreakerStrategyOptions
//             {
//                 FailureRatio = 0.5,
//                 MinimumThroughput = MinimumThroughput,
//                 SamplingDuration = TimeSpan.FromSeconds(10),
//                 BreakDuration = TimeSpan.FromMilliseconds(500),
//                 OnOpened = _ => { holder.SetState(CircuitBreakerState.Open); return ValueTask.CompletedTask; },
//                 OnClosed = _ => { holder.SetState(CircuitBreakerState.Closed); return ValueTask.CompletedTask; },
//                 OnHalfOpened = _ => { holder.SetState(CircuitBreakerState.HalfOpen); return ValueTask.CompletedTask; }
//             };
//
//             configure?.Invoke(options);
//             builder.AddCircuitBreaker(options);
//         });
//
//         var sp = services.BuildServiceProvider();
//         var pipelineProvider = sp.GetRequiredService<ResiliencePipelineProvider<string>>();
//
//         return new CircuitBreakerService(_gateway, _stateHolder, pipelineProvider);
//     }
//
//     [SetUp]
//     public void SetUp()
//     {
//         _gateway = new FakeNotificationGateway();
//         _stateHolder = new CircuitBreakerStateHolder();
//         _timeProvider = new FakeTimeProvider(DateTimeOffset.UtcNow);
//     }
//
//     // ── Validation ──────────────────────────────────────────────────────────────
//
//     [Test]
//     public async Task NotifyAsync_NullMessage_ReturnsNotDeliveredNoBrokenCircuit()
//     {
//         // Arrange
//         var sut = BuildService();
//
//         // Act
//         var result = await sut.NotifyAsync(null!);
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
//     [TestCase("", Subject, Body)]
//     [TestCase("   ", Subject, Body)]
//     [TestCase(Recipient, "", Body)]
//     [TestCase(Recipient, "   ", Body)]
//     [TestCase(Recipient, Subject, "")]
//     [TestCase(Recipient, Subject, "   ")]
//     public async Task NotifyAsync_InvalidMessageFields_ReturnsNotDeliveredNoBrokenCircuit(
//         string recipient, string subject, string body)
//     {
//         // Arrange
//         var sut = BuildService();
//         var message = new NotificationMessage(recipient, subject, body);
//
//         // Act
//         var result = await sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//         });
//     }
//
//     // ── Happy path ───────────────────────────────────────────────────────────────
//
//     [Test]
//     public async Task NotifyAsync_GatewayReturnsTrue_ReturnsDelivered()
//     {
//         // Arrange
//         _gateway.ReturnValue = true;
//         var sut = BuildService();
//
//         // Act
//         var result = await sut.NotifyAsync(ValidMessage);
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
//     public async Task NotifyAsync_GatewayReturnsFalse_ReturnsNotDeliveredCircuitIntact()
//     {
//         // Arrange
//         _gateway.ReturnValue = false;
//         var sut = BuildService();
//
//         // Act
//         var result = await sut.NotifyAsync(ValidMessage);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//         });
//     }
//
//     // ── TransientException ───────────────────────────────────────────────────────
//
//     [Test]
//     public async Task NotifyAsync_GatewayThrowsTransientException_ReturnsNotDeliveredCircuitIntact()
//     {
//         // Arrange
//         _gateway.ThrowException = new TransientException("transient error");
//         var sut = BuildService();
//
//         // Act
//         var result = await sut.NotifyAsync(ValidMessage);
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
//     // ── Circuit breaker opens ────────────────────────────────────────────────────
//
//     [Test]
//     public async Task NotifyAsync_EnoughFailuresCauseCircuitToOpen_BrokeCircuitIsTrue()
//     {
//         // Arrange — configure the circuit breaker with a low threshold so we can open it quickly.
//         // MinimumThroughput = 4, FailureRatio = 0.5  → need ≥ 3 failures out of 4 calls.
//         // We use an exception that Polly treats as a failure (not TransientException which is caught before Polly sees it).
//         _gateway.ThrowException = new InvalidOperationException("gateway down");
//         var sut = BuildService();
//
//         // Open the circuit by sending enough failing requests
//         CircuitBreakerResult? lastResult = null;
//         for (var i = 0; i < MinimumThroughput; i++)
//         {
//             lastResult = await sut.NotifyAsync(ValidMessage);
//         }
//
//         // Act — next call on an open circuit
//         var result = await sut.NotifyAsync(ValidMessage);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.BrokeCircuit, Is.True);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_CircuitOpen_DoesNotCallGateway()
//     {
//         // Arrange
//         _gateway.ThrowException = new InvalidOperationException("gateway down");
//         var sut = BuildService();
//
//         for (var i = 0; i < MinimumThroughput; i++)
//             await sut.NotifyAsync(ValidMessage);
//
//         var callCountBeforeOpenCircuitCall = _gateway.CallCount;
//         _gateway.ThrowException = null;
//         _gateway.ReturnValue = true;
//
//         // Act — circuit is open, gateway should not be called
//         var result = await sut.NotifyAsync(ValidMessage);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.BrokeCircuit, Is.True);
//             Assert.That(_gateway.CallCount, Is.EqualTo(callCountBeforeOpenCircuitCall));
//         });
//     }
//
//     // ── Circuit breaker state tracking ───────────────────────────────────────────
//
//     [Test]
//     public void CurrentState_InitialState_IsClosed()
//     {
//         // Arrange
//         var sut = BuildService();
//
//         // Act & Assert
//         Assert.That(sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//     }
//
//     [Test]
//     public async Task CurrentState_AfterCircuitOpens_IsOpen()
//     {
//         // Arrange
//         _gateway.ThrowException = new InvalidOperationException("down");
//         var sut = BuildService();
//
//         for (var i = 0; i < MinimumThroughput; i++)
//             await sut.NotifyAsync(ValidMessage);
//
//         // trigger BrokenCircuitException
//         await sut.NotifyAsync(ValidMessage);
//
//         // Assert
//         Assert.That(sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//     }
//
//     [Test]
//     public async Task CurrentState_AfterBreakDurationElapses_TransitionsToHalfOpen()
//     {
//         // Arrange
//         _gateway.ThrowException = new InvalidOperationException("down");
//         var sut = BuildService();
//
//         for (var i = 0; i < MinimumThroughput; i++)
//             await sut.NotifyAsync(ValidMessage);
//
//         // Open the circuit
//         await sut.NotifyAsync(ValidMessage);
//         Assert.That(sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//
//         // Advance time past the break duration (500ms)
//         _timeProvider.Advance(TimeSpan.FromMilliseconds(600));
//
//         // Reset gateway so the probe succeeds
//         _gateway.ThrowException = null;
//         _gateway.ReturnValue = true;
//
//         // Act — probe call should transition to HalfOpen then Closed
//         await sut.NotifyAsync(ValidMessage);
//
//         // Assert — may be HalfOpen or back to Closed after successful probe
//         Assert.That(sut.CurrentState, Is.AnyOf(CircuitBreakerState.HalfOpen, CircuitBreakerState.Closed));
//     }
//
//     // ── Cancellation ─────────────────────────────────────────────────────────────
//
//     [Test]
//     public void NotifyAsync_CancelledToken_ThrowsOperationCanceledException()
//     {
//         // Arrange
//         _gateway.Delay = TimeSpan.FromSeconds(5);
//         var sut = BuildService();
//         using var cts = new CancellationTokenSource();
//         cts.Cancel();
//
//         // Act & Assert
//         Assert.ThrowsAsync<OperationCanceledException>(
//             async () => await sut.NotifyAsync(ValidMessage, cts.Token));
//     }
//
//     // ── Helpers ──────────────────────────────────────────────────────────────────
//
//     private sealed class FakeNotificationGateway : INotificationGateway
//     {
//         public bool ReturnValue { get; set; } = true;
//         public Exception? ThrowException { get; set; }
//         public TimeSpan Delay { get; set; } = TimeSpan.Zero;
//         public int CallCount { get; private set; }
//
//         public async Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
//         {
//             CallCount++;
//
//             if (Delay > TimeSpan.Zero)
//                 await Task.Delay(Delay, cancellationToken);
//
//             if (ThrowException is not null)
//                 throw ThrowException;
//
//             return ReturnValue;
//         }
//     }
//
//     // Minimal TimeProvider subclass that supports manual advancement (used by Polly).
//     private sealed class FakeTimeProvider : TimeProvider
//     {
//         private DateTimeOffset _now;
//         private readonly List<(DateTimeOffset At, Action Callback)> _callbacks = [];
//
//         public FakeTimeProvider(DateTimeOffset startTime) => _now = startTime;
//
//         public override DateTimeOffset GetUtcNow() => _now;
//
//         public void Advance(TimeSpan duration)
//         {
//             _now = _now.Add(duration);
//             var due = _callbacks.Where(c => c.At <= _now).ToList();
//             foreach (var c in due)
//             {
//                 _callbacks.Remove(c);
//                 c.Callback();
//             }
//         }
//
//         public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
//         {
//             if (dueTime != Timeout.InfiniteTimeSpan)
//                 _callbacks.Add((_now.Add(dueTime), () => callback(state)));
//
//             return new FakeTimer();
//         }
//
//         private sealed class FakeTimer : ITimer
//         {
//             public bool Change(TimeSpan dueTime, TimeSpan period) => true;
//             public void Dispose() { }
//             public ValueTask DisposeAsync() => ValueTask.CompletedTask;
//         }
//     }
// }