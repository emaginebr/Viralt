using System;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Viralt.Domain.Models;

namespace Viralt.API.Auth;

/// <summary>Names, claims and messages of the personal access token authentication (feature 013, research R4).</summary>
public static class PersonalAccessTokenDefaults
{
    /// <summary>Scheme that validates <c>Authorization: Bearer vrt_pat_…</c>.</summary>
    public const string SCHEME = "PersonalAccessToken";
    /// <summary>Default policy scheme: personal access token when the header carries one, JWT Bearer otherwise.</summary>
    public const string SMART_SCHEME = "Smart";
    /// <summary>Authorization policy of the routes that only accept the panel session (JWT).</summary>
    public const string INTERACTIVE_SESSION_POLICY = "InteractiveSession";

    public const string USER_ID_CLAIM = "sub";
    public const string EMAIL_CLAIM = "email";
    public const string NAME_CLAIM = "name";
    public const string AUTH_METHOD_CLAIM = "auth_method";
    public const string AUTH_METHOD_PAT = "pat";
    public const string PAT_ID_CLAIM = "pat_id";

    public const string MSG_TOKEN_INVALID =
        "Token inválido, expirado ou revogado. Crie um novo em Conta > Tokens de acesso.";
    public const string MSG_INTERACTIVE_SESSION_REQUIRED =
        "Esta ação só pode ser feita pelo painel do Viralt, não com um token de acesso.";

    private const string BEARER = "Bearer ";

    /// <summary>True when the request carries <c>Authorization: Bearer vrt_pat_…</c>.</summary>
    public static bool HasPersonalAccessToken(HttpRequest request) => GetPersonalAccessToken(request) != null;

    /// <summary>The <c>vrt_pat_…</c> value of the Authorization header, or null when it carries something else.</summary>
    public static string GetPersonalAccessToken(HttpRequest request)
    {
        string header = request?.Headers[HeaderNames.Authorization];
        if (string.IsNullOrEmpty(header) || !header.StartsWith(BEARER, StringComparison.OrdinalIgnoreCase))
            return null;
        var value = header[BEARER.Length..].Trim();
        return value.StartsWith(PersonalAccessToken.VALUE_PREFIX, StringComparison.Ordinal) ? value : null;
    }
}
