using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Viralt.E2ETests.Infrastructure;
using Viralt.E2ETests.Pages;
using Xunit.Abstractions;

namespace Viralt.E2ETests;

/// <summary>
/// Feature 020 (US1): the full organizer flow against a running environment, in 7 fixed steps
/// (contracts/e2e-runner.md): sign-up, Basic upgrade by card, brand, complete campaign, 15 participations,
/// draw and end. One <c>[Fact]</c> keeps the order (xUnit has none between tests); a failure marks the later
/// steps as skipped. Skipped without <c>E2E__BaseUrl</c>. The test data stays in the environment.
/// </summary>
[Trait("Category", "E2E")]
public sealed class FullFlowTests
{
    private static readonly string[] StepNames =
    {
        "cadastro", "upgrade", "marca", "campanha", "participações", "sorteio", "finalização",
    };

    private static readonly TimeSpan PaymentTimeout = TimeSpan.FromMinutes(2);
    private const string PLAN_KEY = "basic";
    private const string PLAN_NAME = "Basic";
    private const string ANSWER = "Azul";
    /// <summary>First step recorded in the trace: steps 1–2 type the password and the card (FR masking).</summary>
    private const int FIRST_TRACED_STEP = 3;

    private readonly ITestOutputHelper _output;

    public FullFlowTests(ITestOutputHelper output) => _output = output;

    [E2EFact]
    public async Task FullOrganizerFlow()
    {
        var settings = E2ESettings.FromEnvironment();
        var data = new TestData(settings.EmailDomain, settings.Participants);
        var masker = new SecretMasker(settings.Secrets().Append(data.OrganizerPassword), allowed: new[] { data.RunId });
        var report = new E2EReport(settings.BaseUrl, settings.ApiUrl, data.RunId, StepNames, masker);
        void Log(string line) => _output.WriteLine(masker.Mask(line));
        Log($"[e2e] runId {data.RunId} → {settings.BaseUrl} (api {settings.ApiUrl}); relatório em {report.Directory}");

        try
        {
            // Required variables and initial guard: nothing is created when they fail.
            var missing = settings.MissingRequired();
            if (missing.Count > 0)
                Abort(report, Log, $"variáveis ausentes: {string.Join(", ", missing)}");

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            var guard = await EnvironmentGuard.CheckAsync(http, settings.ApiUrl);
            if (!guard.Allowed) Abort(report, Log, guard.Error!);
            report.Environment = $"stage={guard.Stage}, payments={guard.Payments}";
            Log($"[e2e] guarda: {report.Environment}");

            await RunFlowAsync(settings, data, report, http, Log);
        }
        finally
        {
            report.Finish();
            report.Save();
            Log($"[e2e] resultado: {report.Result} — {report.PathFor("report.md")}");
        }

        var failed = report.Steps.FirstOrDefault(s => s.Status == StepStatus.FAILED);
        Assert.True(failed == null, failed == null ? null : $"etapa {failed.Number} ({failed.Name}) falhou: {failed.Message}");
    }

    private static void Abort(E2EReport report, Action<string> log, string message)
    {
        report.FailBeforeSteps(message);
        log($"[e2e] abortado antes da etapa 1: {report.Error}");
        throw new Xunit.Sdk.XunitException(report.Error);
    }

