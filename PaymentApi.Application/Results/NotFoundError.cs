namespace PaymentApi.Application.Results;

public sealed record NotFoundError(string Resource, string Identifier);