using Microsoft.AspNetCore.Mvc.RazorPages;
using Store.Web.Features.Catalog;

namespace Store.Web.Pages;

public sealed class IndexModel(CatalogService catalog) : PageModel
{
    public List<Product> Products { get; private set; } = [];
    public bool Available { get; private set; } = true;
    public int CurrentPage { get; private set; }
    public string? Search { get; private set; }
    public async Task OnGetAsync(string? q, int p = 1)
    {
        Search = q is { Length: <= 100 } ? q : null;
        CurrentPage = Math.Clamp(p, 1, 10000);
        try
        {
            Products = await catalog.BrowseAsync(Search, CurrentPage, HttpContext.RequestAborted);
        }
        catch (Exception error) when (error is Npgsql.NpgsqlException or TimeoutException)
        {
            Available = false;
        }
    }
}
