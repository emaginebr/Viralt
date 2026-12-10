namespace Viralt.DTO.Settings
{
    public class MailerSendSetting
    {
        public string ApiToken { get; set; } = string.Empty;
        public string FromEmail { get; set; } = "noreply@viralt.site";
        public string FromName { get; set; } = "Viralt";
        public const string DEFAULT_API_URL = "https://api.mailersend.com/v1/";

        public string ApiUrl { get; set; } = DEFAULT_API_URL;
        /// <summary>HttpClient timeout of the MailerSend calls (<c>MailerSend__TimeoutSeconds</c>).</summary>
        public int TimeoutSeconds { get; set; } = 30;
    }
}
