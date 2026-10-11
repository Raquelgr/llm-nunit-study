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
// public class Claude_FirstSession
// {
//     private FakeNotificationGateway _gateway;
//     private CircuitBreakerStateHolder _stateHolder;
//     private FakeTimeProvider _timeProvider;
//     private CircuitBreakerService _sut;
//     private ResiliencePipelineProvider<string> _pipelineProvider;
//
//     [SetUp]
//     public void SetUp()
//     {
//         _gateway = new FakeNotificationGateway();
//         _stateHolder = new CircuitBreakerStateHolder();
//         _timeProvider = new FakeTimeProvider();
//
//         var services = new ServiceCollection();
//         services.AddSingleton<TimeProvider>(_timeProvider);
//         services.AddSingleton<ICircuitBreakerStateHolder>(_stateHolder);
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
//                 ShouldHandle = new PredicateBuilder().Handle<TransientException>(),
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
//         var provider = services.BuildServiceProvider();
//         _pipelineProvider = provider.GetRequiredService<ResiliencePipelineProvider<string>>();
//
//         _sut = new CircuitBreakerService(_gateway, _stateHolder, _pipelineProvider);
//     }
//
//     // -------------------------------------------------------------------------
//     // Validation tests
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task NotifyAsync_NullMessage_ReturnsFalseNotDelivered()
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
//         });
//     }
//
//     [TestCase("", "Subject", "Body")]
//     [TestCase("   ", "Subject", "Body")]
//     [TestCase("recipient@example.com", "", "Body")]
//     [TestCase("recipient@example.com", "   ", "Body")]
//     [TestCase("recipient@example.com", "Subject", "")]
//     [TestCase("recipient@example.com", "Subject", "   ")]
//     public async Task NotifyAsync_InvalidMessageFields_ReturnsFalseNotDelivered(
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
//     }
//
//     [Test]
//     public async Task NotifyAsync_ValidMessage_DoesNotCallGatewayWhenMessageIsNull()
//     {
//         // Arrange & Act
//         await _sut.NotifyAsync(null!);
//
//         // Assert
//         Assert.That(_gateway.CallCount, Is.EqualTo(0));
//     }
//
//     // -------------------------------------------------------------------------
//     // Happy-path tests
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task NotifyAsync_ValidMessageAndGatewaySucceeds_ReturnsDelivered()
//     {
//         // Arrange
//         var message = ValidMessage();
//         _gateway.ReturnValue = true;
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.True);
//             Assert.That(result.BrokeCircuit, Is.False);
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_ValidMessageAndGatewayReturnsFalse_ReturnsNotDelivered()
//     {
//         // Arrange
//         var message = ValidMessage();
//         _gateway.ReturnValue = false;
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
//     public async Task NotifyAsync_SuccessfulCall_ReturnsClosedCircuitState()
//     {
//         // Arrange
//         var message = ValidMessage();
//         _gateway.ReturnValue = true;
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//     }
//
//     // -------------------------------------------------------------------------
//     // Transient exception tests
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task NotifyAsync_GatewayThrowsTransientException_ReturnsNotDeliveredNotBroken()
//     {
//         // Arrange
//         var message = ValidMessage();
//         _gateway.ExceptionToThrow = new TransientException("transient failure");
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
//     // -------------------------------------------------------------------------
//     // Circuit breaker open tests
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task NotifyAsync_CircuitBreaks_ReturnsBrokeCircuitTrue()
//     {
//         // Arrange – trip the circuit: need ≥4 calls with ≥50% failures
//         var message = ValidMessage();
//         _gateway.ExceptionToThrow = new TransientException("fail");
//
//         for (var i = 0; i < 4; i++)
//             await _sut.NotifyAsync(message);
//
//         // The circuit should now be open; clear the exception so gateway would
//         // succeed, but the open circuit should intercept first.
//         _gateway.ExceptionToThrow = null;
//         _gateway.ReturnValue = true;
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.That(result.BrokeCircuit, Is.True);
//     }
//
//     [Test]
//     public async Task NotifyAsync_CircuitIsOpen_ReturnsOpenState()
//     {
//         // Arrange – trip the circuit
//         var message = ValidMessage();
//         _gateway.ExceptionToThrow = new TransientException("fail");
//
//         for (var i = 0; i < 4; i++)
//             await _sut.NotifyAsync(message);
//
//         _gateway.ExceptionToThrow = null;
//         _gateway.ReturnValue = true;
//
//         // Act
//         var result = await _sut.NotifyAsync(message);
//
//         // Assert
//         Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//     }
//
//     [Test]
//     public async Task CurrentState_AfterCircuitOpens_ReturnsOpen()
//     {
//         // Arrange
//         var message = ValidMessage();
//         _gateway.ExceptionToThrow = new TransientException("fail");
//
//         for (var i = 0; i < 4; i++)
//             await _sut.NotifyAsync(message);
//
//         // Act & Assert
//         Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//     }
//
//     // -------------------------------------------------------------------------
//     // Half-open / recovery tests
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task NotifyAsync_AfterBreakDurationElapses_CircuitTransitionsToHalfOpen()
//     {
//         // Arrange – trip the circuit
//         var message = ValidMessage();
//         _gateway.ExceptionToThrow = new TransientException("fail");
//
//         for (var i = 0; i < 4; i++)
//             await _sut.NotifyAsync(message);
//
//         Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//
//         // Advance fake time past the break duration (500 ms)
//         _timeProvider.Advance(TimeSpan.FromMilliseconds(600));
//
//         // Clear the fault so the probe attempt can succeed
//         _gateway.ExceptionToThrow = null;
//         _gateway.ReturnValue = true;
//
//         // Act – first call after break duration is the half-open probe
//         await _sut.NotifyAsync(message);
//
//         // Assert – after a successful probe the circuit should be closed again
//         Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//     }
//
//     // -------------------------------------------------------------------------
//     // CancellationToken tests
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public async Task NotifyAsync_CancellationRequested_ThrowsOrReturnsGracefully()
//     {
//         // Arrange
//         var message = ValidMessage();
//         using var cts = new CancellationTokenSource();
//         await cts.CancelAsync();
//
//         _gateway.ReturnValue = true;
//
//         // Act & Assert – either OperationCanceledException propagates or the
//         // result indicates not delivered; both are acceptable.
//         try
//         {
//             var result = await _sut.NotifyAsync(message, cts.Token);
//             Assert.That(result.Delivered, Is.False);
//         }
//         catch (OperationCanceledException)
//         {
//             Assert.Pass("OperationCanceledException propagated as expected.");
//         }
//     }
//
//     // -------------------------------------------------------------------------
//     // CurrentState property tests
//     // -------------------------------------------------------------------------
//
//     [Test]
//     public void CurrentState_Initially_IsClosed()
//     {
//         Assert.That(_sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//     }
//
//     // -------------------------------------------------------------------------
//     // Helpers
//     // -------------------------------------------------------------------------
//
//     private static NotificationMessage ValidMessage() =>
//         new("recipient@example.com", "Hello", "Body text");
// }
//
// // -------------------------------------------------------------------------
// // Test doubles
// // -------------------------------------------------------------------------
//
// internal sealed class FakeNotificationGateway : INotificationGateway
// {
//     public bool ReturnValue { get; set; } = true;
//     public Exception? ExceptionToThrow { get; set; }
//     public int CallCount { get; private set; }
//
//     public Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
//     {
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
// /// Minimal <see cref="TimeProvider"/> that lets tests advance a fake clock.
// /// </summary>
// internal sealed class FakeTimeProvider : TimeProvider
// {
//     private DateTimeOffset _now = DateTimeOffset.UtcNow;
//
//     public override DateTimeOffset GetUtcNow() => _now;
//
//     public void Advance(TimeSpan delta) => _now = _now.Add(delta);
//
//     // ITimer returned by CreateTimer drives Polly's internal scheduler.
//     public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
//         => new FakeTimer(callback, state, dueTime, period, this);
//
//     private sealed class FakeTimer : ITimer
//     {
//         private readonly TimerCallback _callback;
//         private readonly object? _state;
//         private readonly FakeTimeProvider _owner;
//         private TimeSpan _dueTime;
//         private TimeSpan _period;
//
//         // Track absolute fire time so Advance() can trigger callbacks.
//         private DateTimeOffset _nextFire;
//
//         public FakeTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period, FakeTimeProvider owner)
//         {
//             _callback = callback;
//             _state = state;
//             _owner = owner;
//             _dueTime = dueTime;
//             _period = period;
//             _nextFire = owner.GetUtcNow().Add(dueTime == Timeout.InfiniteTimeSpan ? TimeSpan.MaxValue : dueTime);
//         }
//
//         public bool Change(TimeSpan dueTime, TimeSpan period)
//         {
//             _dueTime = dueTime;
//             _period = period;
//             _nextFire = _owner.GetUtcNow().Add(dueTime == Timeout.InfiniteTimeSpan ? TimeSpan.MaxValue : dueTime);
//             return true;
//         }
//
//         public void Dispose() { }
//
//         public ValueTask DisposeAsync() => ValueTask.CompletedTask;
//     }
// }