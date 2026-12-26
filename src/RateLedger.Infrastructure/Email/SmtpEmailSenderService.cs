using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using RateLedger.Application.Abstractions;

namespace RateLedger.Infrastructure.Email;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "RateLedger — Kamate i krediti";
    public string PublicBaseUrl { get; set; } = "http://localhost:5080";
}

public sealed class SmtpEmailSenderService(
    IOptions<SmtpOptions> options,
    ILogger<SmtpEmailSenderService> logger) : IEmailSenderService
{
    private readonly SmtpOptions _opt = options.Value;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_opt.Host) &&
        !string.IsNullOrWhiteSpace(_opt.FromEmail);

    public string PublicBaseUrl => (_opt.PublicBaseUrl ?? "http://localhost:5080").TrimEnd('/');

    public async Task SendAsync(string toEmail, string subject, string htmlBody, string plainTextBody, CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            logger.LogWarning("SMTP nije podešen — poruka za {Email} nije poslana.", toEmail);
            return;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_opt.FromName, _opt.FromEmail));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;

        var builder = new BodyBuilder
        {
            HtmlBody = htmlBody,
            TextBody = plainTextBody
        };
        message.Body = builder.ToMessageBody();

        using var client = new SmtpClient();
        var secureOption = _opt.UseSsl
            ? (_opt.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls)
            : SecureSocketOptions.None;

        await client.ConnectAsync(_opt.Host, _opt.Port, secureOption, ct);
        if (!string.IsNullOrWhiteSpace(_opt.Username))
            await client.AuthenticateAsync(_opt.Username, _opt.Password, ct);

        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);
    }
}
