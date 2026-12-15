using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Viralt.E2ETests.Infrastructure;

public static class StepStatus
{
    public const string PASSED = "passed";
    public const string FAILED = "failed";
    public const string SKIPPED = "skipped";
}

/// <summary>One step of the report: <c>{ number, name, status, durationMs, message }</c> (data-model.md).</summary>
public sealed class StepResult
{
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = StepStatus.SKIPPED;
    [JsonPropertyName("durationMs")] public long DurationMs { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("screenshot")] public string? Screenshot { get; set; }
    [JsonPropertyName("trace")] public string? Trace { get; set; }
}

/// <summary>
/// Report of one run under <c>backend/Viralt.E2ETests/TestResults/e2e/{runId}/</c>: <c>report.json</c> and
/// <c>report.md</c> (target, runId, start, end, steps). Every message goes through <see cref="SecretMasker"/>.
/// </summary>
public sealed class E2EReport
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly SecretMasker _masker;

    [JsonPropertyName("target")] public string Target { get; }
    [JsonPropertyName("apiUrl")] public string ApiUrl { get; }
    [JsonPropertyName("runId")] public string RunId { get; }
    [JsonPropertyName("startedAt")] public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;
    [JsonPropertyName("finishedAt")] public DateTimeOffset? FinishedAt { get; private set; }
    [JsonPropertyName("environment")] public string? Environment { get; set; }
    [JsonPropertyName("result")] public string Result => Steps.Any(s => s.Status == StepStatus.FAILED) || Error != null
        ? StepStatus.FAILED
        : Steps.All(s => s.Status == StepStatus.PASSED) ? StepStatus.PASSED : StepStatus.SKIPPED;
    [JsonPropertyName("error")] public string? Error { get; private set; }
    [JsonPropertyName("steps")] public List<StepResult> Steps { get; } = new();

    [JsonIgnore] public string Directory { get; }

    public E2EReport(string target, string apiUrl, string runId, IEnumerable<string> stepNames, SecretMasker masker, string? rootDirectory = null)
    {
        _masker = masker;
        Target = target;
        ApiUrl = apiUrl;
        RunId = runId;
        var number = 1;
        foreach (var name in stepNames) Steps.Add(new StepResult { Number = number++, Name = name });
        Directory = Path.Combine(rootDirectory ?? ResultsRoot(), runId);
        System.IO.Directory.CreateDirectory(Directory);
    }

    public string Mask(string? text) => _masker.Mask(text);

    /// <summary>Failure before step 1 (guard, missing variables): every step stays skipped.</summary>
    public void FailBeforeSteps(string message) => Error = Mask(message);

    public void Finish() => FinishedAt = DateTimeOffset.UtcNow;

    public string PathFor(string fileName) => Path.Combine(Directory, fileName);

    public void Save()
    {
        File.WriteAllText(PathFor("report.json"), JsonSerializer.Serialize(this, JsonOptions), Encoding.UTF8);
        File.WriteAllText(PathFor("report.md"), ToMarkdown(), Encoding.UTF8);
    }

    public string ToMarkdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Relatório E2E — {RunId}");
        sb.AppendLine();
        sb.AppendLine($"- **Alvo:** {Target}");
        sb.AppendLine($"- **API:** {ApiUrl}");
        if (Environment != null) sb.AppendLine($"- **Ambiente:** {Environment}");
        sb.AppendLine($"- **Início:** {StartedAt:yyyy-MM-dd HH:mm:ss} UTC");
        if (FinishedAt.HasValue) sb.AppendLine($"- **Fim:** {FinishedAt:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"- **Resultado:** {Result}");
        if (Error != null) sb.AppendLine($"- **Erro:** {Error}");
        sb.AppendLine();
        sb.AppendLine("| # | Etapa | Status | Duração (ms) | Mensagem |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var step in Steps)
        {
            var message = (step.Message ?? string.Empty).Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
            var extra = string.Join(" ", new[] { step.Screenshot, step.Trace }.Where(f => f != null).Select(f => $"[{f}]({f})"));
            sb.AppendLine($"| {step.Number} | {step.Name} | {step.Status} | {step.DurationMs} | {message} {extra} |".Replace("  |", " |"));
        }
        return sb.ToString();
    }

    /// <summary><c>{project dir}/TestResults/e2e</c>: walks up from the test binary to <c>Viralt.E2ETests.csproj</c>.</summary>
    public static string ResultsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Viralt.E2ETests.csproj")))
            dir = dir.Parent;
        var projectDir = dir?.FullName ?? AppContext.BaseDirectory;
        return Path.Combine(projectDir, "TestResults", "e2e");
    }
}

/// <summary>
/// Runs the steps in their fixed order: a failure marks every later step as skipped (contracts/e2e-runner.md).
/// One console line per step through <paramref name="log"/>.
/// </summary>
public sealed class StepRunner
{
    private readonly E2EReport _report;
    private readonly Action<string> _log;

    public StepRunner(E2EReport report, Action<string> log)
    {
        _report = report;
        _log = log;
    }

    public bool Failed { get; private set; }

    /// <param name="onFailure">Captures evidence (screenshot, trace) for the failed step.</param>
    /// <param name="onFinished">Called after every executed step (pass or fail), e.g. to rotate the trace chunk.</param>
    public async Task RunAsync(int number, Func<Task<string?>> body,
        Func<StepResult, Task>? onFailure = null, Func<StepResult, Task>? onFinished = null)
    {
        var step = _report.Steps.Single(s => s.Number == number);
        if (Failed)
        {
            step.Status = StepStatus.SKIPPED;
            step.Message = "ignorada: uma etapa anterior falhou";
            _log($"[e2e] {step.Number}/{_report.Steps.Count} {step.Name}: skipped");
            return;
        }

        var watch = Stopwatch.StartNew();
        try
        {
            var message = await body();
            watch.Stop();
            step.Status = StepStatus.PASSED;
            step.Message = _report.Mask(message);
        }
        catch (Exception ex)
        {
            watch.Stop();
            Failed = true;
            step.Status = StepStatus.FAILED;
            step.Message = _report.Mask(FirstLine(ex));
            if (onFailure != null)
            {
                try { await onFailure(step); }
                catch (Exception evidence) { step.Message += _report.Mask($" (evidência não capturada: {FirstLine(evidence)})"); }
            }
        }
        step.DurationMs = watch.ElapsedMilliseconds;
        if (onFinished != null)
        {
            try { await onFinished(step); } catch { /* evidence only */ }
        }
        _log(_report.Mask($"[e2e] {step.Number}/{_report.Steps.Count} {step.Name}: {step.Status} ({step.DurationMs} ms){(string.IsNullOrEmpty(step.Message) ? "" : " — " + step.Message)}"));
        _report.Save();
    }

    private static string FirstLine(Exception ex)
    {
        // Playwright puts the locator in the "Call log" lines: keep a few lines, on one line.
        var lines = $"{ex.GetType().Name}: {ex.Message}"
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => !l.StartsWith('='))
            .Take(4);
        var text = string.Join(" / ", lines);
        return text.Length > 600 ? text[..600] + "…" : text;
    }
}
