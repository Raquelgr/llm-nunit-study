namespace LlmNUnitStudy.Api.Gateways.Orders;

public interface IOrderGateway
{
    Task<Order> GetOrderAsync(string orderId, CancellationToken cancellationToken = default);
}
