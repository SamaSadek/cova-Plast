using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Store.Web.Features.Content;

namespace Store.Web.Areas.Admin.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ContentModel(ContentService content) : PageModel
{
    [BindProperty] public StoreContent Input { get; set; } = new();
    [TempData] public string? Outcome { get; set; }

    public async Task OnGetAsync(CancellationToken ct) => Input = await content.ReadAsync(false, ct);

    public async Task<IActionResult> OnPostAsync(string action, CancellationToken ct)
    {
        if (!ModelState.IsValid || action is not ("draft" or "publish"))
            return Page();
        await content.SaveAsync(Input, action == "publish", User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
        Outcome = action == "publish" ? "Pages published." : "Draft saved.";
        return RedirectToPage();
    }
}
