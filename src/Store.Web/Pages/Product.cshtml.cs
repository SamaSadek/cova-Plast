using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Store.Web.Features.Catalog;

namespace Store.Web.Pages;

public sealed class ProductModel(CatalogService catalog) : PageModel
{
    public Product Product { get; private set; } = null!;
    public ProductVariant? Selected { get; private set; }

    public async Task<IActionResult> OnGetAsync(string slug, string? sku, CancellationToken ct)
    {
        if (slug.Length > 64)
            return NotFound();
        var product = await catalog.FindAsync(slug, ct);
        if (product is null)
        {
            var legacySku = slug switch
            {
                "lyne-chair-teal" => "PREVIEW-LYNE-TEAL",
                "lyne-chair-red" => "PREVIEW-LYNE-RED",
                _ => null
            };
            var destination = LyneCollection.FindBySku(legacySku ?? sku)?.Slug ?? (slug switch
            {
                "lyne-chair" => "lyne-chair-light-base",
                "lyne-set" => "lyne-set-light-base",
                _ => null
            });
            return destination is null || slug is not ("lyne-chair" or "lyne-set" or "lyne-chair-teal" or "lyne-chair-red")
                ? NotFound()
                : RedirectToPagePermanent("/Product", new { slug = destination, sku = legacySku ?? sku, lang = Request.Query["lang"].ToString() });
        }
        Product = product;
        var order = LyneCollection.Products.FirstOrDefault(entry => entry.Slug == slug)?.Choices
            .Select(choice => choice.Sku).ToArray() ?? [];
        var variants = product.Variants.OrderBy(v =>
        {
            var position = Array.IndexOf(order, v.Sku);
            return position < 0 ? int.MaxValue : position;
        }).ThenBy(v => v.Id).ToList();
        Product.Variants = variants;
        Selected = variants.FirstOrDefault(v => v.Sku == sku) ?? variants.FirstOrDefault();
        return Page();
    }
}
