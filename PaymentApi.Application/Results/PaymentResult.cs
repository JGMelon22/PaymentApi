using PaymentApi.Application.Dtos;

namespace PaymentApi.Application.Results;

public readonly union PaymentResult(
    CreatePaymentResponse,
    PaymentResponse,
    ValidationError,
    NotFoundError,
    GatewayError
);