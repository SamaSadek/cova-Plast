using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Store.Web.Features.Catalog;

namespace Store.Web.Pages;

public sealed class LanguageModel : PageModel
{
    public IActionResult OnPost(string language, string? returnUrl)
    {
        if (language is not ("en-EG" or "ar-EG"))
            return BadRequest();
        Remember(Response, language);
        var destination = Url.IsLocalUrl(returnUrl) ? returnUrl! : "/";
        var parts = destination.Split('?', 2);
        if (StoreSearch.IsPublic(parts[0]))
        {
            var query = parts.Length == 2 ? QueryHelpers.ParseQuery(parts[1]) : [];
            query["lang"] = language;
            destination = QueryHelpers.AddQueryString(parts[0], query);
        }
        return LocalRedirect(destination);
    }

    internal static void Remember(HttpResponse response, string language) =>
        response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(language)),
            new CookieOptions { Secure = true, HttpOnly = true, SameSite = SameSiteMode.Lax, MaxAge = TimeSpan.FromDays(365) });
}
