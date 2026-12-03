using System.ComponentModel.DataAnnotations;

namespace PaymentApi.Application.Dtos;

public sealed class CreatePaymentRequest
{
    [Required, Range(1.00, 100000.00)]
    public decimal Amount { get; init; }

    [Required, MaxLength(120)]
    public string CustomerName { get; init; } = string.Empty;

    [Required, EmailAddress]
    public string CustomerEmail { get; init; } = string.Empty;

    [Required, StringLength(14, MinimumLength = 11)]
    public string CustomerDocument { get; init; } = string.Empty;

    [MaxLength(200)]
    public string? Description { get; init; }
}