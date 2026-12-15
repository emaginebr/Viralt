namespace Viralt.DTO.Testing
{
    /// <summary>Codes of <c>POST api/testing/confirm-email</c> (feature 020).</summary>
    public static class TestingCodes
    {
        /// <summary>400: the e-mail is not in <c>Testing:EmailDomain</c>.</summary>
        public const string TEST_EMAIL_DOMAIN = "TEST_EMAIL_DOMAIN";

        /// <summary>404: no organizer account with the e-mail.</summary>
        public const string USER_NOT_FOUND = "USER_NOT_FOUND";
    }
}
