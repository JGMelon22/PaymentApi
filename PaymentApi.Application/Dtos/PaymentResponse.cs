using PaymentApi.Domain.Enums;

namespace PaymentApi.Application.Dtos;

public sealed record PaymentResponse(
    Guid Id,
    string OutTradeNo,
    decimal Amount,
    PaymentStatus Status,
    PaymentMethod Method,
    string? QrCode,
    string? QrCodeImageUrl,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ExpiresAt
);