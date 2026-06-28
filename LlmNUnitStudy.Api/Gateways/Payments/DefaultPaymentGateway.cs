namespace LlmNUnitStudy.Api.Gateways.Payments;

// Excluded from the LLM prompt; exists only for manual testing via the API/controller (same as Program.cs)
public class DefaultPaymentGateway : IPaymentGateway
{
    public async Task<PaymentReceipt> ProcessPaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
        return new PaymentReceipt(TransactionId: $"tx-{Guid.NewGuid():N}", Approved: true);
    }
}
