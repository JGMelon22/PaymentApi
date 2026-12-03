using PaymentApi.Domain.Entities;

namespace PaymentApi.Application.Contracts;

public interface IPaymentRepository
{
    Task AddAsync(Payment payment, CancellationToken ct);
    Task<Payment?> GetByOutTradeNoAsync(string outTradeNo, CancellationToken ct);
    Task<Payment?> GetByIdAsync(Guid id, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}