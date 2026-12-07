using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;
using Store.Web.Features.Catalog;

namespace Store.Web.Features.Cart;

public sealed class GuestCart
{
    public Guid Id { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public List<CartItem> Items { get; set; } = [];
}

public sealed class CartItem
{
    public Guid CartId { get; set; }
    public int VariantId { get; set; }
    public ProductVariant Variant { get; set; } = null!;
    public int Quantity { get; set; }
    public long Total => Variant.Price * Quantity;
}

public sealed record PreviewOrders(bool AllowUnpriced);

public sealed class CartService(StoreDb db, IDataProtectionProvider protection, PreviewOrders? preview = null)
{
    public bool AllowUnpriced => preview?.AllowUnpriced == true;
    public const int MaxQuantity = 99;
    private const string Cookie = "__Host-cova-cart";
    private readonly IDataProtector protector = protection.CreateProtector("guest-cart.v1");

    public Guid? Owner(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(Cookie, out var value))
            return null;
        try
        {
            return Guid.TryParse(protector.Unprotect(value), out var id) ? id : null;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    public Task<GuestCart?> ReadAsync(Guid id, CancellationToken ct) =>
        db.Carts.AsNoTracking().Include(c => c.Items.Where(i => i.Variant.Product.DeletedAt == null).OrderBy(i => i.VariantId))
            .ThenInclude(i => i.Variant).ThenInclude(v => v.Product).ThenInclude(p => p.Images)
            .SingleOrDefaultAsync(c => c.Id == id && c.ExpiresAt > DateTimeOffset.UtcNow, ct);

    public async Task<long?> CountAsync(Guid id, CancellationToken ct)
    {
        try
        {
            return await db.Carts.Where(c => c.Id == id && c.ExpiresAt > DateTimeOffset.UtcNow)
                .SelectMany(c => c.Items).Where(i => i.Variant.Product.DeletedAt == null)
                .SumAsync(i => (long)i.Quantity, ct);
        }
        catch (Exception error) when (error is Npgsql.NpgsqlException or TimeoutException)
        {
            return null;
        }
    }

    public async Task<bool> UpdateAsync(HttpContext context, int variantId, int quantity, CancellationToken ct, bool add = false)
    {
        if (quantity is < 0 or > MaxQuantity)
            return false;

        var id = Owner(context) ?? Guid.NewGuid();
        var expiry = DateTimeOffset.UtcNow.AddDays(14);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Carts" ("Id", "ExpiresAt") VALUES ({id}, {expiry})
            ON CONFLICT ("Id") DO UPDATE SET "ExpiresAt" = EXCLUDED."ExpiresAt"
            WHERE "Carts"."ExpiresAt" > CURRENT_TIMESTAMP
            """, ct);
        if (!await db.Carts.AnyAsync(c => c.Id == id && c.ExpiresAt > DateTimeOffset.UtcNow, ct))
        {
            id = Guid.NewGuid();
            db.Carts.Add(new GuestCart { Id = id, ExpiresAt = expiry });
            await db.SaveChangesAsync(ct);
        }

        if (add)
            quantity += await db.CartItems.Where(i => i.CartId == id && i.VariantId == variantId)
                .Select(i => i.Quantity).SingleOrDefaultAsync(ct);

        if (quantity > MaxQuantity)
            return false;
        if (quantity == 0)
        {
            await db.CartItems.Where(i => i.CartId == id && i.VariantId == variantId).ExecuteDeleteAsync(ct);
        }
        else
        {
            var allowUnpriced = AllowUnpriced;
            if (!await db.Variants.AnyAsync(v => v.Id == variantId && v.Active && v.Product.Published && (allowUnpriced || v.Price > 0)
                && v.OnHand - v.Reserved >= quantity, ct))
                return false;

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "CartItems" ("CartId", "VariantId", "Quantity")
                VALUES ({id}, {variantId}, {quantity})
                ON CONFLICT ("CartId", "VariantId") DO UPDATE SET "Quantity" = EXCLUDED."Quantity"
                """, ct);
        }

        await transaction.CommitAsync(ct);
        context.Response.Cookies.Append(Cookie, protector.Protect(id.ToString()), new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, Path = "/", Expires = expiry
        });
        return true;
    }
}
