
namespace PaymentApi.Application.Dtos;

public sealed class StripePaymentIntentObject
{
    public string Id { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public Dictionary<string, string> Metadata { get; init; } = new();
}