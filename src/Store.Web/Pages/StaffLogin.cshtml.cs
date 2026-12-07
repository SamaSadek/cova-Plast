using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Store.Web.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StaffLoginModel(SignInManager<IdentityUser> signIn) : PageModel
{
    [BindProperty, Required, StringLength(256)] public string Username { get; set; } = "";
    [BindProperty, Required, StringLength(256)] public string Password { get; set; } = "";

    public async Task<IActionResult> OnPostAsync()
    {
        if (ModelState.IsValid && (await signIn.PasswordSignInAsync(Username.Trim(), Password, false, true)).Succeeded)
            return RedirectToPage("/Index", new { area = "Admin" });

        ModelState.AddModelError("", "Sign-in failed.");
        ModelState.Remove(nameof(Password));
        Password = "";
        return Page();
    }
}
