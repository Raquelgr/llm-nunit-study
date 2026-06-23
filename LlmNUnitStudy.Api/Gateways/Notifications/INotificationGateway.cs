namespace LlmNUnitStudy.Api.Gateways.Notifications;

public interface INotificationGateway
{
    Task<bool> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}
