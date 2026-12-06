using Microsoft.EntityFrameworkCore;
using Store.Web.Data;

namespace Store.Web.Features.Notifications;

public sealed class OutboxMessage
{
    public long Id { get; set; }
    public Guid OrderId { get; set; }
    public string EventType { get; set; } = "";
    public string DeduplicationKey { get; set; } = "";
    public int Attempts { get; set; }
    public DateTimeOffset NextAttempt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
}

public static class OrderNotifications
{
    public static void Queue(StoreDb db, Guid orderId, string eventType) =>
        db.Outbox.Add(new OutboxMessage
        {
            OrderId = orderId, EventType = eventType, DeduplicationKey = $"{orderId:N}:{eventType}",
            NextAttempt = DateTimeOffset.UtcNow
        });
}

public interface IOrderEmail
{
    Task SendAsync(string recipient, string number, string eventType, CancellationToken cancellationToken);
}

public sealed class OutboxWorker(IServiceScopeFactory scopes, ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await SendNextAsync(stoppingToken))
                    continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("The order notification queue is temporarily unavailable.");
            }

            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
    }

    private async Task<bool> SendNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDb>();
        var email = scope.ServiceProvider.GetRequiredService<IOrderEmail>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var batch = await db.Outbox.FromSqlRaw("""
            SELECT * FROM "Outbox" WHERE "SentAt" IS NULL AND "NextAttempt" <= NOW()
            ORDER BY "NextAttempt", "Id" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        if (batch.SingleOrDefault() is not { } message)
            return false;

        var order = await db.Orders.AsNoTracking().Where(o => o.Id == message.OrderId)
            .Select(o => new { o.Number, o.Email }).SingleAsync(ct);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            await email.SendAsync(order.Email, order.Number, message.EventType, timeout.Token);
            message.SentAt = DateTimeOffset.UtcNow;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            message.Attempts = Math.Min(message.Attempts + 1, 16);
            message.NextAttempt = DateTimeOffset.UtcNow.AddMinutes(Math.Min(1 << message.Attempts, 360));
            logger.LogWarning("Order notification {OutboxId} will be retried.", message.Id);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
