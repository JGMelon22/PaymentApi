using PaymentApi.Application.Dtos;
using PaymentApi.Application.Results;

namespace PaymentApi.Application.Services;

public interface IPaymentService
{
    Task<PaymentResult> CreateAsync(CreatePaymentRequest request, CancellationToken ct);
    Task<PaymentResult> GetByIdAsync(Guid id, CancellationToken ct);
    Task<WebhookEventResult> HandleWebhookAsync(string rawBody, string stripeSignature, CancellationToken ct);
}