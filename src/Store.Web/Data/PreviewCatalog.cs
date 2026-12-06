using Microsoft.EntityFrameworkCore;
using Store.Web.Features.Catalog;

namespace Store.Web.Data;

public static class PreviewCatalog
{
    public static async Task SeedAsync(StoreDb db)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(17031743)");
        var collection = await db.Categories.FirstOrDefaultAsync(c => c.Name == "Lyne") ?? new Category { Name = "Lyne" };
        await AddAsync("teal", "Teal", "فيروزي", "PREVIEW-LYNE-TEAL");
        await AddAsync("red", "Red", "أحمر", "PREVIEW-LYNE-RED");
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        async Task AddAsync(string color, string label, string arabic, string sku)
        {
            var slug = $"lyne-chair-{color}";
            if (await db.Products.AnyAsync(p => p.Slug == slug) || await db.Variants.AnyAsync(v => v.Sku == sku))
                return;
            db.Products.Add(new Product
            {
                Category = collection, Slug = slug, Name = $"Lyne Chair · {label}", ArabicName = $"كرسي لاين · {arabic}",
                Description = "Molded plastic Lyne chair.", ArabicDescription = "كرسي لاين من البلاستيك المُشكّل.",
                Published = true,
                Variants = [new() { Sku = sku, Active = true, Price = 0, OnHand = 25 }],
                Images = [new() { Path = $"/images/lyne-{color}-three-quarter.webp", Alt = $"Lyne chair in {color}" }]
            });
        }
    }
}
