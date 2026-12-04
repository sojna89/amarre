using MailKit;
using MailKit.Net.Smtp;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Localization;
using MimeKit;
using MimeKit.Text;
using Remotely.Shared.Entities;

namespace Remotely.Server.Services;

public interface IEmailSenderEx
{
    Task<bool> SendEmailAsync(string email, string replyTo, string subject, string htmlMessage, string? organizationID = null);

    Task<bool> SendEmailAsync(string email, string subject, string htmlMessage, string? organizationID = null);
}

public class EmailSender : IEmailSender
{
    public EmailSender(IEmailSenderEx emailSenderEx)
    {
        EmailSenderEx = emailSenderEx;
    }

    private IEmailSenderEx EmailSenderEx { get; }

    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        return EmailSenderEx.SendEmailAsync(email, subject, htmlMessage, string.Empty);
    }
}

public class EmailSenderEx : IEmailSenderEx, IEmailSender<RemotelyUser>
{
    private readonly IDataService _dataService;
    private readonly ILogger<EmailSenderEx> _logger;
    private readonly IStringLocalizer _localizer;

    public EmailSenderEx(
        IDataService dataService,
        ILogger<EmailSenderEx> logger,
        IStringLocalizer localizer)
    {
        _dataService = dataService;
        _logger = logger;
        _localizer = localizer;
    }

    public async Task SendConfirmationLinkAsync(RemotelyUser user, string email, string confirmationLink)
    {
        await SendEmailAsync(
            email,
            _localizer["account.email.confirm.subject"],
            // Lien déjà encodé en HTML par la page appelante.
            _localizer["account.email.confirm.body", new { link = confirmationLink }],
            user.OrganizationID);
    }

    public async Task<bool> SendEmailAsync(
        string toEmail,
        string replyTo,
        string subject,
        string htmlMessage,
        string? organizationID = null)
    {
        try
        {
            var settings = await _dataService.GetSettings();

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(settings.SmtpDisplayName, settings.SmtpEmail));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.ReplyTo.Add(MailboxAddress.Parse(replyTo));
            message.Subject = subject;
            message.Body = new TextPart(TextFormat.Html)
            {
                Text = htmlMessage
            };

            using var client = new SmtpClient();

            if (!string.IsNullOrWhiteSpace(settings.SmtpLocalDomain))
            {
                client.LocalDomain = settings.SmtpLocalDomain;
            }

            client.CheckCertificateRevocation = settings.SmtpCheckCertificateRevocation;

            await client.ConnectAsync(settings.SmtpHost, settings.SmtpPort);

            if (!string.IsNullOrWhiteSpace(settings.SmtpUserName) &&
                !string.IsNullOrWhiteSpace(settings.SmtpPassword))
            {
                await client.AuthenticateAsync(settings.SmtpUserName, settings.SmtpPassword);
            }

            await client.SendAsync(new SendRequest(message));
            await client.DisconnectAsync(true);

            // Pas d'adresse du destinataire dans les journaux (donnée personnelle)
            _logger.LogInformation("Email successfully sent.  Subject: \"{subject}\".", subject);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while sending email.");
            return false;
        }
    }

    public async Task<bool> SendEmailAsync(string email, string subject, string htmlMessage, string? organizationID = null)
    {
        var settings = await _dataService.GetSettings();
        return await SendEmailAsync(email, settings.SmtpEmail, subject, htmlMessage, organizationID);
    }

    public async Task SendPasswordResetCodeAsync(RemotelyUser user, string email, string resetCode)
    {
        await SendEmailAsync(
            email,
            _localizer["account.email.resetPassword.subject"],
            _localizer["account.email.resetCode.body", new { code = System.Net.WebUtility.HtmlEncode(resetCode) }],
            user.OrganizationID);
    }

    public async Task SendPasswordResetLinkAsync(RemotelyUser user, string email, string resetLink)
    {
        await SendEmailAsync(
            email,
            _localizer["account.email.resetPassword.subject"],
            // Lien déjà encodé en HTML par la page appelante.
            _localizer["account.email.resetLink.body", new { link = resetLink }],
            user.OrganizationID);
    }
}

public class EmailSenderFake(ILogger<EmailSenderFake> _logger) : IEmailSenderEx
{
    public Task<bool> SendEmailAsync(string email, string replyTo, string subject, string htmlMessage, string? organizationID = null)
    {
        _logger.LogInformation(
            "Fake EmailSender registered in dev mode. " +
            "Email would have been sent to {email}." +
            "\n\nSubject: {EmailSubject}. " +
            "\n\nMessage: {EmailMessage}",
            email,
            subject,
            htmlMessage);
        return Task.FromResult(true);
    }

    public Task<bool> SendEmailAsync(string email, string subject, string htmlMessage, string? organizationID = null)
    {
        return SendEmailAsync(email, "", subject, htmlMessage, organizationID);
    }
}