    private async Task RunFlowAsync(E2ESettings settings, TestData data, E2EReport report, HttpClient http, Action<string> log)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = settings.Headless });
        await using var organizer = await NewContextAsync(browser, settings, blockExternal: false);
        var page = await organizer.NewPageAsync();
        // Page captured when a step fails (the organizer's; participant pages capture themselves).
        IPage evidencePage = page;
        var tracing = false;

        var runner = new StepRunner(report, log);
        var logoPath = data.WriteLogoFile();
        PublishedCampaign? campaign = null;
        var drawnEmails = new List<string>();

        async Task OnFailure(StepResult step)
        {
            var screenshot = $"step-{step.Number}.png";
            // Steps 5 and 7 capture the participant/visitor page themselves (CaptureAsync) before it closes.
            if (!File.Exists(report.PathFor(screenshot)))
            {
                var options = new PageScreenshotOptions { Path = report.PathFor(screenshot), FullPage = true };
                // Steps 1–2 show password/card fields: masked in the capture.
                if (step.Number < FIRST_TRACED_STEP) options.Mask = new[] { evidencePage.Locator("input") };
                await evidencePage.ScreenshotAsync(options);
            }
            step.Screenshot = screenshot;
            if (tracing)
            {
                await organizer.Tracing.StopChunkAsync(new() { Path = report.PathFor("trace.zip") });
                step.Trace = "trace.zip";
                tracing = false;
            }
        }

        async Task OnFinished(StepResult step)
        {
            // One trace chunk per step from step 3 on; only the failed one is saved (OnFailure).
            if (tracing) { await organizer.Tracing.StopChunkAsync(); tracing = false; }
            if (step.Status == StepStatus.PASSED && step.Number + 1 >= FIRST_TRACED_STEP && step.Number < StepNames.Length)
            {
                if (step.Number + 1 == FIRST_TRACED_STEP)
                    await organizer.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true, Sources = false });
                else
                    await organizer.Tracing.StartChunkAsync();
                tracing = true;
            }
        }

        var account = new AccountPages(page, settings.BaseUrl);
        var testing = new TestingApiClient(http, settings.ApiUrl, settings.TestKey);
        var admin = new CampaignAdminPages(page, settings.BaseUrl);

        try
        {
            // 1. cadastro
            await runner.RunAsync(1, async () =>
            {
                await account.RegisterAsync(data.OrganizerName, data.OrganizerEmail, data.OrganizerPassword);
                await account.WaitForConfirmationGateAsync();
                await testing.ConfirmEmailAsync(data.OrganizerEmail);
                await account.SignOutLocallyAsync();
                await account.LoginAsync(data.OrganizerEmail, data.OrganizerPassword);
                await account.WaitForPanelAsync();
                return $"conta {data.OrganizerEmail} confirmada e logada";
            }, OnFailure, OnFinished);

            // 2. upgrade
            await runner.RunAsync(2, async () =>
            {
                var card = new CardData(settings.CardNumber, settings.CardExpiryMmYy, settings.CardCvv, settings.CardHolder, settings.HolderDocument);
                await new CheckoutWizardPage(page, settings.BaseUrl).PayWithCardAsync(PLAN_KEY, card, PaymentTimeout);
                await new AccountPlanPage(page, settings.BaseUrl).ExpectPlanWithPaidChargeAsync(PLAN_NAME);
                return $"plano {PLAN_NAME} ativo, cobrança paga";
            }, OnFailure, OnFinished);

            // 3. marca
            await runner.RunAsync(3, async () =>
            {
                await new BrandFormPage(page, settings.BaseUrl).CreateAsync(data.BrandName, logoPath, data.BrandWebsite, data.InstagramProfileUrl);
                return $"marca \"{data.BrandName}\" criada";
            }, OnFailure, OnFinished);

            // 4. campanha
            await runner.RunAsync(4, async () =>
            {
                var tasks = new[]
                {
                    new BuilderTask("Visitar página", "Visite nosso site", data.VisitTaskTitle, TestData.VISIT_POINTS),
                    new BuilderTask("Código secreto", "Digite o código secreto", data.CodeTaskTitle, TestData.CODE_POINTS, Code: data.SecretCode),
                    new BuilderTask("Pergunta bônus", "Responda à pergunta bônus", data.QuestionTaskTitle, TestData.QUESTION_POINTS, Question: data.Question),
                    new BuilderTask("Visitar perfil", "Visite nosso perfil no Instagram", data.InstagramTaskTitle, TestData.INSTAGRAM_POINTS),
                };
                campaign = await new CampaignBuilderPage(page, settings.BaseUrl).CreateAndPublishAsync(data, tasks);
                var note = campaign.Slug == data.ExpectedSlug ? string.Empty : $" (slug esperado {data.ExpectedSlug})";
                return $"campanha {campaign.CampaignId} publicada em /c/{campaign.Slug}{note}";
            }, OnFailure, OnFinished);

            // 5. participações
            await runner.RunAsync(5, async () =>
            {
                string? referralOfFirst = null;
                foreach (var participant in data.Participants)
                {
                    await using var context = await NewContextAsync(browser, settings, blockExternal: true);
                    var participantPage = await context.NewPageAsync();
                    var publicPage = new PublicCampaignPage(participantPage, settings.BaseUrl);

                    var refCode = participant.ReferredBy == 1 ? referralOfFirst : null;
                    if (participant.ReferredBy == 1 && refCode == null)
                        throw new InvalidOperationException("o cadastro do participante 1 não devolveu o código de indicação");
                    try
                    {
                        await publicPage.OpenAsync(campaign!.Slug, refCode);
                        await Delay(settings);
                        var referral = await publicPage.JoinAsync(participant.Name, participant.Email);
                        if (participant.Number == 1) referralOfFirst = referral;

                        if (participant.Tasks.HasFlag(E2ETask.VisitPage)) { await Delay(settings); await publicPage.CompleteVisitAsync(data.VisitTaskTitle); }
                        if (participant.Tasks.HasFlag(E2ETask.SecretCode)) { await Delay(settings); await publicPage.CompleteAnswerAsync(data.CodeTaskTitle, data.SecretCode); }
                        if (participant.Tasks.HasFlag(E2ETask.Question)) { await Delay(settings); await publicPage.CompleteAnswerAsync(data.QuestionTaskTitle, ANSWER); }
                        if (participant.Tasks.HasFlag(E2ETask.InstagramVisit)) { await Delay(settings); await publicPage.CompleteInstagramAsync(data.InstagramTaskTitle); }
                    }
                    catch (Exception ex)
                    {
                        // The participant context is disposed when the step ends: capture it now.
                        await CaptureAsync(participantPage, report, 5);
                        throw new InvalidOperationException($"participante {participant.Number}: {ex.Message}", ex);
                    }

                    log($"[e2e]   participante {participant.Number}/{data.Participants.Count}: {TestData.PointsOf(participant.Tasks)} pts{(refCode != null ? " (indicado pelo 1)" : "")}");
                }
                await admin.ExpectParticipantCountAsync(campaign!.CampaignId, data.Participants.Count, TimeSpan.FromSeconds(60));
                return $"{data.Participants.Count} participantes no painel";
            }, OnFailure, OnFinished);

            // 6. sorteio
            await runner.RunAsync(6, async () =>
            {
                await admin.DrawWinnersAsync(campaign!.CampaignId, TestData.PRIZE_QUANTITY);
                var emails = await admin.WinnerEmailsAsync(campaign.CampaignId);
                drawnEmails.AddRange(emails);
                var runEmails = data.Participants.Select(p => p.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (emails.Count != TestData.PRIZE_QUANTITY)
                    throw new InvalidOperationException($"{emails.Count} ganhadores na lista de participantes; esperado {TestData.PRIZE_QUANTITY}");
                var foreign = emails.Where(e => !runEmails.Contains(e)).ToList();
                if (foreign.Count > 0)
                    throw new InvalidOperationException($"ganhadores fora da execução: {string.Join(", ", foreign)}");
                return $"ganhadores: {string.Join(", ", emails)}";
            }, OnFailure, OnFinished);

            // 7. finalização
            await runner.RunAsync(7, async () =>
            {
                await admin.EndCampaignAsync(campaign!.CampaignId);
                await using var context = await NewContextAsync(browser, settings, blockExternal: true);
                var visitor = await context.NewPageAsync();
                var publicPage = new PublicCampaignPage(visitor, settings.BaseUrl);
                try
                {
                    await publicPage.OpenAsync(campaign.Slug);
                    await publicPage.ExpectEndedWithWinnersAsync();
                }
                catch
                {
                    await CaptureAsync(visitor, report, 7);
                    throw;
                }
                return "campanha encerrada; página pública com ganhadores e sem cadastro";
            }, OnFailure, OnFinished);
        }
        finally
        {
            if (tracing) { try { await organizer.Tracing.StopChunkAsync(); } catch { /* ignore */ } }
            try { File.Delete(logoPath); } catch { /* temp file */ }
        }
    }

    /// <summary>Screenshot <c>step-{n}.png</c> of a page that will be closed before <c>OnFailure</c> runs.</summary>
    private static async Task CaptureAsync(IPage target, E2EReport report, int step)
    {
        try { await target.ScreenshotAsync(new PageScreenshotOptions { Path = report.PathFor($"step-{step}.png"), FullPage = true }); }
        catch { /* the step message still explains the failure */ }
    }

    /// <summary>Hosts opened by the tasks: Instagram (52) and the brand site (type 1, <c>example.com</c>).</summary>
    private static readonly Regex BlockedHosts =
        new(@"^https?://([a-z0-9-]+\.)*(instagram\.com|cdninstagram\.com|example\.com)(:\d+)?(/|$)", RegexOptions.IgnoreCase);

    private static Task Delay(E2ESettings settings) =>
        settings.ActionDelayMs > 0 ? Task.Delay(settings.ActionDelayMs) : Task.CompletedTask;

    /// <summary>
    /// Isolated context with the UI forced to pt (i18next reads <c>localStorage.i18nextLng</c>). Participant
    /// contexts abort requests to Instagram and the brand site and close the tabs the tasks open.
    /// </summary>
    private static async Task<IBrowserContext> NewContextAsync(IBrowser browser, E2ESettings settings, bool blockExternal)
    {
        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            Locale = "pt-BR",
            ViewportSize = new ViewportSize { Width = 1366, Height = 900 },
            BaseURL = settings.BaseUrl,
        });
        context.SetDefaultTimeout((float)PageBase.DefaultTimeout.TotalMilliseconds);
        await context.AddInitScriptAsync("try { localStorage.setItem('i18nextLng', 'pt'); } catch (e) {}");

        if (blockExternal)
        {
            // Denylist (not an allowlist, so the frontend's own API host always passes): the hosts the
            // tasks open — Instagram and the brand site — are never loaded by the 15 participants.
            await context.RouteAsync(BlockedHosts, route => route.AbortAsync());
            context.Page += (_, popup) =>
            {
                // The first page is the participant's; the others are the tabs opened by link/Instagram tasks.
                if (context.Pages.Count > 1) _ = popup.CloseAsync();
            };
        }
        return context;
    }
}
