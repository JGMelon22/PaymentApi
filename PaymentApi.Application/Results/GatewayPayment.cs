namespace PaymentApi.Application.Results;

public sealed record GatewayPayment(
    string TransactionId,
    string QrCode,
    string QrCodeImageUrl,
    DateTime ExpiresAt
);