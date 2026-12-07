using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Store.Web.Features.Catalog;

namespace Store.Web.Areas.Admin.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(12_000_000)]
public sealed class CatalogModel(StaffCatalog catalog, ProductPhotos photos) : PageModel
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
        var photoPath = await SavePhotoAsync(input.Photo, ct);
        if (ModelState.IsValid)
        {
            await catalog.CreateAsync(Input, photoPath, Actor, ct);
            Notice = "Product created.";
            return RedirectToPage();
        }
        photos.Discard(photoPath);
        await OnGetAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostUpdateAsync(int id, string? price, int stockDelta, bool published,
        string name, string arabicName, string description, string arabicDescription,
        [StringLength(120)] string? optionName, [StringLength(120)] string? arabicOptionName, IFormFile? photo, CancellationToken ct)
    {
        var validPrice = EgpAmount.TryParse(price, out var minorUnits);
        if (!validPrice)
            ModelState.AddModelError("", EgpAmount.ValidationMessage);
        var photoPath = await SavePhotoAsync(photo, ct);
        if (ModelState.IsValid && validPrice
            && await catalog.UpdateAsync(id, minorUnits, stockDelta, published, name, arabicName, description, arabicDescription,
                optionName, arabicOptionName, photoPath, Actor, ct))
        {
            Notice = "Product updated.";
            return RedirectToPage();
        }
        EditingId = id;
        photos.Discard(photoPath);
        if (ModelState.IsValid)
            ModelState.AddModelError("", "Check the product details and stock adjustment.");
        await OnGetAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int productId, CancellationToken ct)
    {
        Notice = await catalog.DeleteAsync(productId, Actor, ct)
            ? "Product deleted. Existing orders were kept."
            : "This product is no longer in the catalog.";
        return RedirectToPage();
    }

    private async Task<string?> SavePhotoAsync(IFormFile? photo, CancellationToken ct)
    {
        if (photo is null || !ModelState.IsValid)
            return null;
        var path = await photos.SaveAsync(photo, ct);
        if (path is null)
            ModelState.AddModelError("", ProductPhotos.UploadError);
        return path;
    }
}
