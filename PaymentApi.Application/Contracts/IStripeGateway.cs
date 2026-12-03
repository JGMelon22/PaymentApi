using PaymentApi.Application.Dtos;

namespace PaymentApi.Application.Contracts;

public interface IStripeGateway : IPaymentGateway
{
    StripeWebhookPayload? ValidateAndParseWebhook(string rawBody, string stripeSignature);
}