namespace Viralt.Domain.Exceptions;

/// <summary>Resource missing or owned by another organizer (HTTP 404, never reveals which).</summary>
public class NotFoundException : Exception
{
    public const string DEFAULT_MESSAGE = "Registro não encontrado";

    /// <summary>Optional machine-readable code returned with the 404 (e.g. <c>BRAND_NOT_FOUND</c>).</summary>
    public string Code { get; }

    public NotFoundException(string message = DEFAULT_MESSAGE, string code = null) : base(message)
    {
        Code = code;
    }
}

/// <summary>Unique constraint violation, e.g. e-mail already registered (HTTP 409).</summary>
public class ConflictException : Exception
{
    /// <summary>Optional machine-readable code returned with the 409 (e.g. <c>SUBMISSION_ALREADY_REVIEWED</c>).</summary>
    public string Code { get; }

    public ConflictException(string message, string code = null) : base(message)
    {
        Code = code;
    }
}

/// <summary>Invalid credentials or session (HTTP 401).</summary>
public class UnauthorizedException : Exception
{
    public const string DEFAULT_MESSAGE = "Não autorizado";

    public UnauthorizedException(string message = DEFAULT_MESSAGE) : base(message) { }
}

/// <summary>
/// Authenticated, but the business rules do not allow the action yet (HTTP 403), e.g. creating a
/// campaign before confirming the account e-mail (<c>EMAIL_NOT_CONFIRMED</c>).
/// </summary>
public class ForbiddenException : Exception
{
    /// <summary>Machine-readable code returned with the 403.</summary>
    public string Code { get; }

    public ForbiddenException(string message, string code = null) : base(message)
    {
        Code = code;
    }
}

/// <summary>Invalid input or business rule violation (HTTP 400).</summary>
public class DomainValidationException : Exception
{
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Optional machine-readable code returned with the 400 (e.g. <c>TOO_MANY_TOKENS</c>).</summary>
    public string Code { get; }

    public DomainValidationException(string message, IEnumerable<string> errors = null, string code = null) : base(message)
    {
        Errors = (errors ?? Enumerable.Empty<string>()).ToList();
        Code = code;
    }
}
