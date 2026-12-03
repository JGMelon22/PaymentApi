using PaymentApi.Domain.Enums;

namespace PaymentApi.Domain.Entities;

public class Payment
{
    public Guid Id { get; set; }

    public string OutTradeNo { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    public PaymentMethod Method { get; set; } = PaymentMethod.Pix;

    public string? GatewayTransactionId { get; set; }

    public string? QrCode { get; set; }

    public string? QrCodeImageUrl { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ExpiresAt { get; set; }
}