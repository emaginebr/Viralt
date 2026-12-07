using Viralt.DTO.MailerSend;

namespace Viralt.Infra.Interfaces.AppServices;

/// <summary>Transactional e-mail through the MailerSend REST API v1 (skill dotnet-mailersend).</summary>
public interface IMailerSendAppService
{
    /// <summary>
    /// Sends one e-mail. <c>From</c> null = <c>MailerSend__FromEmail</c>/<c>MailerSend__FromName</c>.
    /// Throws <see cref="MailerSendException"/> on any failure (never returns "false").
    /// </summary>
    Task<MailerSendResult> SendMail(MailerInfo email);
}
