namespace Store.Web.Features.Shipping;

public sealed class NationwideDelivery
{
    public const int SettingsId = 1;
    public int Id { get; set; } = SettingsId;
    public long Fee { get; set; }
}

public sealed class ShippingZone
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ArabicName { get; set; } = "";
    public bool Active { get; set; }
    public long Fee { get; set; }
    public string Estimate { get; set; } = "";
    public string ArabicEstimate { get; set; } = "";
}
