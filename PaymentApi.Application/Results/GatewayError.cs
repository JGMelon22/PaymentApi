namespace PaymentApi.Application.Results;

public sealed record GatewayError(int StatusCode, string Code, string Message);