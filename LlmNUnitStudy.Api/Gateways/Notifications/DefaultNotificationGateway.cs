using LlmNUnitStudy.Api.Exceptions;

namespace LlmNUnitStudy.Api.Gateways.Notifications;

//Isso não vai no prompt, bem como o Programa.cs
public class DefaultNotificationGateway : INotificationGateway
{
    public Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        throw new TransientException($"default notification gateway is not backed by a real provider (recipient={message.Recipient})");
    }
}
