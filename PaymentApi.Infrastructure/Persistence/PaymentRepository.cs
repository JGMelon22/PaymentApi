using Microsoft.EntityFrameworkCore;
using PaymentApi.Application.Contracts;
using PaymentApi.Domain.Entities;

namespace PaymentApi.Infrastructure.Persistence;

public sealed class PaymentRepository(AppDbContext context) : IPaymentRepository
{
    public async Task AddAsync(Payment payment, CancellationToken ct)
    {
        await context.Payments.AddAsync(payment, ct);
    }

    public async Task<Payment?> GetByOutTradeNoAsync(string outTradeNo, CancellationToken ct)
    {
        return await context.Payments
            .FirstOrDefaultAsync(p => p.OutTradeNo == outTradeNo, ct);
    }

    public async Task<Payment?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        return await context.Payments
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        await context.SaveChangesAsync(ct);
    }
}