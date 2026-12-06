using Microsoft.EntityFrameworkCore;
using Store.Web.Data;

namespace Store.Web.Features.Shipping;

public sealed class StaffShipping(StoreDb db)
{
    public Task<long> ReadAsync(CancellationToken ct) => db.NationwideDelivery.Select(rule => rule.Fee).SingleAsync(ct);

    public async Task SaveAsync(long fee, string actor, CancellationToken ct)
    {
        if (fee is < 0 or > 1000000000)
            throw new ArgumentOutOfRangeException(nameof(fee));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "NationwideDelivery" WHERE "Id" = {NationwideDelivery.SettingsId} FOR UPDATE""", ct);
        var rule = await db.NationwideDelivery.SingleAsync(ct);
        db.AdminAuditLog.Add(new()
        {
            ActorId = actor, Action = $"Delivery fee {rule.Fee} → {fee}", Target = "EG", CreatedAt = DateTimeOffset.UtcNow
        });
        rule.Fee = fee;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
