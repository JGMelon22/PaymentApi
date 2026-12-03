namespace PaymentApi.Application.Dtos;

public sealed class StripeWebhookPayload
{
    public string Id { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public StripeEventData Data { get; init; } = new();
}