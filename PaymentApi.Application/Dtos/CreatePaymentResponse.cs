using PaymentApi.Domain.Enums;

namespace PaymentApi.Application.Dtos;

public sealed record CreatePaymentResponse(
    Guid Id,
    string OutTradeNo,
    PaymentStatus Status,
    string QrCode,
    string QrCodeImageUrl,
    DateTime ExpiresAt
);