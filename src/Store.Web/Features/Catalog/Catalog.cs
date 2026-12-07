using Microsoft.EntityFrameworkCore;
using Store.Web.Data;

namespace Store.Web.Features.Catalog;

public sealed class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Product
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
    public string ArabicName { get; set; } = "";
    public string Description { get; set; } = "";
    public string ArabicDescription { get; set; } = "";
    public bool Published { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public List<ProductVariant> Variants { get; set; } = [];
    public List<ProductImage> Images { get; set; } = [];
}

public sealed class ProductVariant
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public string Sku { get; set; } = "";
    public string? OptionName { get; set; }
    public string? ArabicOptionName { get; set; }
    public long Price { get; set; }
    public int OnHand { get; set; }
    public int Reserved { get; set; }
    public bool Active { get; set; }
}

public sealed class ProductImage
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string Path { get; set; } = "";
    public string Alt { get; set; } = "";
    public int SortOrder { get; set; }
}

public sealed class CatalogService(StoreDb db)
{
    public const int PageSize = 12;

    public Task<Product?> FindAsync(string slug, CancellationToken ct) =>
        db.Products.AsNoTracking().Include(p => p.Images).Include(p => p.Variants.Where(v => v.Active))
            .AsSplitQuery().SingleOrDefaultAsync(p => p.Published && p.Slug == slug, ct);

    public Task<List<Product>> BrowseAsync(string? search, int page, CancellationToken ct)
    {
        var query = db.Products.AsNoTracking().Where(p => p.Published);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            var matchingSkus = LyneCollection.Products.SelectMany(item => item.Choices)
                .Where(choice => choice.Name.Contains(term, StringComparison.OrdinalIgnoreCase) || choice.ArabicName.Contains(term))
                .Select(choice => choice.Sku).ToArray();
            query = query.Where(p => p.Name.ToLower().Contains(term) || p.ArabicName.Contains(term)
                || p.Variants.Any(v => v.Active && (matchingSkus.Contains(v.Sku)
                    || (v.OptionName != null && v.OptionName.ToLower().Contains(term))
                    || (v.ArabicOptionName != null && v.ArabicOptionName.ToLower().Contains(term)))));
        }
        return query.OrderBy(p => p.Id).Skip((Math.Clamp(page, 1, 10000) - 1) * PageSize)
            .Take(PageSize + 1).Include(p => p.Images)
            .Include(p => p.Variants.Where(v => v.Active)).AsSplitQuery().ToListAsync(ct);
    }
}
