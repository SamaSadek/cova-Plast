namespace Store.Web.Features.Orders;

public enum OrderStatus { Placed, Shipped, Delivered, Cancelled, Confirmed, Packed }
public enum PaymentStatus { DueOnDelivery, Collected, Voided }

public sealed class Order
{
    public Guid Id { get; set; }
    public Guid CartId { get; set; }
    public Guid RequestKey { get; set; }
    public string Number { get; set; } = "";
    public byte[]? AccessHash { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string Area { get; set; } = "";
    public string City { get; set; } = "";
    public bool UsesDispatchAllocation { get; set; }
    public string? CashCollectorId { get; set; }
    public DateTimeOffset? CashCollectedAt { get; set; }
    public string? CashReference { get; set; }
    public long? CashCollectedAmount { get; set; }
    public string Estimate { get; set; } = "";
    public string Currency { get; set; } = "EGP";
    public long Subtotal { get; set; }
    public long Shipping { get; set; }
    public long Total { get; set; }
    public OrderStatus Status { get; set; }
    public PaymentStatus Payment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<OrderItem> Items { get; set; } = [];
}

public sealed class OrderItem
{
    public int Id { get; set; }
    public Guid OrderId { get; set; }
    public int VariantId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string ArabicName { get; set; } = "";
    public long UnitPrice { get; set; }
    public int Quantity { get; set; }
    public long LineTotal { get; set; }
}

public sealed class AdminAuditLog
{
    public long Id { get; set; }
    public string ActorId { get; set; } = "";
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
