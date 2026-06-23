using LlmNUnitStudy.Api.Exceptions;

namespace LlmNUnitStudy.Api.Gateways.Orders;

//Isso não vai no prompt, bem como o Programa.cs
public class DefaultOrderGateway : IOrderGateway
{
    public Task<Order> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        throw new TransientException($"default gateway is not backed by a real datasource (orderId={orderId})");
    }
}
