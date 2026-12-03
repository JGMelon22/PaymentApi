namespace PaymentApi.Application.Dtos;

public sealed class StripeEventData
{
    public StripePaymentIntentObject Object { get; init; } = new();
}