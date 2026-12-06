using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Store.Web.Features.Cart;

namespace Store.Web.Pages;

public sealed class CartModel(CartService carts) : PageModel
{
    public GuestCart? Cart { get; private set; }
    [TempData] public bool Unavailable { get; set; }
    public async Task OnGetAsync(CancellationToken ct)
    {
        RememberLinkedLanguage();
        if (carts.Owner(HttpContext) is { } id)
            Cart = await carts.ReadAsync(id, ct);
    }

    public async Task<IActionResult> OnPostUpdateAsync(int variantId, int quantity, CancellationToken ct)
    {
        Unavailable = !ModelState.IsValid || !await carts.UpdateAsync(HttpContext, variantId, quantity, ct);
        return RedirectToPage();
    }

    public Task<IActionResult> OnPostRemoveAsync(int variantId, CancellationToken ct) =>
        OnPostUpdateAsync(variantId, 0, ct);

    public async Task<IActionResult> OnPostAddAsync(int variantId, CancellationToken ct, int quantity = 1)
    {
        RememberLinkedLanguage();
        Unavailable = !ModelState.IsValid || quantity <= 0 || !await carts.UpdateAsync(HttpContext, variantId, quantity, ct, add: true);
        return RedirectToPage();
    }

    private void RememberLinkedLanguage()
    {
        if (Request.Query["lang"].ToString() is ("ar-EG" or "en-EG") and var language)
            LanguageModel.Remember(Response, language);
    }
}
