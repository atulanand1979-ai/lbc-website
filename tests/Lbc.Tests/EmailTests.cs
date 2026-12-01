using Lbc.Core;
using Lbc.Core.Abstractions;
using Lbc.Core.Domain;
using Lbc.Core.Services;
using Lbc.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lbc.Tests;

public class EmailTests
{
    private static readonly SiteOptions Site = new() { BaseUrl = "https://lbc.test", AdminEmail = "admin@lbc.test" };
    private const string Link = "https://lbc.test/account/set-password?token=SECRET";

    [Fact]
    public void Booking_email_has_an_admin_copy_without_the_account_link()
    {
        var booking = new Booking
        {
            Id = "b1", VenueSlug = "leicester", ClassId = "c1", Date = new DateOnly(2026, 12, 7),
            Email = "sam@example.com", Name = "Sam", Phone = "07700900000",
            Status = BookingStatus.PayAtClass, AmountPence = 750, ClassLabel = "Leicester, Monday 7pm",
        };

        var m = EmailTemplates.BookingConfirmed(Site, booking, null, Link);

        Assert.Contains("SECRET", m.HtmlBody);
        Assert.NotNull(m.AdminCopyHtml);
        Assert.DoesNotContain("SECRET", m.AdminCopyHtml);
        Assert.Contains("sam@example.com", m.AdminCopyHtml);
        Assert.Contains("Leicester, Monday 7pm", m.AdminCopyHtml);
    }

    [Fact]
    public void Password_emails_are_not_copied_to_admin()
    {
        Assert.Null(EmailTemplates.SetPassword(Site, "sam@example.com", Link, isReset: true).AdminCopyHtml);
        Assert.Null(EmailTemplates.SetPassword(Site, "sam@example.com", Link, isReset: false).AdminCopyHtml);
    }

    [Fact]
    public async Task Sender_sends_the_customer_email_then_the_admin_copy()
    {
        var log = new ListLogger();
        var sender = new SmtpEmailSender(Options.Create(new SmtpOptions { Mode = "Log" }), Options.Create(Site), log);

        await sender.SendAsync(new EmailMessage("sam@example.com", "Booking confirmed", "<p>customer</p>") { AdminCopyHtml = "<p>copy</p>" });
        await sender.SendAsync(new EmailMessage("sam@example.com", "Reset your password", "<p>link</p>"));

        Assert.Equal(3, log.Messages.Count);
        Assert.Contains("To=sam@example.com", log.Messages[0]);
        Assert.Contains("To=admin@lbc.test", log.Messages[1]);
        Assert.Contains("Copy: Booking confirmed (to sam@example.com)", log.Messages[1]);
        Assert.Contains("Reset your password", log.Messages[2]);
    }

    private sealed class ListLogger : ILogger<SmtpEmailSender>
    {
        public readonly List<string> Messages = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
