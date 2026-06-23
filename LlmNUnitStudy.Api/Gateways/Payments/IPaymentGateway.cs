namespace LlmNUnitStudy.Api.Gateways.Payments;

public interface IPaymentGateway
{
    Task<PaymentReceipt> ProcessPaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default);
}
