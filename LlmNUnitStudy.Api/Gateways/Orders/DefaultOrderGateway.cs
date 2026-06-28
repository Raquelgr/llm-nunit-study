using LlmNUnitStudy.Api.Exceptions;

namespace LlmNUnitStudy.Api.Gateways.Orders;

// Excluded from the LLM prompt; exists only for manual testing via the API/controller (same as Program.cs)
public class DefaultOrderGateway : IOrderGateway
{
    public Task<Order> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        throw new TransientException($"default gateway is not backed by a real datasource (orderId={orderId})");
    }
}
