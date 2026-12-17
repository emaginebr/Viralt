using System.Text.Json;
using Viralt.E2ETests.Infrastructure;

namespace Viralt.E2ETests.Unit;

/// <summary>Settings, test data, masking and report of the E2E runner (no browser).</summary>
public class E2ESupportTests
{
    private static E2ESettings Settings(Dictionary<string, string> values) =>
        E2ESettings.FromLookup(name => values.TryGetValue(name, out var v) ? v : null);

    [Fact]
    public void Settings_Defaults_ApiUrlFallsBackToBaseUrl()
    {
        var settings = Settings(new() { ["E2E__BaseUrl"] = "http://localhost:3000/" });

        Assert.Equal("http://localhost:3000", settings.BaseUrl);
        Assert.Equal("http://localhost:3000", settings.ApiUrl);
        Assert.Equal("e2e.viralt.test", settings.EmailDomain);
        Assert.True(settings.Headless);
        Assert.Equal(2500, settings.ActionDelayMs);
        Assert.Equal(15, settings.Participants);
    }

    [Fact]
    public void Settings_MissingRequired_ListsTheVariables()
    {
        var settings = Settings(new() { ["E2E__BaseUrl"] = "http://localhost:3000", ["E2E__CardNumber"] = "4444" });

        var missing = settings.MissingRequired();

        Assert.Equal(new[] { "E2E__TestKey" }, missing);
    }

    [Fact]
    public void Settings_Card_DefaultsToSandboxTestData_AndCanBeOverridden()
    {
        var defaults = Settings(new() { ["E2E__BaseUrl"] = "http://localhost:3000" });
        Assert.Equal(E2ESettings.DEFAULT_CARD_NUMBER, defaults.CardNumber);
        Assert.Equal(E2ESettings.DEFAULT_CARD_EXPIRY, defaults.CardExpiry);
        Assert.Equal(E2ESettings.DEFAULT_CARD_CVV, defaults.CardCvv);
        Assert.Equal(E2ESettings.DEFAULT_CARD_HOLDER, defaults.CardHolder);
        Assert.Equal(E2ESettings.DEFAULT_HOLDER_DOCUMENT, defaults.HolderDocument);

        var overridden = Settings(new() { ["E2E__BaseUrl"] = "http://localhost:3000", ["E2E__CardNumber"] = "4444" });
        Assert.Equal("4444", overridden.CardNumber);
    }

    [Theory]
    [InlineData("05/2030", "0530")]
    [InlineData("05/30", "0530")]
    [InlineData("052030", "0530")]
    public void Settings_CardExpiry_IsConvertedToMmYy(string expiry, string expected)
    {
        var settings = Settings(new() { ["E2E__CardExpiry"] = expiry });

        Assert.Equal(expected, settings.CardExpiryMmYy);
    }

    [Fact]
    public void TestData_RunIdAndIdentities_FollowTheContract()
    {
        var data = new TestData("e2e.viralt.test", 15, new DateTime(2026, 12, 14, 10, 20, 30), "ab12");

        Assert.Equal("20261214102030-ab12", data.RunId);
        Assert.Equal("org-20261214102030-ab12@e2e.viralt.test", data.OrganizerEmail);
        Assert.Equal("e2e-20261214102030-ab12", data.ExpectedSlug);
        Assert.Equal(15, data.Participants.Count);
        Assert.Equal("p1-20261214102030-ab12@e2e.viralt.test", data.Participants[0].Email);
        Assert.Equal(15, data.Participants.Select(p => p.Email).Distinct().Count());
        Assert.Equal(15, data.Participants.Select(p => p.Name).Distinct().Count());
        Assert.Equal(1, data.Participants[1].ReferredBy);
        Assert.Single(data.Participants, p => p.ReferredBy != null);
    }

    [Fact]
    public void TestData_RandomRunId_MatchesPattern()
    {
        var data = new TestData("e2e.viralt.test");

        Assert.Matches("^[0-9]{14}-[a-z0-9]{4}$", data.RunId);
    }

