using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;
using Store.Web.Features.Orders;

namespace Store.Web.Areas.Admin.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrdersModel(StoreDb db, StaffOrders orders, SignInManager<IdentityUser> signIn) : PageModel
{
    public List<Order> Orders { get; private set; } = [];
    public int CurrentPage { get; private set; }
    public bool Past { get; private set; }
    public string? Search { get; private set; }

    public async Task OnGetAsync(string? view, string? q, int p = 1, CancellationToken ct = default)
    {
        Past = view == "past";
        Search = q is { Length: <= 40 } ? q.Trim().ToUpperInvariant() : null;
        CurrentPage = Math.Clamp(p, 1, 10000);
        var query = db.Orders.AsNoTracking();
        query = Past
            ? query.Where(o => o.Status == OrderStatus.Delivered || o.Status == OrderStatus.Cancelled)
            : query.Where(o => o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled);
        if (!string.IsNullOrEmpty(Search))
            query = query.Where(o => o.Number.Contains(Search));
        Orders = await query.OrderByDescending(o => o.CreatedAt).ThenBy(o => o.Id)
            .Skip((CurrentPage - 1) * 25).Take(26).Include(o => o.Items).ToListAsync(ct);
    }

    public async Task<IActionResult> OnPostTransitionAsync(Guid id, OrderStatus target, string? view, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await orders.TransitionAsync(id, target, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct))
            return ConflictResult();
        return RedirectToPage(new { view = view == "past" || target == OrderStatus.Delivered || target == OrderStatus.Cancelled ? "past" : null });
    }

    public async Task<IActionResult> OnPostSignOutAsync()
    {
        await signIn.SignOutAsync();
        return RedirectToPage("/Index", new { area = "" });
    }

    public async Task<IActionResult> OnPostCollectAsync(Guid id, string reference, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await orders.CollectCashAsync(id, reference, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct))
            return ConflictResult();
        return RedirectToPage(new { view = "past" });
    }

    public async Task<IActionResult> OnPostRevokeAsync(Guid id, string? view, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest();
        await orders.RevokeAccessAsync(id, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
        return RedirectToPage(new { view = view == "past" ? "past" : null });
    }

    private static IActionResult ConflictResult() => new StatusCodeResult(StatusCodes.Status409Conflict);
}
