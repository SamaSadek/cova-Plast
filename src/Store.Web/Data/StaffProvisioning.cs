using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Store.Web.Data;

public static class StaffProvisioning
{
    public static async Task RunAsync(IServiceProvider services, IConfiguration configuration, bool firstProductionOwner = false)
    {
        var name = configuration["Staff:Username"];
        var password = configuration["Staff:Password"];
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Staff:Username and Staff:Password are required.");

        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var environment = services.GetRequiredService<IWebHostEnvironment>();
        if (firstProductionOwner && (!environment.IsProduction() || password.Length < 14))
            throw new InvalidOperationException("First owner provisioning requires Production and a password of at least 14 characters.");
        var provisionOwner = configuration.GetValue<bool>("Staff:ProvisionDevelopmentOwner");
        if (provisionOwner && !environment.IsDevelopment())
            throw new InvalidOperationException("Local owner provisioning is available only in Development.");
        var role = provisionOwner || firstProductionOwner ? "Owner" : "Staff";
        var db = services.GetRequiredService<StoreDb>();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(17031742)");
        if (!await roles.RoleExistsAsync(role))
            Require(await roles.CreateAsync(new IdentityRole(role)));
        if (role == "Owner" && (await users.GetUsersInRoleAsync(role)).Count > 0)
        {
            if (firstProductionOwner)
                throw new InvalidOperationException("An owner already exists. First owner provisioning cannot change an existing account.");
            return;
        }

        var user = new IdentityUser { UserName = name, Email = name.Contains('@') ? name : null };
        Require(await users.CreateAsync(user, password));
        Require(await users.AddToRoleAsync(user, role));
        await tx.CommitAsync();
    }

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(e => e.Code)));
    }
}
