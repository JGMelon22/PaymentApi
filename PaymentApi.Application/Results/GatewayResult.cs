namespace PaymentApi.Application.Results;

public readonly union GatewayResult(
    GatewayPayment,
    GatewayError
);