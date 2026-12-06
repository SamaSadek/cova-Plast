using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Store.Web.Data;

namespace Store.Web.Features.Content;

public sealed class StoreContent
{
    public long Id { get; set; }
    public bool Published { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? ActorId { get; set; }
    [Required, StringLength(4000)] public string AboutEnglish { get; set; } = "";
    [Required, StringLength(4000)] public string AboutArabic { get; set; } = "";
    [EmailAddress, StringLength(254)] public string? PublicEmail { get; set; }
    [StringLength(1600)] public string? ContactsEnglish { get; set; }
    [StringLength(1600)] public string? ContactsArabic { get; set; }
    [Required, StringLength(150)] public string EmailPlaceholderEnglish { get; set; } = "";
    [Required, StringLength(150)] public string EmailPlaceholderArabic { get; set; } = "";
    [Required, StringLength(150)] public string ContactsPlaceholderEnglish { get; set; } = "";
    [Required, StringLength(150)] public string ContactsPlaceholderArabic { get; set; } = "";

    public static StoreContent Initial => new()
    {
        Id = -1, Published = true, CreatedAt = DateTimeOffset.UnixEpoch,
        AboutEnglish = "Cova makes molded plastic tables and chairs. Lyne, our first collection, takes its shape from interchanging lines.",
        AboutArabic = "كوفا بتعمل ترابيزات وكراسي من البلاستيك المُشكّل. لاين، أول مجموعة من كوفا، تصميمها مستوحى من الخطوط المتداخلة.",
        EmailPlaceholderEnglish = "Email coming soon",
        EmailPlaceholderArabic = "البريد الإلكتروني هيتضاف قريب",
        ContactsPlaceholderEnglish = "Contact details coming soon",
        ContactsPlaceholderArabic = "بيانات التواصل هتتضاف قريب"
    };
}

public sealed class ContentService(StoreDb db)
{
    public Task<StoreContent> ReadAsync(bool publishedOnly, CancellationToken ct) =>
        db.ContentRevisions.AsNoTracking().Where(x => !publishedOnly || x.Published)
            .OrderByDescending(x => x.Id).FirstAsync(ct);

    public async Task SaveAsync(StoreContent input, bool publish, string actor, CancellationToken ct)
    {
        input.Id = 0;
        input.Published = publish;
        input.CreatedAt = DateTimeOffset.UtcNow;
        input.ActorId = actor;
        input.PublicEmail = string.IsNullOrWhiteSpace(input.PublicEmail) ? null : input.PublicEmail.Trim();
        db.ContentRevisions.Add(input);
        await db.SaveChangesAsync(ct);
    }
}
