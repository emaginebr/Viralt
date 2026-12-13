namespace Viralt.Mcp.Api;

/// <summary>Stable error codes produced by the MCP server itself (the API codes pass through unchanged).</summary>
public static class ApiErrorCodes
{
    public const string TOKEN_INVALID = "TOKEN_INVALID";
    public const string TOKEN_INVALID_MESSAGE =
        "Token inválido, expirado ou revogado. Crie um novo em Conta > Tokens de acesso.";

    public const string FORBIDDEN = "FORBIDDEN";
    public const string FORBIDDEN_MESSAGE = "Ação não permitida para este token.";
    /// <summary>Feature 017: action above the plan of the account owner (403 of the API).</summary>
    public const string PLAN_LIMIT_REACHED = "PLAN_LIMIT_REACHED";
    public const string PLAN_LIMIT_REACHED_MESSAGE =
        "O plano da conta não permite esta ação. Faça upgrade do plano no painel do Viralt.";

    public const string NOT_FOUND = "NOT_FOUND";
    public const string NOT_FOUND_MESSAGE = "Registro não encontrado (ou não pertence a esta conta).";

    public const string VALIDATION_ERROR = "VALIDATION_ERROR";
    public const string CONFLICT = "CONFLICT";
    public const string REQUEST_FAILED = "REQUEST_FAILED";

    public const string RATE_LIMITED = "RATE_LIMITED";
    public const string RATE_LIMITED_MESSAGE = "Muitas chamadas em pouco tempo. Tente novamente em instantes.";

    public const string UPSTREAM_ERROR = "UPSTREAM_ERROR";
    public const string UPSTREAM_ERROR_MESSAGE = "O Viralt não conseguiu concluir a operação agora. Tente novamente em instantes.";

    public const string INVALID_ARGUMENT = "INVALID_ARGUMENT";
    public const string FILE_TOO_LARGE = "FILE_TOO_LARGE";
    public const string INTERNAL_ERROR = "INTERNAL_ERROR";
    public const string INTERNAL_ERROR_MESSAGE = "Erro inesperado no servidor MCP.";
}

/// <summary>
/// Failure of a call to the Viralt API (or of the MCP-side validation), already mapped to the
/// contract (contracts/mcp-tools.md): <c>{ code, mensagem, erros }</c>. Tools turn it into a result with
/// <c>isError: true</c>.
/// </summary>
public sealed class ViraltApiException : Exception
{
    public ViraltApiException(string code, string mensagem, IReadOnlyList<string>? erros = null,
        int? statusCode = null, int? retryAfterSeconds = null)
        : base(mensagem)
    {
        Code = code;
        Mensagem = mensagem;
        Erros = erros ?? Array.Empty<string>();
        StatusCode = statusCode;
        RetryAfterSeconds = retryAfterSeconds;
    }

    public string Code { get; }

    public string Mensagem { get; }

    public IReadOnlyList<string> Erros { get; }

    /// <summary>HTTP status of the API (null for MCP-side validation).</summary>
    public int? StatusCode { get; }

    /// <summary>Seconds of <c>Retry-After</c> (429 of the API).</summary>
    public int? RetryAfterSeconds { get; }

    public static ViraltApiException InvalidArgument(string message) =>
        new(ApiErrorCodes.INVALID_ARGUMENT, message);

    public static ViraltApiException NotFound(string? message = null) =>
        new(ApiErrorCodes.NOT_FOUND, message ?? ApiErrorCodes.NOT_FOUND_MESSAGE, statusCode: 404);
}
