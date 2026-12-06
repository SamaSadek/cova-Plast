using Microsoft.EntityFrameworkCore;
using Store.Web.Data;
using Store.Web.Features.Notifications;

namespace Store.Web.Features.Orders;

public sealed class StaffOrders(StoreDb db)
{
    public async Task RevokeAccessAsync(Guid id, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var revoked = await db.Orders.Where(o => o.Id == id && o.AccessHash != null)
            .ExecuteUpdateAsync(o => o.SetProperty(x => x.AccessHash, (byte[]?)null), ct);
        if (revoked == 0)
            return;
        db.AdminAuditLog.Add(new() { ActorId = actor, Action = "Revoke guest access", Target = id.ToString(), CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<bool> TransitionAsync(Guid id, OrderStatus target, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "Orders" WHERE "Id" = {id} FOR UPDATE""", ct);
        var order = await db.Orders.Include(o => o.Items).SingleOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
            return false;

        switch (order.Status, target)
        {
            case (OrderStatus.Placed, OrderStatus.Confirmed):
            case (OrderStatus.Confirmed, OrderStatus.Packed):
                break;
            case (OrderStatus.Packed, OrderStatus.Shipped):
                if (order.UsesDispatchAllocation)
                    await MoveAllocationAsync(order, actor, dispatch: true, ct);
                if (order.Email.Length > 0)
                    OrderNotifications.Queue(db, order.Id, "order.shipped");
                break;
            case (OrderStatus.Shipped, OrderStatus.Delivered):
                break;
            case (OrderStatus.Placed or OrderStatus.Confirmed or OrderStatus.Packed, OrderStatus.Cancelled):
                if (order.UsesDispatchAllocation)
                    await MoveAllocationAsync(order, actor, dispatch: false, ct);
                else
                    foreach (var line in order.Items.OrderBy(i => i.VariantId))
                        await db.Variants.Where(v => v.Id == line.VariantId)
                            .ExecuteUpdateAsync(v => v.SetProperty(x => x.OnHand, x => x.OnHand + line.Quantity), ct);
                order.Payment = PaymentStatus.Voided;
                break;
            default:
                return false;
        }

        db.AdminAuditLog.Add(new() { ActorId = actor, Action = $"{order.Status} → {target}", Target = order.Number, CreatedAt = DateTimeOffset.UtcNow });
        order.Status = target;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> CollectCashAsync(Guid id, string reference, string actor, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reference) || reference.Length > 120)
            return false;
        reference = reference.Trim();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "Orders" WHERE "Id" = {id} FOR UPDATE""", ct);
        var order = await db.Orders.FindAsync([id], ct);
        if (order is null || order.Status != OrderStatus.Delivered)
            return false;
        if (order.Payment == PaymentStatus.Collected)
            return order.CashReference == reference;
        if (order.Payment != PaymentStatus.DueOnDelivery)
            return false;

        order.Payment = PaymentStatus.Collected;
        order.CashCollectedAmount = order.Total;
        order.CashCollectorId = actor;
        order.CashCollectedAt = DateTimeOffset.UtcNow;
        order.CashReference = reference;
        db.AdminAuditLog.Add(new() { ActorId = actor, Action = "Cash collected", Target = order.Number, CreatedAt = order.CashCollectedAt.Value });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task MoveAllocationAsync(Order order, string actor, bool dispatch, CancellationToken ct)
    {
        foreach (var line in order.Items.OrderBy(i => i.VariantId))
        {
            var deducted = dispatch ? line.Quantity : 0;
            var changed = await db.Variants.Where(v => v.Id == line.VariantId && v.Reserved >= line.Quantity)
                .ExecuteUpdateAsync(v => v.SetProperty(x => x.Reserved, x => x.Reserved - line.Quantity)
                    .SetProperty(x => x.OnHand, x => x.OnHand - deducted), ct);
            if (changed != 1)
                throw new InvalidOperationException("The order inventory allocation could not be applied.");
            db.AdminAuditLog.Add(new()
            {
                ActorId = actor, Action = $"{(dispatch ? "Dispatch" : "Release")} {line.Quantity} for {order.Number}",
                Target = line.Sku, CreatedAt = DateTimeOffset.UtcNow
            });
        }
    }
}
