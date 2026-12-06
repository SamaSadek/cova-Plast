using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Store.Web.Areas.Admin.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileModel(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn) : PageModel
{
    public string Account { get; private set; } = "";
    [BindProperty, Required, StringLength(128)] public string CurrentPassword { get; set; } = "";
    [BindProperty, Required, StringLength(128, MinimumLength = 8)] public string NewPassword { get; set; } = "";
    [BindProperty, Required, Compare(nameof(NewPassword))] public string ConfirmPassword { get; set; } = "";
    [TempData] public bool Saved { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        Account = user.UserName ?? "";
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        Account = user.UserName ?? "";
        if (ModelState.IsValid)
        {
            var result = await users.ChangePasswordAsync(user, CurrentPassword, NewPassword);
            if (result.Succeeded)
            {
                await signIn.RefreshSignInAsync(user);
                Saved = true;
                return RedirectToPage();
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
        }
        return Page();
    }
}
