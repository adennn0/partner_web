namespace Partner.Api.Identity;

public sealed class SmtpEmailOptions
{
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; } = 587;
    public string UserName { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string SenderAddress { get; init; } = string.Empty;
    public string SenderName { get; init; } = "Partner";
    public int TimeoutSeconds { get; init; } = 10;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Host)) throw new InvalidOperationException("Email:Smtp:Host is required outside Development.");
        if (Port is < 1 or > 65535) throw new InvalidOperationException("Email:Smtp:Port must be between 1 and 65535.");
        if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Password))
            throw new InvalidOperationException("Email:Smtp:UserName and Email:Smtp:Password are required outside Development.");
        if (string.IsNullOrWhiteSpace(SenderName) || SenderName.Length > 120)
            throw new InvalidOperationException("Email:Smtp:SenderName must contain 1–120 characters.");
        if (TimeoutSeconds is < 1 or > 60) throw new InvalidOperationException("Email:Smtp:TimeoutSeconds must be between 1 and 60.");
        try { _ = new System.Net.Mail.MailAddress(SenderAddress); }
        catch (FormatException exception) { throw new InvalidOperationException("Email:Smtp:SenderAddress must be a valid email address.", exception); }
    }
}
