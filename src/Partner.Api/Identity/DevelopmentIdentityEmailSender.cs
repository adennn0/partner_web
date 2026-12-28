using System.Net;
using Microsoft.AspNetCore.Identity;

namespace Partner.Api.Identity;

public sealed class DevelopmentIdentityEmailSender(DevelopmentRecoveryMailbox mailbox) : IEmailSender<IdentityUser>
{
    public Task SendConfirmationLinkAsync(IdentityUser user, string email, string confirmationLink)
    {
        mailbox.Put(email, WebUtility.HtmlDecode(confirmationLink));
        return Task.CompletedTask;
    }

    public Task SendPasswordResetLinkAsync(IdentityUser user, string email, string resetLink)
    {
        mailbox.Put(email, WebUtility.HtmlDecode(resetLink));
        return Task.CompletedTask;
    }

    public Task SendPasswordResetCodeAsync(IdentityUser user, string email, string resetCode)
    {
        mailbox.Put(email, resetCode);
        return Task.CompletedTask;
    }
}
