namespace Viralt.DTO.Settings
{
    /// <summary>Frontend configuration (section <c>Frontend</c>, env var <c>Frontend__BaseUrl</c>).</summary>
    public class FrontendSetting
    {
        public const string SECTION = "Frontend";

        /// <summary>Public base URL of the frontend, used to build the links of the e-mails
        /// (password reset, e-mail confirmation, invites).</summary>
        public string BaseUrl { get; set; } = string.Empty;
    }
}
