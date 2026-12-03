using PaymentApi.Application.Dtos;
using PaymentApi.Application.Results;

namespace PaymentApi.Application.Contracts;

public interface IPaymentGateway
{
    Task<GatewayResult> CreatePixPaymentAsync(
        CreatePaymentRequest request,
        string outTradeNo,
        CancellationToken ct);
}