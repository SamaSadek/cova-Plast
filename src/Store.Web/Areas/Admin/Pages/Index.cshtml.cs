using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;
using Store.Web.Features.Orders;

namespace Store.Web.Areas.Admin.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IndexModel(StoreDb db) : PageModel
{
    public int Pending { get; private set; }
    public int Delivered { get; private set; }
    public int Cancelled { get; private set; }
    public int Unpriced { get; private set; }
    public long CashDue { get; private set; }
    public long CashCollected { get; private set; }
    public int TotalOrders => Pending + Delivered + Cancelled;

    public async Task OnGetAsync(CancellationToken ct)
    {
        var totals = await db.Orders.AsNoTracking().GroupBy(o => new { o.Status, o.Payment })
            .Select(g => new { g.Key, Count = g.Count(), Total = g.Sum(o => o.Total), Collected = g.Sum(o => o.CashCollectedAmount ?? o.Total) })
            .ToListAsync(ct);
        foreach (var row in totals)
        {
            switch (row.Key.Status)
            {
                case OrderStatus.Delivered: Delivered += row.Count; break;
                case OrderStatus.Cancelled: Cancelled += row.Count; break;
                default: Pending += row.Count; break;
            }

            if (row.Key.Payment == PaymentStatus.DueOnDelivery) CashDue += row.Total;
            if (row.Key.Payment == PaymentStatus.Collected) CashCollected += row.Collected;
        }
        Unpriced = await db.Variants.CountAsync(v => v.Price == 0 && v.Active && v.Product.Published, ct);
    }
}
