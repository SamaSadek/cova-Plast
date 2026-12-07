namespace Store.Web.Features.Catalog;

public sealed record LyneChoice(string Sku, string Name, string ArabicName, string Photo, params string[] Angles)
{
    public string Label(bool arabic) => arabic ? ArabicName : Name;
    public IEnumerable<string> Gallery => Angles.Prepend(Photo).Select(image => "/images/lyne-" + image + ".webp");
}

public sealed record LyneProduct(string Slug, string Name, string ArabicName, string Description, string ArabicDescription,
    LyneChoice[] Choices);

public static class LyneCollection
{
    public const string RetiredNavyChair = "LYNE-CHAIR-NAVY-LIGHT";
    public const string RetiredCharcoalChair = "LYNE-CHAIR-CHARCOAL-DARK";

    public static IReadOnlyList<LyneProduct> Products { get; } =
    [
        new("lyne-chair-light-base", "Lyne Chair · Light Base", "كرسي لاين · قاعدة فاتحة",
            "Choose a chair color with a light base.", "اختار لون الكرسي بقاعدة فاتحة.",
            [
                new("PREVIEW-LYNE-TEAL", "Teal · Light base", "فيروزي · قاعدة فاتحة", "teal-three-quarter", "teal-front", "teal-rear"),
                new("LYNE-CHAIR-BLUE-LIGHT", "Blue · Light base", "أزرق · قاعدة فاتحة", "blue-three-quarter", "blue-rear"),
                new("LYNE-CHAIR-GREY-LIGHT", "Grey · Light base", "رمادي · قاعدة فاتحة", "grey-three-quarter", "grey-side"),
                new("LYNE-CHAIR-TAN-LIGHT", "Tan · Light base", "بني فاتح · قاعدة فاتحة", "tan-white-preview"),
                new("LYNE-CHAIR-YELLOW-LIGHT", "Yellow · Light base", "أصفر · قاعدة فاتحة", "yellow-white-three-quarter")
            ]),
        new("lyne-chair-dark-base", "Lyne Chair · Dark Base", "كرسي لاين · قاعدة غامقة",
            "Choose a chair color with a dark base.", "اختار لون الكرسي بقاعدة غامقة.",
            [
                new("PREVIEW-LYNE-RED", "Red · Dark base", "أحمر · قاعدة غامقة", "red-three-quarter", "red-front", "red-side"),
                new("LYNE-CHAIR-YELLOW-DARK", "Yellow · Dark base", "أصفر · قاعدة غامقة", "yellow-charcoal-three-quarter")
            ]),
        new("lyne-table", "Lyne Table", "ترابيزة لاين", "Available in three finishes.", "اختار من تلات ألوان.",
            [
                new("LYNE-TABLE-WHITE", "White", "أبيض", "table-white"),
                new("LYNE-TABLE-GREY", "Grey", "رمادي", "table-grey"),
                new("LYNE-TABLE-CHARCOAL", "Charcoal", "فحمي", "table-charcoal")
            ]),
        new("lyne-set-light-base", "Lyne Set · Light Base", "طقم لاين · قاعدة فاتحة",
            "One table and four light-base chairs.", "ترابيزة وأربع كراسي بقاعدة فاتحة.",
            [
                new("LYNE-SET-TEAL", "Teal chairs · White table", "كراسي فيروزي · ترابيزة بيضا", "set-teal"),
                new("LYNE-SET-GREY", "Grey chairs · Grey table", "كراسي رمادي · ترابيزة رمادي", "set-grey"),
                new("LYNE-SET-BLUE", "Blue chairs · White table", "كراسي زرقا · ترابيزة بيضا", "set-blue")
            ]),
        new("lyne-set-dark-base", "Lyne Set · Dark Base", "طقم لاين · قاعدة غامقة",
            "One table and four dark-base chairs.", "ترابيزة وأربع كراسي بقاعدة غامقة.",
            [
                new("LYNE-SET-RED", "Red chairs · Charcoal table", "كراسي حمرا · ترابيزة فحمي", "set-red")
            ])
    ];

    private static readonly IReadOnlyDictionary<string, LyneChoice> Choices = Products
        .SelectMany(product => product.Choices).ToDictionary(choice => choice.Sku, StringComparer.Ordinal);

    public static LyneChoice? Choice(string sku) => Choices.GetValueOrDefault(sku);

    public static LyneProduct? FindBySku(string? sku) =>
        Products.FirstOrDefault(product => product.Choices.Any(choice => choice.Sku == sku));

    public static string? OptionLabel(ProductVariant variant, bool arabic) =>
        (arabic ? variant.ArabicOptionName ?? variant.OptionName : variant.OptionName ?? variant.ArabicOptionName)
        ?? Choice(variant.Sku)?.Label(arabic);

    public static string? ShortOptionLabel(ProductVariant variant, bool arabic)
    {
        var name = arabic ? variant.Product.ArabicName : variant.Product.Name;
        var option = OptionLabel(variant, arabic);
        var separator = name.LastIndexOf(" · ", StringComparison.Ordinal);
        return option is not null && separator >= 0 && option.EndsWith(name[separator..], StringComparison.OrdinalIgnoreCase)
            ? option[..^(name.Length - separator)] : option;
    }

    public static string ItemName(ProductVariant variant, bool arabic)
    {
        var name = arabic ? variant.Product.ArabicName : variant.Product.Name;
        return OptionLabel(variant, arabic) is { } option ? $"{name} — {option}" : name;
    }
}
