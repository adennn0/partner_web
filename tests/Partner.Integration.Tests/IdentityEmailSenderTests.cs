using Microsoft.AspNetCore.Identity;
using Partner.Api.Identity;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class IdentityEmailSenderTests
{
    [Fact]
    public async Task Development_sender_stores_confirmation_and_reset_messages_in_the_loopback_mailbox()
    {
        var mailbox = new DevelopmentRecoveryMailbox();
        var sender = new DevelopmentIdentityEmailSender(mailbox);
        var user = new IdentityUser { Id = "test-user", Email = "member@example.test" };

        await sender.SendConfirmationLinkAsync(user, user.Email,
            "https://localhost/api/auth/confirmEmail?userId=opaque&amp;code=opaque");
        Assert.True(mailbox.TryTake(user.Email, out var confirmation));
        Assert.Equal("https://localhost/api/auth/confirmEmail?userId=opaque&code=opaque", confirmation);
        Assert.False(mailbox.TryTake(user.Email, out _));

        await sender.SendPasswordResetCodeAsync(user, user.Email, "opaque-reset-code");
        Assert.True(mailbox.TryTake(user.Email, out var resetCode));
        Assert.Equal("opaque-reset-code", resetCode);
    }

    [Fact]
    public void Smtp_settings_require_authenticated_tls_relay_and_valid_sender_configuration()
    {
        var valid = new SmtpEmailOptions
        {
            Host = "smtp.example.test", Port = 587, UserName = "partner", Password = "secret",
            SenderAddress = "noreply@example.test", SenderName = "Partner"
        };
        valid.Validate();

        Assert.Throws<InvalidOperationException>(() => new SmtpEmailOptions().Validate());
        Assert.Throws<InvalidOperationException>(() => new SmtpEmailOptions
        {
            Host = "smtp.example.test", Port = 587, UserName = "partner", Password = "secret",
            SenderAddress = "not-an-email"
        }.Validate());
        Assert.Throws<InvalidOperationException>(() => new SmtpEmailOptions
        {
            Host = "smtp.example.test", Port = 0, UserName = "partner", Password = "secret",
            SenderAddress = "noreply@example.test"
        }.Validate());
    }
}
