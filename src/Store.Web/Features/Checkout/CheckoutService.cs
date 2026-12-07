using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;
using Store.Web.Features.Cart;
using Store.Web.Features.Catalog;
using Store.Web.Features.Orders;
using Store.Web.Features.Notifications;
using Store.Web.Features.Shipping;

namespace Store.Web.Features.Checkout;

public sealed class CheckoutInput
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [EmailAddress, StringLength(254)] public string? Email { get; set; }
    [Required, StringLength(25), RegularExpression(@"\+?(?=(?:[ ()-]*[0-9]){8})[0-9 ()-]+")] public string Phone { get; set; } = "";
    [Required, StringLength(400, MinimumLength = 8)] public string Address { get; set; } = "";
    [Required, StringLength(120)] public string Governorate { get; set; } = "";
    [Required, StringLength(120)] public string City { get; set; } = "";
    [Required, RegularExpression("EG")] public string Country { get; set; } = "EG";
}

public sealed record QuoteLine(int VariantId, string Sku, string Name, string ArabicName, long Price, int Quantity)
{
    public long Total => Price * Quantity;
    [JsonIgnore] public ProductVariant? Variant { get; init; }
}

public sealed record Quote(long ShippingFee, QuoteLine[] Lines)
{
    public long Subtotal => Lines.Sum(line => line.Total);
    public long Total => Subtotal + ShippingFee;
}

public sealed record Placement(Order? Order, string? AccessToken, Quote? UpdatedQuote);

public sealed class CheckoutService(StoreDb db, CartService carts, IDataProtectionProvider protection, IConfiguration configuration)
{
    private readonly IDataProtector quotes = protection.CreateProtector("checkout-quote.v1");
    // Older checkout pages signed the address together with the quote.
    private sealed record Confirmation(Guid Cart, Guid Key, DateTimeOffset Expires, string Fingerprint, bool QuoteOnly = false);

    public bool Enabled => configuration.GetValue<bool>("Store:CashOnDelivery");

    public async Task<Quote?> QuoteAsync(Guid cartId, CancellationToken ct)
    {
        var fee = await db.NationwideDelivery.Select(rule => rule.Fee).SingleAsync(ct);
        var cart = await carts.ReadAsync(cartId, ct);
        if (cart is null || cart.Items.Count == 0 ||
            cart.Items.Any(i => !i.Variant.Active || !i.Variant.Product.Published || (!carts.AllowUnpriced && i.Variant.Price <= 0) ||
                i.Quantity > i.Variant.OnHand - i.Variant.Reserved))
            return null;

        return new Quote(fee, cart.Items.Select(i => new QuoteLine(i.VariantId, i.Variant.Sku,
            LyneCollection.ItemName(i.Variant, false), LyneCollection.ItemName(i.Variant, true),
            i.Variant.Price, i.Quantity) { Variant = i.Variant }).ToArray());
    }

    public string Confirm(Guid cart, Quote quote) =>
        quotes.Protect(JsonSerializer.Serialize(new Confirmation(cart, Guid.NewGuid(),
            DateTimeOffset.UtcNow.AddMinutes(30), Fingerprint(quote), QuoteOnly: true)));

    public async Task<Placement> PlaceAsync(Guid cart, CheckoutInput input, string confirmation, CancellationToken ct)
    {
        if (!Enabled || !Validator.TryValidateObject(input, new ValidationContext(input), null, true))
            return new(null, null, null);

        Confirmation? claim;
        try
        {
            claim = JsonSerializer.Deserialize<Confirmation>(quotes.Unprotect(confirmation));
        }
        catch (Exception error) when (error is CryptographicException or JsonException)
        {
            return new(null, null, null);
        }

        if (claim is null || claim.Cart != cart)
            return new(null, null, null);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "Carts" WHERE "Id" = {cart} FOR UPDATE""", ct);
        var existing = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.RequestKey == claim.Key && o.CartId == cart, ct);
        if (existing is not null)
            return new(existing, existing.AccessHash is null ? null : Token(cart, claim.Key), null);

        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "NationwideDelivery" WHERE "Id" = {NationwideDelivery.SettingsId} FOR SHARE""", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT v."Id" FROM "ProductVariants" v JOIN "CartItems" i ON i."VariantId" = v."Id"
            WHERE i."CartId" = {cart} ORDER BY v."Id" FOR UPDATE OF v
            """, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT p."Id" FROM "Products" p
            WHERE EXISTS (
                SELECT 1 FROM "ProductVariants" v JOIN "CartItems" i ON i."VariantId" = v."Id"
                WHERE v."ProductId" = p."Id" AND i."CartId" = {cart})
            ORDER BY p."Id" FOR SHARE OF p
            """, ct);
        var quote = await QuoteAsync(cart, ct);
        if (quote is null || claim.Expires < DateTimeOffset.UtcNow)
            return new(null, null, quote);
        var fingerprint = claim.QuoteOnly ? Fingerprint(quote) : Fingerprint(new { input, quote });
        if (claim.Fingerprint != fingerprint)
            return new(null, null, quote);

        foreach (var line in quote.Lines)
        {
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "ProductVariants" AS v SET "Reserved" = v."Reserved" + {line.Quantity}
                FROM "Products" AS p
                WHERE v."Id" = {line.VariantId} AND p."Id" = v."ProductId" AND p."Published"
                  AND v."Active" AND v."Price" = {line.Price} AND ({carts.AllowUnpriced} OR v."Price" > 0)
                  AND v."OnHand" - v."Reserved" >= {line.Quantity}
                """, ct);
            if (changed != 1)
            {
                await tx.RollbackAsync(ct);
                return new(null, null, await QuoteAsync(cart, ct));
            }
        }

        var token = Token(cart, claim.Key);
        var order = new Order
        {
            Id = Guid.NewGuid(), CartId = cart, RequestKey = claim.Key,
            Number = "CP-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(10)),
            AccessHash = Hash(token), Name = input.Name.Trim(), Email = input.Email?.Trim() ?? "",
            Phone = input.Phone.Trim(), Address = input.Address.Trim(), Area = input.Governorate.Trim(), City = input.City.Trim(),
            UsesDispatchAllocation = true, Subtotal = quote.Subtotal, Shipping = quote.ShippingFee, Total = quote.Total,
            CreatedAt = DateTimeOffset.UtcNow, Status = OrderStatus.Placed, Payment = PaymentStatus.DueOnDelivery,
            Items = quote.Lines.Select(line => new OrderItem
            {
                VariantId = line.VariantId, Sku = line.Sku, Name = line.Name, ArabicName = line.ArabicName,
                UnitPrice = line.Price, Quantity = line.Quantity, LineTotal = line.Total
            }).ToList()
        };
        db.Orders.Add(order);
        if (order.Email.Length > 0)
            OrderNotifications.Queue(db, order.Id, "order.placed");
        await db.CartItems.Where(i => i.CartId == cart).ExecuteDeleteAsync(ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(order, token, null);
    }

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private string Token(Guid cart, Guid request)
    {
        // Derive a stable, unguessable token from a server-side secret for idempotent retries.
        var key = configuration["Store:OrderTokenKey"];
        if (!string.IsNullOrEmpty(key))
            return Convert.ToHexString(HMACSHA256.HashData(Convert.FromBase64String(key), Encoding.UTF8.GetBytes($"{cart:N}{request:N}")));
        throw new InvalidOperationException("Store:OrderTokenKey is required for checkout.");
    }

    private static string Fingerprint<T>(T value) =>
        Convert.ToHexString(Hash(JsonSerializer.Serialize(value)));
}
