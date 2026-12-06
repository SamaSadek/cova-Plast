using System.Net;
using System.Net.Mail;
using Store.Web.Features.Notifications;

namespace Store.Web.Infrastructure;

public sealed class SmtpOrderEmail(IConfiguration configuration) : IOrderEmail
{
    public async Task SendAsync(string recipient, string number, string eventType, CancellationToken cancellationToken)
    {
        var host = configuration["Notifications:SmtpHost"]!;
        var port = configuration.GetValue("Notifications:SmtpPort", 587);
        var from = configuration["Notifications:From"]!;
        using var smtp = new SmtpClient(host, port) { EnableSsl = true };
        if (configuration["Notifications:SmtpUsername"] is { Length: > 0 } username)
            smtp.Credentials = new NetworkCredential(username, configuration["Notifications:SmtpPassword"]);

        var subject = eventType switch
        {
            "order.placed" => "Order received",
            "order.shipped" => "Order shipped",
            _ => throw new InvalidOperationException("Unsupported notification.")
        };
        using var message = new MailMessage(from, recipient, $"Cova Plast · {subject}", $"{subject}. Your order reference is {number}.");
        await smtp.SendMailAsync(message, cancellationToken);
    }
}
