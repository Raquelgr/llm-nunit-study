using LlmNUnitStudy.Api.Exceptions;

namespace LlmNUnitStudy.Api.Gateways.Notifications;

// Excluded from the LLM prompt; exists only for manual testing via the API/controller (same as Program.cs)
public class DefaultNotificationGateway : INotificationGateway
{
    public Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        throw new TransientException($"default notification gateway is not backed by a real provider (recipient={message.Recipient})");
    }
}
