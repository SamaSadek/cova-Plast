using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Store.Web.Data;
using Store.Web.Features.Orders;

namespace Store.Web.Features.Catalog;

public sealed class CatalogInput
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Required, StringLength(120)] public string ArabicName { get; set; } = "";
    [StringLength(120)] public string? OptionName { get; set; }
    [StringLength(120)] public string? ArabicOptionName { get; set; }
    [Required, StringLength(1000)] public string Description { get; set; } = "";
    [Required, StringLength(1000)] public string ArabicDescription { get; set; } = "";
    public IFormFile? Photo { get; set; }
    [Range(0, int.MaxValue)] public int OpeningStock { get; set; }
    public bool Published { get; set; }
}

public sealed class StaffCatalog(StoreDb db)
{
    public Task<List<ProductVariant>> ReadAsync(CancellationToken ct) =>
        db.Variants.AsNoTracking().Where(v => v.Product.DeletedAt == null && (v.Active ||
                (v.Sku != LyneCollection.RetiredNavyChair && v.Sku != LyneCollection.RetiredCharcoalChair)))
            .Include(v => v.Product).ThenInclude(p => p.Images)
            .OrderBy(v => v.Sku).Take(100).ToListAsync(ct);

    public async Task CreateAsync(CatalogInput input, string? photoPath, string actor, CancellationToken ct)
    {
        var code = Guid.NewGuid().ToString("N");
        var sku = $"CP-{code.ToUpperInvariant()}";
        var slug = Regex.Replace(input.Name.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", "-").Trim('-');
        slug = slug.Length > 50 ? slug[..50].TrimEnd('-') : slug;
        if (slug.Length == 0)
            slug = "product";

        var product = new Product
        {
            Category = new Category { Name = "Lyne" }, Name = input.Name.Trim(), ArabicName = input.ArabicName.Trim(),
            Description = input.Description.Trim(), ArabicDescription = input.ArabicDescription.Trim(), Slug = slug, Published = input.Published,
            Variants = [new() { Sku = sku, Price = 0, OnHand = input.OpeningStock, Active = true,
                OptionName = OptionalLabel(input.OptionName), ArabicOptionName = OptionalLabel(input.ArabicOptionName) }]
        };
        if (photoPath is not null)
            product.Images.Add(new() { Path = photoPath, Alt = product.Name });
        db.Products.Add(product);
        Audit(actor, sku, $"Create product · placeholder price · opening stock {input.OpeningStock}");
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Products_Slug" })
        {
            product.Slug = $"{slug}-{code[..12]}";
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<bool> UpdateAsync(int id, long price, int stockDelta, bool published, string name,
        string arabicName, string description, string arabicDescription, string? optionName, string? arabicOptionName,
        string? photoPath, string actor, CancellationToken ct)
    {
        if (price is < 0 or > 1000000000 || string.IsNullOrWhiteSpace(name) || name.Length > 120
            || string.IsNullOrWhiteSpace(arabicName) || arabicName.Length > 120
            || string.IsNullOrWhiteSpace(description) || description.Length > 1000
            || string.IsNullOrWhiteSpace(arabicDescription) || arabicDescription.Length > 1000
            || optionName is { Length: > 120 } || arabicOptionName is { Length: > 120 })
            return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var variant = await db.Variants.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id, ct);
        if (variant is null)
            return false;
        var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "ProductVariants"
            SET "Price" = {price}, "OnHand" = ("OnHand"::bigint + {stockDelta})::integer,
                "OptionName" = {OptionalLabel(optionName)}, "ArabicOptionName" = {OptionalLabel(arabicOptionName)}
            WHERE "Id" = {id} AND "OnHand"::bigint + {stockDelta} BETWEEN "Reserved" AND {int.MaxValue}
            """, ct);
        if (updated != 1)
            return false;
        var productUpdated = await db.Products.Where(p => p.Id == variant.ProductId && p.DeletedAt == null).ExecuteUpdateAsync(p => p
            .SetProperty(x => x.Published, published)
            .SetProperty(x => x.Name, name.Trim())
            .SetProperty(x => x.ArabicName, arabicName.Trim())
            .SetProperty(x => x.Description, description.Trim())
            .SetProperty(x => x.ArabicDescription, arabicDescription.Trim()), ct);
        if (productUpdated != 1)
            return false;
        if (photoPath is not null)
        {
            await db.Set<ProductImage>().Where(image => image.ProductId == variant.ProductId
                && image.Path.StartsWith(ProductPhotos.UrlPrefix)).ExecuteDeleteAsync(ct);
            db.Set<ProductImage>().Add(new() { ProductId = variant.ProductId, Path = photoPath, Alt = name.Trim() });
        }
        Audit(actor, variant.Sku, $"Set price {price} · stock adjustment {stockDelta} · published {published}");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var product = db.Products.Where(p => p.Id == id && p.DeletedAt == null);
        var slug = await product.Select(p => p.Slug).SingleOrDefaultAsync(ct);
        if (slug is null)
            return false;

        // Keep variants available for inventory operations on existing orders.
        var deleted = await product.ExecuteUpdateAsync(p => p
            .SetProperty(x => x.Published, false)
            .SetProperty(x => x.DeletedAt, DateTimeOffset.UtcNow), ct);
        if (deleted != 1)
            return false;

        Audit(actor, slug, "Delete product");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private static string? OptionalLabel(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void Audit(string actor, string target, string action) =>
        db.AdminAuditLog.Add(new AdminAuditLog { ActorId = actor, Target = target, Action = action, CreatedAt = DateTimeOffset.UtcNow });
}
