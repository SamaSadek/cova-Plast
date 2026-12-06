using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Localization;
using Store.Web.Features.Cart;
using Store.Web.Features.Checkout;

namespace Store.Web.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CheckoutModel(CartService carts, CheckoutService checkout) : PageModel
{
    [BindProperty] public CheckoutInput Input { get; set; } = new();
    [BindProperty] public string? Confirmation { get; set; }
    public Quote? Quote { get; private set; }
    public bool Enabled => checkout.Enabled;
    public bool ReviewAgain { get; private set; }

    public async Task<IActionResult> OnPostAsync(string? language, CancellationToken ct)
    {
        if (language is "en-EG" or "ar-EG")
        {
            LanguageModel.Remember(Response, language);
            HttpContext.Features.Set<IRequestCultureFeature>(new RequestCultureFeature(new RequestCulture(language), null));
            ModelState.Clear();
            if (Enabled && Confirmation is not null && carts.Owner(HttpContext) is { } cart)
            {
                Quote = await checkout.QuoteAsync(cart, Input, ct);
                ReviewAgain = Quote is not null;
            }
            return Page();
        }
        if (!Enabled || !ModelState.IsValid || carts.Owner(HttpContext) is not { } owner)
            return Page();

        if (!string.IsNullOrEmpty(Confirmation))
        {
            var result = await checkout.PlaceAsync(owner, Input, Confirmation, ct);
            if (result.Order is { } order)
            {
                if (result.AccessToken is { } token)
                    Response.Cookies.Append(OrderModel.CookieName(order.Number), token, new CookieOptions
                    {
                        HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, Path = "/Order", MaxAge = TimeSpan.FromDays(90)
                    });
                return RedirectToPage("/Order", new { number = order.Number });
            }
            Quote = result.UpdatedQuote;
            ReviewAgain = true;
        }
        else
        {
            Quote = await checkout.QuoteAsync(owner, Input, ct);
        }

        ModelState.Remove(nameof(Confirmation));
        Confirmation = Quote is null ? null : checkout.Confirm(owner, Input, Quote);
        if (Quote is null)
            ModelState.AddModelError("", System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar"
                ? "راجع محتويات السلة وعنوان التوصيل، وجرّب تاني." : "Check your cart and delivery address, then try again.");
        return Page();
    }

}
