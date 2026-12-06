using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;
using Store.Web.Features.Cart;
using Store.Web.Features.Catalog;
using Store.Web.Features.Content;
using Store.Web.Features.Checkout;
using Store.Web.Features.Orders;
using Store.Web.Features.Notifications;
using Store.Web.Features.Shipping;
using Store.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Store");
builder.Services.AddDbContext<StoreDb>(options => options.UseNpgsql(connection));
builder.Services.AddIdentity<IdentityUser, IdentityRole>()
    .AddEntityFrameworkStores<StoreDb>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/StaffLogin";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Staff", policy => policy.RequireRole("Staff", "Owner"))
    .AddPolicy("Owner", policy => policy.RequireRole("Owner"));
builder.Services.AddRazorPages(options => options.Conventions.AuthorizeAreaFolder("Admin", "/", "Staff"));
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<ContentService>();
builder.Services.AddScoped<StaffCatalog>();
builder.Services.AddScoped<CartService>();
builder.Services.AddSingleton(new PreviewOrders(builder.Environment.IsDevelopment()
    && builder.Configuration.GetValue<bool>("Store:AllowUnpricedPreviewOrders")));
builder.Services.AddScoped<CheckoutService>();
builder.Services.AddScoped<StaffOrders>();
builder.Services.AddScoped<StaffShipping>();
if (builder.Configuration["Notifications:SmtpHost"] is { Length: > 0 })
{
    if (string.IsNullOrWhiteSpace(builder.Configuration["Notifications:From"]))
        throw new InvalidOperationException("Notifications:From is required when SMTP is configured.");
    builder.Services.AddScoped<IOrderEmail, SmtpOrderEmail>();
    builder.Services.AddHostedService<OutboxWorker>();
}
var keys = builder.Services.AddDataProtection().SetApplicationName("CovaPlast");
if (builder.Configuration["DataProtection:KeyPath"] is { Length: > 0 } path)
    keys.PersistKeysToFileSystem(new DirectoryInfo(path));
if (builder.Configuration.GetValue<bool>("Store:CashOnDelivery"))
{
    var key = builder.Configuration["Store:OrderTokenKey"];
    var buffer = new byte[32];
    if (key is null || !Convert.TryFromBase64String(key, buffer, out var length) || length != buffer.Length)
        throw new InvalidOperationException("Store:OrderTokenKey must contain exactly 32 base64-encoded random bytes.");
}

var app = builder.Build();
if (args.Contains("--migrate") || args.Contains("--provision-staff") || args.Contains("--seed-preview"))
{
    await using var scope = app.Services.CreateAsyncScope();
    if (args.Contains("--migrate"))
        await scope.ServiceProvider.GetRequiredService<StoreDb>().Database.MigrateAsync();
    else if (args.Contains("--seed-preview"))
    {
        if (!app.Environment.IsDevelopment())
            throw new InvalidOperationException("Preview seeding requires Development.");
        await PreviewCatalog.SeedAsync(scope.ServiceProvider.GetRequiredService<StoreDb>());
    }
    else
        await StaffProvisioning.RunAsync(scope.ServiceProvider, app.Configuration);
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

var languages = new[] { new CultureInfo("en-EG"), new CultureInfo("ar-EG") };
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(languages[0]),
    SupportedCultures = languages,
    SupportedUICultures = languages,
    RequestCultureProviders = [new CookieRequestCultureProvider()]
});
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapRazorPages();
app.Run();
