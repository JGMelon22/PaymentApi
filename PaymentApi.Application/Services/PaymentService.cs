using PaymentApi.Application.Contracts;
using PaymentApi.Application.Dtos;
using PaymentApi.Application.Results;
using PaymentApi.Domain.Entities;
using PaymentApi.Domain.Enums;

namespace PaymentApi.Application.Services;

public sealed class PaymentService(
    IStripeGateway gateway,
    IPaymentRepository repository) : IPaymentService
{
    public async Task<PaymentResult> CreateAsync(CreatePaymentRequest request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OutTradeNo = $"PAY-{Guid.NewGuid():N}",
            Amount = request.Amount,
            Status = PaymentStatus.Pending,
            Method = PaymentMethod.Pix,
            CreatedAt = now,
            UpdatedAt = now
        };

        var gatewayResult = await gateway.CreatePixPaymentAsync(request, payment.OutTradeNo, ct);

        PaymentResult result;

        switch (gatewayResult)
        {
            case GatewayPayment success:
                payment.GatewayTransactionId = success.TransactionId;
                payment.QrCode = success.QrCode;
                payment.QrCodeImageUrl = success.QrCodeImageUrl;
                payment.ExpiresAt = success.ExpiresAt;
                payment.UpdatedAt = DateTime.UtcNow;

                result = new PaymentResult(new CreatePaymentResponse(
                    payment.Id,
                    payment.OutTradeNo,
                    payment.Status,
                    payment.QrCode,
                    payment.QrCodeImageUrl,
                    payment.ExpiresAt.Value
                ));
                break;

            case GatewayError failure:
                payment.Status = PaymentStatus.Failed;
                payment.UpdatedAt = DateTime.UtcNow;

                result = new PaymentResult(failure);
                break;

            default:
                throw new InvalidOperationException("Unexpected gateway result type.");
        }

        await repository.AddAsync(payment, ct);
        await repository.SaveChangesAsync(ct);

        return result;
    }

    public async Task<PaymentResult> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var payment = await repository.GetByIdAsync(id, ct);

        if (payment is null)
            return new PaymentResult(new NotFoundError("Payment", id.ToString()));

        return new PaymentResult(ToResponse(payment));
    }

    public async Task<PaymentResult> HandleWebhookAsync(string rawBody, string stripeSignature,
        CancellationToken ct)
    {
        var payload = gateway.ValidateAndParseWebhook(rawBody, stripeSignature);

        if (payload is null)
            return new PaymentResult(new ValidationError("Stripe-Signature",
                "Invalid webhook signature or malformed payload."));

        if (!payload.Data.Object.Metadata.TryGetValue("out_trade_no", out var outTradeNo) ||
            string.IsNullOrWhiteSpace(outTradeNo))
            return new PaymentResult(new ValidationError("metadata.out_trade_no",
                "Missing out_trade_no in PaymentIntent metadata."));

        var payment = await repository.GetByOutTradeNoAsync(outTradeNo, ct);

        if (payment is null)
            return new PaymentResult(new NotFoundError("Payment", outTradeNo));

        if (payment.Status is PaymentStatus.Paid or PaymentStatus.Expired or PaymentStatus.Failed)
            return new PaymentResult(ToResponse(payment));

        var newStatus = MapStripeEventType(payload.Type);

        if (newStatus is null)
            return new PaymentResult(new ValidationError("type", $"Unknown event type: {payload.Type}"));

        payment.Status = newStatus.Value;
        payment.UpdatedAt = DateTime.UtcNow;

        await repository.SaveChangesAsync(ct);

        return new PaymentResult(ToResponse(payment));
    }

    private static PaymentResponse ToResponse(Payment p)
    {
        return new PaymentResponse(
            p.Id,
            p.OutTradeNo,
            p.Amount,
            p.Status,
            p.Method,
            p.QrCode,
            p.QrCodeImageUrl,
            p.CreatedAt,
            p.UpdatedAt,
            p.ExpiresAt
        );
    }

    private static PaymentStatus? MapStripeEventType(string eventType)
    {
        return eventType switch
        {
            "payment_intent.succeeded" => PaymentStatus.Paid,
            "payment_intent.payment_failed" => PaymentStatus.Failed,
            "payment_intent.canceled" => PaymentStatus.Expired,
            "payment_intent.processing" => PaymentStatus.Pending,
            _ => null
        };
    }
}