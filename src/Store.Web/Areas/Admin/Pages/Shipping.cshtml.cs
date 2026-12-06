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
    [BindProperty] public string Fee { get; set; } = "";
    [TempData] public bool Saved { get; set; }

    public async Task OnGetAsync(CancellationToken ct) => Fee = EgpAmount.Format(await shipping.ReadAsync(ct));

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!EgpAmount.TryParse(Fee, out var minorUnits))
            ModelState.AddModelError(nameof(Fee), EgpAmount.ValidationMessage);
        if (!ModelState.IsValid)
            return Page();
        await shipping.SaveAsync(minorUnits, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
        Saved = true;
        return RedirectToPage();
    }
}
