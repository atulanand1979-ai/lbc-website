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
        Assert.Contains("Collect £7.50 at the class", m.AdminCopyHtml);
        Assert.Equal("New booking: Sam, Leicester, Monday 7pm, Mon 7 Dec", m.AdminCopySubject);
    }

    [Fact]
    public void Payment_failed_admin_notice_says_what_happened_and_what_to_do()
    {
        var user = new User { UserId = "u1", Email = "sam@example.com", Name = "Sam Kaur", Phone = "07700900000" };
        var membership = new Membership { Id = "m1", Email = user.Email, Tier = MembershipTier.Bronze, MonthlyPricePence = 2500 };

        var m = EmailTemplates.MembershipPaymentFailed(Site, user, membership);

        Assert.Equal("Payment failed: Sam Kaur (Bronze membership)", m.AdminCopySubject);
        Assert.Contains("£25 Direct Debit payment", m.AdminCopyHtml);
        Assert.Contains("07700900000", m.AdminCopyHtml);
        Assert.Contains("What to do", m.AdminCopyHtml);
        Assert.DoesNotContain("What to do", m.HtmlBody);
    }

    [Fact]
    public void Password_emails_are_not_copied_to_admin()
    {
        Assert.Null(EmailTemplates.SetPassword(Site, "sam@example.com", Link, isReset: true).AdminCopyHtml);
        Assert.Null(EmailTemplates.SetPassword(Site, "sam@example.com", Link, isReset: false).AdminCopyHtml);
    }

    [Theory]
    [InlineData(true, "Choose a new password", "1 hour")]
    [InlineData(false, "Choose your password", "7 days")]
    public void Password_emails_use_the_wording_that_gets_delivered(bool isReset, string heading, string lifetime)
    {
        // The old "Reset your password" wording was silently dropped on the way to Gmail (2026-12-24).
        var m = EmailTemplates.SetPassword(Site, "sam@example.com", Link, isReset);

        Assert.Equal("Your Leicester Bhangra Classes account", m.Subject);
        Assert.Contains(heading, m.HtmlBody);
        Assert.Contains("Hello from Leicester Bhangra Classes", m.HtmlBody);
        Assert.Contains(lifetime, m.HtmlBody);
        Assert.DoesNotContain("Reset your password", m.HtmlBody);
        Assert.DoesNotContain("Someone asked", m.HtmlBody);
        // Link is in the button and also written out as text.
        Assert.Equal(2, m.HtmlBody.Split("token=SECRET").Length - 1);
    }

    [Fact]
    public async Task Sender_sends_the_customer_email_then_the_admin_copy()
    {
        var log = new ListLogger();
        var sender = new SmtpEmailSender(Options.Create(new SmtpOptions { Mode = "Log" }), Options.Create(Site), log);

        await sender.SendAsync(new EmailMessage("sam@example.com", "Booking confirmed", "<p>customer</p>") { AdminCopyHtml = "<p>copy</p>" });
        await sender.SendAsync(new EmailMessage("sam@example.com", "Reset your password", "<p>link</p>"));
        await sender.SendAsync(new EmailMessage("sam@example.com", "Payment problem", "<p>customer</p>") { AdminCopyHtml = "<p>notice</p>", AdminCopySubject = "Payment failed: Sam" });

        Assert.Equal(5, log.Messages.Count);
        Assert.Contains("Payment failed: Sam", log.Messages[4]);
        Assert.Contains("To=sam@example.com", log.Messages[0]);
        Assert.Contains("To=admin@lbc.test", log.Messages[1]);
        Assert.Contains("Copy: Booking confirmed (to sam@example.com)", log.Messages[1]);
        Assert.Contains("Reset your password", log.Messages[2]);
    }

    [Theory]
    [InlineData("a@x.com", new[] { "a@x.com" })]
    [InlineData(" a@x.com, b@y.com ", new[] { "a@x.com", "b@y.com" })]
    [InlineData("a@x.com;b@y.com;", new[] { "a@x.com", "b@y.com" })]
    public void Redirect_can_list_several_addresses(string setting, string[] expected)
        => Assert.Equal(expected, SmtpEmailSender.SplitAddresses(setting));

    private sealed class ListLogger : ILogger<SmtpEmailSender>
    {
        public readonly List<string> Messages = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