    [Fact]
    public void TestData_Combinations_GiveVaryingScores()
    {
        var data = new TestData("e2e.viralt.test");

        var scores = data.Participants.Select(p => TestData.PointsOf(p.Tasks)).Distinct().Count();

        Assert.True(scores >= 5, $"only {scores} distinct scores");
    }

    [Fact]
    public void TestData_Logo_IsAValidPng()
    {
        var png = TestData.CreateLogoPng();

        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
        Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(png, 12, 4));
        Assert.Equal("IEND", System.Text.Encoding.ASCII.GetString(png, png.Length - 8, 4));
        Assert.InRange(png.Length, 60, 5 * 1024 * 1024);
    }

    [Fact]
    public void Masker_HidesSecretsAndCardLikeNumbers()
    {
        var masker = new SecretMasker(new[] { "s3cr3t-key", "Senha!123", "123", "12345678909" });

        var text = masker.Mask("key s3cr3t-key pwd Senha!123 card 4111 1111 1111 1111 other 5555555555554444 cpf 12345678909 cvv 123");

        Assert.DoesNotContain("s3cr3t-key", text);
        Assert.DoesNotContain("Senha!123", text);
        Assert.DoesNotContain("4111", text);
        Assert.DoesNotContain("5555555555554444", text);
        Assert.DoesNotContain("12345678909", text);
        Assert.DoesNotContain("cvv 123", text);
        Assert.Contains("***", text);
    }

    [Fact]
    public void Masker_KeepsRunIdDurationsAndShortSecretInsideOtherNumbers()
    {
        var masker = new SecretMasker(new[] { "123" }, allowed: new[] { "20261214102030-ab12" });

        var text = masker.Mask("run 20261214102030-ab12 took 1234 ms, campaign 4123");

        Assert.Equal("run 20261214102030-ab12 took 1234 ms, campaign 4123", text);
    }

    [Fact]
    public void Masker_KeepsE2EAddressesAndSlugsWhoseDigitsLookLikeACard()
    {
        const string runId = "20261215120252-67l4";
        var masker = new SecretMasker(new[] { "4111111111111111" }, allowed: new[] { runId });

        for (var i = 1; i <= 15; i++)
        {
            var line = $"ganhador p{i}-{runId}@e2e.viralt.test em /c/e2e-{runId}";
            Assert.Equal(line, masker.Mask(line));
        }
        Assert.Equal("cartão *** e (***)", masker.Mask("cartão 4111111111111111 e (5555555555554444)"));
    }

    [Fact]
    public async Task Report_FailureSkipsLaterSteps_AndWritesJsonAndMarkdown()
    {
        var root = Path.Combine(Path.GetTempPath(), "viralt-e2e-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var masker = new SecretMasker(new[] { "4111111111111111" });
            var report = new E2EReport("http://localhost:3000", "http://localhost:5000", "run-1", new[] { "a", "b", "c" }, masker, root);
            var lines = new List<string>();
            var runner = new StepRunner(report, lines.Add);

            await runner.RunAsync(1, () => Task.FromResult<string?>("ok"));
            await runner.RunAsync(2, () => throw new InvalidOperationException("cartão 4111111111111111 recusado"));
            await runner.RunAsync(3, () => Task.FromResult<string?>("never"));
            report.Finish();
            report.Save();

            Assert.Equal(new[] { "passed", "failed", "skipped" }, report.Steps.Select(s => s.Status));
            Assert.Equal(3, lines.Count);
            Assert.DoesNotContain("4111111111111111", report.Steps[1].Message);
            var json = await File.ReadAllTextAsync(Path.Combine(root, "run-1", "report.json"));
            using var doc = JsonDocument.Parse(json);
            Assert.Equal("failed", doc.RootElement.GetProperty("result").GetString());
            Assert.Equal(3, doc.RootElement.GetProperty("steps").GetArrayLength());
            Assert.DoesNotContain("4111111111111111", json);
            Assert.True(File.Exists(Path.Combine(root, "run-1", "report.md")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ResultsRoot_IsUnderTheProjectFolder()
    {
        var root = E2EReport.ResultsRoot();

        Assert.EndsWith(Path.Combine("TestResults", "e2e"), root);
        Assert.True(File.Exists(Path.Combine(root, "..", "..", "Viralt.E2ETests.csproj")));
    }
}
