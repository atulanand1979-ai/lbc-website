using Lbc.Core;
using Lbc.Core.Abstractions;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Lbc.Infrastructure;

public sealed class SmtpOptions
{
    public const string Section = "Smtp";
    /// <summary>"Smtp" sends real mail; "Log" just writes emails to the log (local development).</summary>
    public string Mode { get; set; } = "Log";
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    /// <summary>"StartTls" (port 587), "SslOnConnect" (port 465) or "None" (local test servers only).</summary>
    public string Security { get; set; } = "StartTls";
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "info@leicesterbhangraclasses.co.uk";
    public string FromName { get; set; } = "Leicester Bhangra Classes";
    /// <summary>
    /// Testing aid: when set, every email goes to this address (or comma/semicolon-separated addresses)
    /// instead of its real recipient, and the subject is prefixed with the original recipient. Leave empty in production.
    /// </summary>
    public string? RedirectAllTo { get; set; }
}

/// <summary>
/// Sends mail through any SMTP server (the client's own mailbox provider).
/// Messages with <see cref="EmailMessage.AdminCopyHtml"/> are also copied to Site:AdminEmail.
/// </summary>
public sealed class SmtpEmailSender(IOptions<SmtpOptions> options, IOptions<SiteOptions> site, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        await SendOneAsync(message, ct);

        var admin = site.Value.AdminEmail?.Trim();
        if (message.AdminCopyHtml is null || string.IsNullOrEmpty(admin)
            || string.Equals(admin, message.To, StringComparison.OrdinalIgnoreCase))
            return;

        // The customer's email has gone; a failed copy must not make the caller think otherwise.
        try
        {
            var subject = message.AdminCopySubject ?? $"Copy: {message.Subject} (to {message.To})";
            await SendOneAsync(new EmailMessage(admin, subject, message.AdminCopyHtml, ReplyTo: message.To), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to send admin copy of '{Subject}'", message.Subject);
        }
    }

    private async Task SendOneAsync(EmailMessage message, CancellationToken ct)
    {
        var o = options.Value;
        if (!string.IsNullOrWhiteSpace(o.RedirectAllTo))
            message = message with { To = o.RedirectAllTo.Trim(), Subject = $"[to {message.To}] {message.Subject}" };

        // A list of addresses (several admins, or the testers' redirect) gets one separate email each,
        // so no recipient sees the others and "Reply all" on an admin notice can't expose them to a customer.
        var recipients = SplitAddresses(message.To);

        if (!string.Equals(o.Mode, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var to in recipients)
                logger.LogInformation("EMAIL (not sent, Smtp:Mode={Mode}) To={To} Subject={Subject}\n{Body}", o.Mode, to, message.Subject, message.HtmlBody);
            return;
        }

        var security = o.Security.ToLowerInvariant() switch
        {
            "sslonconnect" => SecureSocketOptions.SslOnConnect,
            "none" => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTls,
        };

        using var client = new SmtpClient();
        await client.ConnectAsync(o.Host, o.Port, security, ct);
        if (!string.IsNullOrEmpty(o.Username)) await client.AuthenticateAsync(o.Username, o.Password ?? "", ct);
        foreach (var to in recipients)
        {
            var mime = new MimeMessage();
            mime.From.Add(new MailboxAddress(o.FromName, o.FromAddress));
            mime.To.Add(MailboxAddress.Parse(to));
            if (message.ReplyTo is not null) mime.ReplyTo.Add(MailboxAddress.Parse(message.ReplyTo));
            mime.Subject = message.Subject;
            mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody }.ToMessageBody();
            await client.SendAsync(new SendRequest(mime), ct);
        }
        await client.DisconnectAsync(true, ct);
    }

    /// <summary>Splits "a@x.com, b@y.com; c@z.com" into its addresses.</summary>
    public static string[] SplitAddresses(string addresses) =>
        addresses.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
