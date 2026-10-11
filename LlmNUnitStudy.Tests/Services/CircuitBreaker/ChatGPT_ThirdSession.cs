// using LlmNUnitStudy.Api.Exceptions;
// using LlmNUnitStudy.Api.Gateways.Notifications;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.CircuitBreaker;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
// using Polly;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: not changed | class: CircuitBreakerServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.CircuitBreaker;
//
// [TestFixture]
// public class ChatGPT_ThirdSession
// {
//     private ServiceProvider serviceProvider = null!;
//     private FakeNotificationGateway gateway = null!;
//     private ICircuitBreakerService sut = null!;
//     private FakeTimeProvider timeProvider = null!;
//
//     [SetUp]
//     public void SetUp()
//     {
//         gateway = new FakeNotificationGateway();
//         timeProvider = new FakeTimeProvider();
//
//         var services = new ServiceCollection();
//
//         services.AddSingleton<TimeProvider>(timeProvider);
//         services.AddSingleton<INotificationGateway>(gateway);
//         services.AddSingleton<ICircuitBreakerStateHolder, CircuitBreakerStateHolder>();
//
//         services.AddResiliencePipelines();
//         services.AddResiliencePipelineRegistry<string>();
//
//         services.AddSingleton<ICircuitBreakerService, CircuitBreakerService>();
//
//         serviceProvider = services.BuildServiceProvider();
//
//         sut = serviceProvider.GetRequiredService<ICircuitBreakerService>();
//     }
//
//     [TearDown]
//     public void TearDown()
//     {
//         serviceProvider.Dispose();
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenMessageIsNull_ReturnsFailureWithoutCallingGateway()
//     {
//         // Arrange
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
//             Assert.That(gateway.CallCount, Is.EqualTo(0));
//         });
//     }
//
//     [TestCase("", "subject", "body")]
//     [TestCase("recipient", "", "body")]
//     [TestCase("recipient", "subject", "")]
//     [TestCase(" ", "subject", "body")]
//     [TestCase("recipient", " ", "body")]
//     [TestCase("recipient", "subject", " ")]
//     public async Task NotifyAsync_WhenMessageIsInvalid_ReturnsFailureWithoutCallingGateway(
//         string recipient,
//         string subject,
//         string body)
//     {
//         // Arrange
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
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(gateway.CallCount, Is.EqualTo(0));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenGatewayReturnsTrue_ReturnsDelivered()
//     {
//         // Arrange
//         gateway.Handler = _ => Task.FromResult(true);
//
//         var message = ValidMessage();
//
//         // Act
//         var result = await sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.True);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(gateway.CallCount, Is.EqualTo(1));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenGatewayReturnsFalse_ReturnsNotDelivered()
//     {
//         // Arrange
//         gateway.Handler = _ => Task.FromResult(false);
//
//         var message = ValidMessage();
//
//         // Act
//         var result = await sut.NotifyAsync(message);
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(gateway.CallCount, Is.EqualTo(1));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenTransientExceptionOccurs_ReturnsFailureWithoutBreakingCircuit()
//     {
//         // Arrange
//         gateway.Handler = _ => throw new TransientException("boom");
//
//         // Act
//         var result = await sut.NotifyAsync(ValidMessage());
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(gateway.CallCount, Is.EqualTo(1));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenFailureThresholdReached_CircuitOpens()
//     {
//         // Arrange
//         gateway.Handler = _ => throw new TransientException();
//
//         for (var i = 0; i < 4; i++)
//         {
//             await sut.NotifyAsync(ValidMessage());
//         }
//
//         // Act
//         var result = await sut.NotifyAsync(ValidMessage());
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.BrokeCircuit, Is.True);
//             Assert.That(result.Delivered, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//             Assert.That(sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//             Assert.That(gateway.CallCount, Is.EqualTo(4));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenCircuitIsOpen_DoesNotCallGateway()
//     {
//         // Arrange
//         gateway.Handler = _ => throw new TransientException();
//
//         for (var i = 0; i < 4; i++)
//         {
//             await sut.NotifyAsync(ValidMessage());
//         }
//
//         var calls = gateway.CallCount;
//
//         // Act
//         var result = await sut.NotifyAsync(ValidMessage());
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.BrokeCircuit, Is.True);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//             Assert.That(gateway.CallCount, Is.EqualTo(calls));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_AfterBreakDuration_TransitionsBackToClosedWhenTrialSucceeds()
//     {
//         // Arrange
//         gateway.Handler = _ => throw new TransientException();
//
//         for (var i = 0; i < 4; i++)
//         {
//             await sut.NotifyAsync(ValidMessage());
//         }
//
//         gateway.Handler = _ => Task.FromResult(true);
//
//         timeProvider.Advance(TimeSpan.FromMilliseconds(600));
//
//         // Act
//         var result = await sut.NotifyAsync(ValidMessage());
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(result.Delivered, Is.True);
//             Assert.That(result.BrokeCircuit, Is.False);
//             Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(gateway.CallCount, Is.EqualTo(5));
//         });
//     }
//
//     private static NotificationMessage ValidMessage() =>
//         new("recipient@test.com", "Subject", "Body");
//
//     private sealed class FakeNotificationGateway : INotificationGateway
//     {
//         public int CallCount { get; private set; }
//
//         public Func<NotificationMessage, Task<bool>> Handler { get; set; } = _ => Task.FromResult(true);
//
//         public Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
//         {
//             CallCount++;
//             return Handler(message);
//         }
//     }
//
//     private sealed class FakeTimeProvider : TimeProvider
//     {
//         private DateTimeOffset utcNow = DateTimeOffset.UtcNow;
//
//         public override DateTimeOffset GetUtcNow() => utcNow;
//
//         public void Advance(TimeSpan time) => utcNow += time;
//     }
// }