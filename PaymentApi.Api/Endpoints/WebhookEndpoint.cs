using PaymentApi.Application.Dtos;
using PaymentApi.Application.Results;
using PaymentApi.Application.Services;

namespace PaymentApi.Api.Endpoints;

internal static class WebhookEndpoint
{
    internal static IEndpointRouteBuilder MapWebhookEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/webhooks/stripe", HandleStripeWebhookAsync)
            .WithTags("Webhooks")
            .AllowAnonymous()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    internal static async Task<IResult> HandleStripeWebhookAsync(
        HttpRequest request,
            IPaymentService service,
        CancellationToken ct)
    {
        using var reader = new StreamReader(request.Body);
        var rawBody = await reader.ReadToEndAsync(ct);
        var signature = request.Headers["Stripe-Signature"].ToString();

        var result = await service.HandleWebhookAsync(rawBody, signature, ct);

        return result switch
        {
            StripeWebhookPayload => Results.Ok(),
            ValidationError => Results.BadRequest(),
            NotFoundError => Results.NotFound(),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}