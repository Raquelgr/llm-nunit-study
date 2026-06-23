namespace LlmNUnitStudy.Api.Gateways.Payments;

//Isso não vai no prompt, bem como o Programa.cs
public class DefaultPaymentGateway : IPaymentGateway
{
    public async Task<PaymentReceipt> ProcessPaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
        return new PaymentReceipt(TransactionId: $"tx-{Guid.NewGuid():N}", Approved: true);
    }
}
