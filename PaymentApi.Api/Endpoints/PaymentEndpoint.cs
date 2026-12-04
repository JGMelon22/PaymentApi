using PaymentApi.Application.Dtos;
using PaymentApi.Application.Results;
using PaymentApi.Application.Services;

namespace PaymentApi.Api.Endpoints;

internal static class PaymentEndpoint
{
    internal static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/payments").WithTags("Payments");

        group.MapPost("/", CreatePaymentAsync)
            .WithName("CreatePayment")
            .Produces<CreatePaymentResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status502BadGateway);

        group.MapGet("/{id:guid}", GetPaymentAsync)
            .WithName("GetPayment")
            .Produces<PaymentResponse>()
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    internal static async Task<IResult> CreatePaymentAsync(
        CreatePaymentRequest request,
        IPaymentService service,
        CancellationToken ct)
    {
        var result = await service.CreateAsync(request, ct);

        return result switch
        {
            CreatePaymentResponse created => Results.Created($"/payments/{created.Id}", created),
            ValidationError e => Results.BadRequest(new { e.Field, e.Message }),
            GatewayError e => Results.Json(new { e.Code, e.Message }, statusCode: StatusCodes.Status502BadGateway),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    internal static async Task<IResult> GetPaymentAsync(
        Guid id,
        IPaymentService service,
        CancellationToken ct)
    {
        var result = await service.GetByIdAsync(id, ct);

        return result switch
        {
            PaymentResponse payment => Results.Ok(payment),
            NotFoundError => Results.NotFound(),
            _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}