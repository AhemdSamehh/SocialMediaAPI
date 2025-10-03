using System.Security.Authentication;
using SocialMedia.Application.ServiceContracts;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Text;
using SocialMedia.Application.Dtos;

namespace SocialMedia.Infrastructure.Email;

public class EmailService : IEmailService
{
    private readonly EmailOptions _emailOptions;

    public EmailService(IOptions<EmailOptions> emailOptions)
    {
        _emailOptions = emailOptions.Value;
    }
    public async Task SendEmailAsync(EmailDto emailDto)
    {
        var email = new MimeMessage();
        email.From.Add(MailboxAddress.Parse(_emailOptions.From));
        email.To.Add(MailboxAddress.Parse(emailDto.User.Email));
        if (emailDto.Type == EmailType.Verification)
        {
            email.Subject = "Activate Your Account";
            email.Body = new TextPart(TextFormat.Html) { Text = EmailTemplate.ActivateTemplate(_emailOptions.EmailVerificationUrl + emailDto.User.EmailVerificationToken, emailDto.User.EmailVerificationTokenExpiryTime.Value) };
        }
        else if (emailDto.Type == EmailType.ForgetPassword)
        {
            email.Subject = "Reset Passowrd";
            email.Body = new TextPart(TextFormat.Html) { Text = EmailTemplate.ResetPasswordTemplate(_emailOptions.PasswordResetUrl + emailDto.User.PasswordResetToken, emailDto.User.PasswordResetTokenExpiryTime.Value) };
        }
        await _sendEmail(email);
    }

    private async Task _sendEmail(MimeMessage email)
    {
        using var smtpClient = new SmtpClient();
        smtpClient.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
        smtpClient.CheckCertificateRevocation = false;
        await smtpClient.ConnectAsync(_emailOptions.Smtp, _emailOptions.Port, SecureSocketOptions.StartTls);
        await smtpClient.AuthenticateAsync(_emailOptions.EmailVerificationUrl, _emailOptions.Password);
        await smtpClient.SendAsync(email);
        await smtpClient.DisconnectAsync(true);
    }
}