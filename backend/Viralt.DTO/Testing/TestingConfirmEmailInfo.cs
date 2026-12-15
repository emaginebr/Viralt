using Viralt.DTO.Domain;

namespace Viralt.DTO.Testing
{
    /// <summary>Body of <c>POST api/testing/confirm-email</c>.</summary>
    public class TestingConfirmEmailRequest
    {
        public string Email { get; set; }
    }

    /// <summary>200 <c>{ sucesso: true, emailConfirmed: true }</c>.</summary>
    public class TestingConfirmEmailResult : StatusResult
    {
        public bool EmailConfirmed { get; set; }
    }
}
