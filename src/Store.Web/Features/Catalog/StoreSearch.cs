using System.Text.Json;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;

namespace Store.Web.Features.Catalog;

public sealed class StoreSearch(IConfiguration configuration)
{
    private readonly Uri origin = new(configuration["Store:PublicOrigin"] ?? "https://cova-plast.com");
    private static readonly string[] PublicPaths = ["/", "/products", "/about", "/contact", "/terms", "/privacy"];
    public static bool IsPublic(string path) =>
        PublicPaths.Contains(path, StringComparer.OrdinalIgnoreCase)
        || path.StartsWith("/products/", StringComparison.OrdinalIgnoreCase);

    public string Absolute(string path) => new Uri(origin, path).AbsoluteUri;

    public string Page(string path, string language, int page = 1) =>
        Absolute($"{path}?lang={language}" + (page > 1 ? $"&p={page}" : ""));

    public string ProductData(Product product, string path, string language, bool arabic)
    {
        var name = arabic ? product.ArabicName : product.Name;
        var description = arabic ? product.ArabicDescription : product.Description;
        var cover = product.Images.FirstOrDefault(ProductPhotos.IsUpload)
            ?? product.Images.OrderBy(image => image.SortOrder).FirstOrDefault();
        var canonical = Page(path, language);
        var variants = new List<Dictionary<string, object>>();
        foreach (var variant in product.Variants.Where(variant => variant.Active && variant.Price > 0))
        {
            var choice = LyneCollection.Choice(variant.Sku);
            var photo = choice?.Gallery.First() ?? cover?.Path;
            if (photo is null)
                continue;

            var url = product.Variants.Count > 1 ? canonical + "&sku=" + Uri.EscapeDataString(variant.Sku) : canonical;
            var data = new Dictionary<string, object>
            {
                ["@type"] = "Product",
                ["name"] = LyneCollection.ItemName(variant, arabic),
                ["description"] = description,
                ["image"] = Absolute(photo),
                ["sku"] = variant.Sku,
                ["url"] = url,
                ["brand"] = new Dictionary<string, string> { ["@type"] = "Brand", ["name"] = "Cova Plast" },
                ["offers"] = new Dictionary<string, object>
                {
                    ["@type"] = "Offer",
                    ["url"] = url,
                    ["price"] = variant.Price / 100m,
                    ["priceCurrency"] = "EGP",
                    ["availability"] = variant.OnHand > variant.Reserved
                        ? "https://schema.org/InStock" : "https://schema.org/OutOfStock"
                }
            };
            if (choice is not null && product.Variants.Count > 1)
                data["color"] = choice.Label(arabic);
            variants.Add(data);
        }
        if (variants.Count == 0)
            return "";
        var entity = product.Variants.Count == 1 ? variants[0] : new Dictionary<string, object>
        {
            ["@type"] = "ProductGroup",
            ["name"] = name,
            ["description"] = description,
            ["url"] = canonical,
            ["productGroupID"] = product.Slug,
            ["variesBy"] = "https://schema.org/color",
            ["hasVariant"] = variants
        };
        entity["@context"] = "https://schema.org";
        return JsonSerializer.Serialize(entity);
    }

    public async Task<string> SitemapAsync(StoreDb db, CancellationToken ct)
    {
        var slugs = await db.Products.AsNoTracking().Where(product => product.Published)
            .OrderBy(product => product.Slug).Select(product => product.Slug).ToListAsync(ct);
        XNamespace sitemap = "http://www.sitemaps.org/schemas/sitemap/0.9";
        XNamespace links = "http://www.w3.org/1999/xhtml";
        return new XElement(sitemap + "urlset", new XAttribute(XNamespace.Xmlns + "xhtml", links),
            PublicPaths.Concat(slugs.Select(slug => "/products/" + Uri.EscapeDataString(slug)))
                .SelectMany(path => new[] { "en-EG", "ar-EG" }.Select(language => new XElement(sitemap + "url",
                    new XElement(sitemap + "loc", Page(path, language)),
                    Alternate(path, "en-EG", "en-EG"), Alternate(path, "ar-EG", "ar-EG"), Alternate(path, "x-default", "en-EG"))))).ToString();

        XElement Alternate(string path, string language, string target) =>
            new(links + "link", new XAttribute("rel", "alternate"), new XAttribute("hreflang", language),
                new XAttribute("href", Page(path, target)));
    }
}
