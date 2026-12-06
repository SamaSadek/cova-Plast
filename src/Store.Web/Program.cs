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
builder.Services.AddSingleton<ProductPhotos>();
builder.Services.AddSingleton<StoreSearch>();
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
var firstProductionOwner = args.Contains("--provision-first-owner");
if (firstProductionOwner || args.Contains("--migrate") || args.Contains("--provision-staff") || args.Contains("--seed-preview") || args.Contains("--seed-catalog"))
{
    await using var scope = app.Services.CreateAsyncScope();
    if (args.Contains("--migrate"))
        await scope.ServiceProvider.GetRequiredService<StoreDb>().Database.MigrateAsync();
    else if (args.Contains("--seed-preview") || args.Contains("--seed-catalog"))
    {
        var preview = args.Contains("--seed-preview");
        if (preview && !app.Environment.IsDevelopment())
            throw new InvalidOperationException("Preview seeding requires Development.");
        await LyneCatalogSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<StoreDb>(), preview);
    }
    else
        await StaffProvisioning.RunAsync(scope.ServiceProvider, app.Configuration, firstProductionOwner);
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
    RequestCultureProviders = [new QueryStringRequestCultureProvider { QueryStringKey = "lang", UIQueryStringKey = "lang" },
        new CookieRequestCultureProvider()]
});
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    if (path.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/cart", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/checkout", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/order", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/stafflogin", StringComparison.OrdinalIgnoreCase))
        context.Response.Headers["X-Robots-Tag"] = "noindex";
    await next(context);
});
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapGet("/robots.txt", (StoreSearch search) => Results.Text(
    $"User-agent: *\nDisallow:\nSitemap: {search.Absolute("/sitemap.xml")}\n", "text/plain"));
app.MapGet("/sitemap.xml", async (StoreSearch search, StoreDb db, CancellationToken ct) =>
    Results.Text(await search.SitemapAsync(db, ct), "application/xml"));
app.MapGet("/product-photos/{id:guid}.webp", async (Guid id, ProductPhotos photos, StoreDb db,
    HttpContext context, CancellationToken ct) =>
{
    var path = photos.FilePath(id);
    if (!File.Exists(path))
        return Results.NotFound();
    var url = $"{ProductPhotos.UrlPrefix}{id:N}.webp";
    var published = await db.Set<ProductImage>().Where(image => image.Path == url)
        .Join(db.Products, image => image.ProductId, product => product.Id, (_, product) => (bool?)product.Published)
        .FirstOrDefaultAsync(ct);
    var staff = context.User.IsInRole("Staff") || context.User.IsInRole("Owner");
    if (published is null || (!published.Value && !staff))
        return Results.NotFound();
    context.Response.Headers.CacheControl = published.Value ? "public, max-age=86400" : "private, no-store";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    return Results.File(path, "image/webp");
});
app.MapRazorPages();
app.Run();
