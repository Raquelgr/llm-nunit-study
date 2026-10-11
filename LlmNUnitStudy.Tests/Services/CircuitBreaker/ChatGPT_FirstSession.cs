// using LlmNUnitStudy.Api.Exceptions;
// using LlmNUnitStudy.Api.Gateways.Notifications;
// using LlmNUnitStudy.Api.Resilience;
// using LlmNUnitStudy.Api.Services.CircuitBreaker;
// using Microsoft.Extensions.DependencyInjection;
// using NUnit.Framework;
//
// // Evaluator post-processing: namespace + class name adjusted to avoid cross-model/cross-generation collisions
// // (collection artifact, not a model defect). Test logic unchanged.                                                                                                                                 
// // Original -> namespace: not changed | class: CircuitBreakerServiceTests    
//
// namespace LlmNUnitStudy.Tests.Services.CircuitBreaker;
//
// [TestFixture]
// public class ChatGPT_FirstSession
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
//         services.AddResiliencePipelines();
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
//     public async Task NotifyAsync_WhenNotificationSucceeds_ReturnsDelivered()
//     {
//         // Arrange
//         gateway.Handler = (_, _) => Task.FromResult(true);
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
//             Assert.That(sut.CurrentState, Is.EqualTo(CircuitBreakerState.Closed));
//             Assert.That(gateway.CallCount, Is.EqualTo(1));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenGatewayReturnsFalse_ReturnsNotDelivered()
//     {
//         // Arrange
//         gateway.Handler = (_, _) => Task.FromResult(false);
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
//     public async Task NotifyAsync_WhenTransientExceptionOccurs_ReturnsFailureWithoutBreakingCircuit()
//     {
//         // Arrange
//         gateway.Handler = (_, _) => throw new TransientException("boom");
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
//     [TestCase(null, "Subject", "Body")]
//     [TestCase("", "Subject", "Body")]
//     [TestCase(" ", "Subject", "Body")]
//     [TestCase("user@test.com", null, "Body")]
//     [TestCase("user@test.com", "", "Body")]
//     [TestCase("user@test.com", " ", "Body")]
//     [TestCase("user@test.com", "Subject", null)]
//     [TestCase("user@test.com", "Subject", "")]
//     [TestCase("user@test.com", "Subject", " ")]
//     public async Task NotifyAsync_WhenMessageIsInvalid_DoesNotCallGateway(
//         string? recipient,
//         string? subject,
//         string? body)
//     {
//         // Arrange
//         var message = new NotificationMessage(recipient!, subject!, body!);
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
//     public async Task NotifyAsync_WhenMessageIsNull_DoesNotCallGateway()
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
//             Assert.That(gateway.CallCount, Is.EqualTo(0));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_WhenFailureThresholdReached_OpensCircuit_AndSubsequentCallReturnsBrokenCircuit()
//     {
//         // Arrange
//         gateway.Handler = (_, _) => throw new TransientException("transient");
//
//         // Act
//         await sut.NotifyAsync(ValidMessage());
//         await sut.NotifyAsync(ValidMessage());
//         await sut.NotifyAsync(ValidMessage());
//
//         var fourth = await sut.NotifyAsync(ValidMessage());
//         var fifth = await sut.NotifyAsync(ValidMessage());
//
//         // Assert
//         Assert.Multiple(() =>
//         {
//             Assert.That(fourth.BrokeCircuit, Is.False);
//             Assert.That(fourth.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//
//             Assert.That(fifth.BrokeCircuit, Is.True);
//             Assert.That(fifth.Delivered, Is.False);
//             Assert.That(fifth.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//
//             Assert.That(sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//             Assert.That(gateway.CallCount, Is.EqualTo(4));
//         });
//     }
//
//     [Test]
//     public async Task NotifyAsync_AfterBreakDuration_AllowsTrialCall_AndClosesCircuitOnSuccess()
//     {
//         // Arrange
//         gateway.Handler = (_, _) => throw new TransientException();
//
//         for (var i = 0; i < 4; i++)
//         {
//             await sut.NotifyAsync(ValidMessage());
//         }
//
//         Assert.That(sut.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
//
//         gateway.Handler = (_, _) => Task.FromResult(true);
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
//         });
//     }
//
//     private static NotificationMessage ValidMessage() =>
//         new("user@test.com", "Subject", "Body");
//
//     private sealed class FakeNotificationGateway : INotificationGateway
//     {
//         public int CallCount { get; private set; }
//
//         public Func<NotificationMessage, CancellationToken, Task<bool>> Handler { get; set; } =
//             (_, _) => Task.FromResult(true);
//
//         public Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
//         {
//             CallCount++;
//             return Handler(message, cancellationToken);
//         }
//     }
//
//     private sealed class FakeTimeProvider : TimeProvider
//     {
//         private DateTimeOffset utcNow = DateTimeOffset.UtcNow;
//
//         public override DateTimeOffset GetUtcNow() => utcNow;
//
//         public void Advance(TimeSpan duration)
//         {
//             utcNow += duration;
//         }
//     }
// }