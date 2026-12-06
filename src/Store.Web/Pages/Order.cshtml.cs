using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;
using Store.Web.Features.Checkout;
using Store.Web.Features.Orders;

namespace Store.Web.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrderModel(StoreDb db) : PageModel
{
    public Order Order { get; private set; } = null!;
    public static string CookieName(string number) => "cova-order-" + number;

    public async Task<IActionResult> OnGetAsync(string number, CancellationToken ct)
    {
        if (number.Length != 23 || !number.StartsWith("CP-", StringComparison.Ordinal) ||
            !Request.Cookies.TryGetValue(CookieName(number), out var token) || token.Length != 64)
            return NotFound();

        var hash = CheckoutService.Hash(token);
        var order = await db.Orders.AsNoTracking().Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.Number == number && o.AccessHash == hash, ct);
        if (order is null)
            return NotFound();
        Order = order;
        return Page();
    }
}
