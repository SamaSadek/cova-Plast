using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Store.Web.Features.Catalog;

namespace Store.Web.Areas.Admin.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CatalogModel(StaffCatalog catalog) : PageModel
{
    public CatalogInput Input { get; private set; } = new();
    public List<ProductVariant> Variants { get; private set; } = [];
    [TempData] public string? Notice { get; set; }
    public int? EditingId { get; private set; }
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task OnGetAsync(CancellationToken ct) => Variants = await catalog.ReadAsync(ct);

    public async Task<IActionResult> OnPostCreateAsync([Bind(Prefix = "Input")] CatalogInput input, CancellationToken ct)
    {
        Input = input;
        if (ModelState.IsValid && await catalog.CreateAsync(Input, Actor, ct))
        {
            Notice = "Product created.";
            return RedirectToPage();
        }
        ModelState.AddModelError("", "Check the SKU, slug, and photo filename.");
        await OnGetAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostUpdateAsync(int id, long price, int stockDelta, bool published,
        string name, string arabicName, string description, string arabicDescription, CancellationToken ct)
    {
        if (ModelState.IsValid
            && await catalog.UpdateAsync(id, price, stockDelta, published, name, arabicName, description, arabicDescription, Actor, ct))
        {
            Notice = "Product updated.";
            return RedirectToPage();
        }
        EditingId = id;
        ModelState.Clear();
        ModelState.AddModelError("", "Check the product details, price, and stock adjustment.");
        await OnGetAsync(ct);
        return Page();
    }
}
