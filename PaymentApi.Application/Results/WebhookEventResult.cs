using PaymentApi.Application.Dtos;

namespace PaymentApi.Application.Results;

public union WebhookEventResult(
    StripeWebhookPayload,
    ValidationError,
    NotFoundError
);