namespace LlmNUnitStudy.Api.Gateways.Payments;

public record PaymentRequest(string CustomerId, decimal Amount, string Currency);
