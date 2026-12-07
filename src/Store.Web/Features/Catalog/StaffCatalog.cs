using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;
using Store.Web.Features.Orders;

namespace Store.Web.Features.Catalog;

public sealed class CatalogInput
{
    [Required, StringLength(64), RegularExpression("[a-z0-9]+(?:-[a-z0-9]+)*")] public string Slug { get; set; } = "";
    [Required, StringLength(64), RegularExpression("[A-Z0-9-]+")] public string Sku { get; set; } = "";
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Required, StringLength(120)] public string ArabicName { get; set; } = "";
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

    public async Task<bool> CreateAsync(CatalogInput input, string? photoPath, string actor, CancellationToken ct)
    {
        var product = new Product
        {
            Category = new Category { Name = "Lyne" }, Name = input.Name, ArabicName = input.ArabicName,
            Description = input.Description, ArabicDescription = input.ArabicDescription, Slug = input.Slug, Published = input.Published,
            Variants = [new() { Sku = input.Sku, Price = 0, OnHand = input.OpeningStock, Active = true }]
        };
        if (photoPath is not null)
            product.Images.Add(new() { Path = photoPath, Alt = input.Name });
        db.Products.Add(product);
        Audit(actor, input.Sku, $"Create SKU · placeholder price · opening stock {input.OpeningStock}");
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    public async Task<bool> UpdateAsync(int id, long price, int stockDelta, bool published, string name,
        string arabicName, string description, string arabicDescription, string? photoPath, string actor, CancellationToken ct)
    {
        if (price is < 0 or > 1000000000 || string.IsNullOrWhiteSpace(name) || name.Length > 120
            || string.IsNullOrWhiteSpace(arabicName) || arabicName.Length > 120
            || string.IsNullOrWhiteSpace(description) || description.Length > 1000
            || string.IsNullOrWhiteSpace(arabicDescription) || arabicDescription.Length > 1000)
            return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var variant = await db.Variants.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id, ct);
        if (variant is null)
            return false;
        var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "ProductVariants"
            SET "Price" = {price}, "OnHand" = ("OnHand"::bigint + {stockDelta})::integer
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

    private void Audit(string actor, string target, string action) =>
        db.AdminAuditLog.Add(new AdminAuditLog { ActorId = actor, Target = target, Action = action, CreatedAt = DateTimeOffset.UtcNow });
}
