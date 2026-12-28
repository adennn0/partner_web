using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.AspNetCore.Identity;

namespace Partner.Api.Identity;

public sealed class SmtpIdentityEmailSender(SmtpEmailOptions options) : IEmailSender<IdentityUser>
{
    public Task SendConfirmationLinkAsync(IdentityUser user, string email, string confirmationLink) => SendAsync(
        email,
        "Confirm your Partner email / Partner e-posta adresini doğrula",
        "Confirm your email address by opening this link:\n" + WebUtility.HtmlDecode(confirmationLink) +
        "\n\nE-posta adresini doğrulamak için bu bağlantıyı aç:\n" + WebUtility.HtmlDecode(confirmationLink) +
        "\n\nIf you did not create this account, you can ignore this email. / Bu hesabı sen oluşturmadıysan bu e-postayı yok sayabilirsin.");

    public Task SendPasswordResetLinkAsync(IdentityUser user, string email, string resetLink) => SendAsync(
        email,
        "Reset your Partner password / Partner parolanı yenile",
        "Reset your password by opening this link:\n" + WebUtility.HtmlDecode(resetLink) +
        "\n\nParolanı yenilemek için bu bağlantıyı aç:\n" + WebUtility.HtmlDecode(resetLink) +
        "\n\nIf you did not request a reset, you can ignore this email. / Parola yenileme talebinde bulunmadıysan bu e-postayı yok sayabilirsin.");

    public Task SendPasswordResetCodeAsync(IdentityUser user, string email, string resetCode) => SendAsync(
        email,
        "Your Partner password reset code / Partner parola yenileme kodun",
        "Enter this code to reset your password:\n" + resetCode +
        "\n\nParolanı yenilemek için bu kodu gir:\n" + resetCode +
        "\n\nIf you did not request a reset, you can ignore this email. / Parola yenileme talebinde bulunmadıysan bu e-postayı yok sayabilirsin.");

    private async Task SendAsync(string recipient, string subject, string body)
    {
        var address = new MailAddress(recipient);
        using var message = new MailMessage
        {
            From = new MailAddress(options.SenderAddress, options.SenderName, Encoding.UTF8),
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            Body = body,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };
        message.To.Add(address);

        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new System.Net.NetworkCredential(options.UserName, options.Password),
            Timeout = options.TimeoutSeconds * 1000
        };
        await client.SendMailAsync(message).WaitAsync(TimeSpan.FromSeconds(options.TimeoutSeconds));
    }
}
