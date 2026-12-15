using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Viralt.E2ETests.Infrastructure;

/// <summary>Answer of <c>GET api/environment</c> (contracts/api-environment-testing.md).</summary>
public sealed class EnvironmentInfoResponse
{
    [JsonPropertyName("stage")] public string? Stage { get; set; }
    [JsonPropertyName("payments")] public string? Payments { get; set; }
}

/// <summary>Outcome of the guard: <see cref="Allowed"/> or the failure message of the contract.</summary>
public sealed record GuardResult(bool Allowed, string? Error, string? Stage = null, string? Payments = null)
{
    public static GuardResult Ok(string stage, string payments) => new(true, null, stage, payments);
    public static GuardResult Fail(string error, string? stage = null, string? payments = null) => new(false, error, stage, payments);
}

/// <summary>
/// Initial guard of the E2E run (contracts/e2e-runner.md "Guarda inicial"): refuses a production target or
/// payments outside the sandbox, before anything is created. <see cref="Evaluate"/> is pure (unit tested);
/// <see cref="CheckAsync"/> only adds the HTTP call.
/// </summary>
public static class EnvironmentGuard
{
    public const string PRODUCTION_MESSAGE = "alvo em produção: teste E2E não permitido";
    public const string PAYMENTS_MESSAGE_FORMAT = "pagamentos do alvo não estão em ambiente de testes ({0})";
    public const string UNREACHABLE_MESSAGE = "alvo inacessível";

    public static GuardResult Evaluate(string? stage, string? payments)
    {
        var normalizedStage = (stage ?? string.Empty).Trim().ToLowerInvariant();
        var normalizedPayments = (payments ?? string.Empty).Trim().ToLowerInvariant();

        // A missing/unknown stage is production (FR-001): never run against it.
        if (normalizedStage is not ("development" or "homologation"))
            return GuardResult.Fail(PRODUCTION_MESSAGE, normalizedStage, normalizedPayments);
        if (normalizedPayments != "sandbox")
            return GuardResult.Fail(string.Format(PAYMENTS_MESSAGE_FORMAT, normalizedPayments), normalizedStage, normalizedPayments);
        return GuardResult.Ok(normalizedStage, normalizedPayments);
    }

    public static async Task<GuardResult> CheckAsync(HttpClient http, string apiUrl, CancellationToken cancellationToken = default)
    {
        EnvironmentInfoResponse? info;
        try
        {
            using var response = await http.GetAsync($"{apiUrl.TrimEnd('/')}/api/environment", cancellationToken);
            if (!response.IsSuccessStatusCode) return GuardResult.Fail(UNREACHABLE_MESSAGE);
            info = await response.Content.ReadFromJsonAsync<EnvironmentInfoResponse>(cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                       or NotSupportedException or InvalidOperationException)
        {
            return GuardResult.Fail(UNREACHABLE_MESSAGE);
        }
        if (info == null) return GuardResult.Fail(UNREACHABLE_MESSAGE);
        return Evaluate(info.Stage, info.Payments);
    }
}
