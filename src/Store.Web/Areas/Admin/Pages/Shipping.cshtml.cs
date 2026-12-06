using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Store.Web.Features.Shipping;

namespace Store.Web.Areas.Admin.Pages;

[Authorize(Policy = "Owner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ShippingModel(StaffShipping shipping) : PageModel
{
    [BindProperty, Range(0, 1000000000)] public long Fee { get; set; }
    [TempData] public bool Saved { get; set; }

    public async Task OnGetAsync(CancellationToken ct) => Fee = await shipping.ReadAsync(ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return Page();
        await shipping.SaveAsync(Fee, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
        Saved = true;
        return RedirectToPage();
    }
}
