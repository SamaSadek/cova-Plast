using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;

namespace Store.Web.Areas.Admin.Pages;

[Authorize(Policy = "Owner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TeamModel(UserManager<IdentityUser> users, RoleManager<IdentityRole> roles, StoreDb db) : PageModel
{
    [BindProperty, Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [BindProperty, Required, StringLength(128, MinimumLength = 14)] public string Password { get; set; } = "";
    [TempData] public bool Created { get; set; }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var password = Password;
        Password = "";
        ModelState.SetModelValue(nameof(Password), "", "");
        if (!ModelState.IsValid)
            return Page();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(17031742)", ct);
        if (!await roles.RoleExistsAsync("Staff") && !(await roles.CreateAsync(new IdentityRole("Staff"))).Succeeded)
            return StatusCode(StatusCodes.Status503ServiceUnavailable);

        var account = new IdentityUser { UserName = Email.Trim(), Email = Email.Trim() };
        var result = await users.CreateAsync(account, password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            return Page();
        }
        if (!(await users.AddToRoleAsync(account, "Staff")).Succeeded)
            return StatusCode(StatusCodes.Status503ServiceUnavailable);

        db.AdminAuditLog.Add(new()
        {
            ActorId = users.GetUserId(User)!, Target = account.Id, Action = "Create staff account",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        Created = true;
        return RedirectToPage();
    }
}
