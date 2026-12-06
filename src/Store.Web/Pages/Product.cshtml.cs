using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Store.Web.Features.Catalog;

namespace Store.Web.Pages;

public sealed class ProductModel(CatalogService catalog) : PageModel
{
    public Product Product { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken ct)
    {
        if (slug.Length > 64 || await catalog.FindAsync(slug, ct) is not { } product)
            return NotFound();
        Product = product;
        return Page();
    }
}
