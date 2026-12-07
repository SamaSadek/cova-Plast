using Microsoft.EntityFrameworkCore;
using Store.Web.Features.Catalog;

namespace Store.Web.Data;

public static class LyneCatalogSeeder
{
    public static async Task SeedAsync(StoreDb db, bool preview)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(17031743)");
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Name == "Lyne") ?? new Category { Name = "Lyne" };
        var retired = await db.Variants.Where(v => v.Product.Slug == "lyne-chair" &&
            (v.Sku == LyneCollection.RetiredNavyChair || v.Sku == LyneCollection.RetiredCharcoalChair)).ToListAsync();
        foreach (var variant in retired) variant.Active = false;

        foreach (var entry in LyneCollection.Products)
        {
            var product = await db.Products.SingleOrDefaultAsync(p => p.Slug == entry.Slug);
            if (product?.DeletedAt is not null)
                continue;
            if (product is null)
            {
                product = new Product
                {
                    Category = category, Slug = entry.Slug, Name = entry.Name, ArabicName = entry.ArabicName,
                    Description = entry.Description, ArabicDescription = entry.ArabicDescription, Published = true,
                    Images = [new() { Path = entry.Choices[0].Gallery.First(), Alt = entry.Name }]
                };
                db.Products.Add(product);
            }

            foreach (var choice in entry.Choices)
            {
                var existing = await db.Variants.Include(v => v.Product).SingleOrDefaultAsync(v => v.Sku == choice.Sku);
                if (existing is null)
                {
                    db.Variants.Add(new ProductVariant { Product = product, Sku = choice.Sku, Active = true });
                }
                else if ((entry.Slug.StartsWith("lyne-chair-", StringComparison.Ordinal) && existing.Product.Slug == "lyne-chair")
                    || (entry.Slug.StartsWith("lyne-set-", StringComparison.Ordinal) && existing.Product.Slug == "lyne-set")
                    || (preview && ((choice.Sku == "PREVIEW-LYNE-TEAL" && existing.Product.Slug == "lyne-chair-teal")
                        || (choice.Sku == "PREVIEW-LYNE-RED" && existing.Product.Slug == "lyne-chair-red"))))
                {
                    existing.Product.Published = false;
                    existing.Product = product;
                }
            }
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
