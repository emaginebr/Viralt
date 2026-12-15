using System.Globalization;
using System.Text.Json;
using Microsoft.Playwright;
using Viralt.E2ETests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Viralt.E2ETests.Pages;

/// <summary>A task created in the builder.</summary>
public sealed record BuilderTask(string ActionName, string DefaultLabel, string Title, int Points, string? Question = null, string? Code = null);

/// <summary>Campaign created and published by the builder.</summary>
public sealed record PublishedCampaign(long CampaignId, string Slug);

/// <summary>
/// Campaign builder <c>/campaigns/new</c> (7 steps). Every locator is scoped to the step card
/// <c>section[aria-labelledby='step-{id}-title']</c>, because the live preview repeats task and prize texts.
/// "Próximo: {passo}" moves forward; "Publicar campanha" opens a confirmation dialog with the same button.
/// </summary>
public sealed class CampaignBuilderPage : PageBase
{
    public CampaignBuilderPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    private ILocator Section(string stepId) => Page.Locator($"section[aria-labelledby='step-{stepId}-title']");

    public async Task<PublishedCampaign> CreateAndPublishAsync(TestData data, IReadOnlyList<BuilderTask> tasks)
    {
        await GotoAsync("/campaigns/new");

        // 1. Informações básicas (the only brand of the account is selected automatically).
        var basic = Section("basic");
        await Expect(basic).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await Expect(basic.GetByText(data.BrandName).First).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await basic.GetByLabel("Título").First.FillAsync(data.CampaignTitle);
        await basic.GetByLabel("Descrição").First.FillAsync($"Campanha criada pelo teste E2E {data.RunId}.");
        var now = DateTime.Now;
        await basic.GetByLabel("Início").FillAsync(now.AddDays(-1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture));
        await basic.GetByLabel("Término").FillAsync(now.AddDays(7).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture));
        await basic.GetByLabel("Fuso horário").SelectOptionAsync("America/Sao_Paulo");
        var winners = basic.GetByLabel("Número de vencedores");
        if (await winners.CountAsync() > 0) await winners.First.FillAsync(TestData.PRIZE_QUANTITY.ToString(CultureInfo.InvariantCulture));

        // 2. Como pontuar.
        await GoToStepAsync("entries");
        foreach (var task in tasks) await AddTaskAsync(task);

        // 3. Prêmios: one prize with quantity 2.
        await GoToStepAsync("prizes");
        var prizes = Section("prizes");
        await prizes.GetByRole(AriaRole.Button, new() { Name = "Adicionar prêmio" }).First.ClickAsync();
        await prizes.GetByLabel("Título").Last.FillAsync(data.PrizeTitle);
        await prizes.GetByLabel("Quantidade").Last.FillAsync(TestData.PRIZE_QUANTITY.ToString(CultureInfo.InvariantCulture));

        // 4–6. Login, Aparência, Configurações: defaults (optional steps), only walked through.
        await GoToStepAsync("login");
        await GoToStepAsync("appearance");
        await GoToStepAsync("settings");

        // 7. Revisar e publicar.
        await GoToStepAsync("review");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Publicar campanha", Exact = true }).First.ClickAsync();
        // ConfirmModal is a Radix AlertDialog (role="alertdialog").
        var dialog = Page.GetByRole(AriaRole.Alertdialog);
        await Expect(dialog).ToBeVisibleAsync();

        JsonElement inserted = default;
        var insertTask = Page.WaitForResponseAsync(
            r => r.Url.Contains("/api/Campaign/insert", StringComparison.OrdinalIgnoreCase) && r.Request.Method == "POST",
            new() { Timeout = 60_000 });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Publicar campanha", Exact = true }).ClickAsync();
        var response = await insertTask;
        var body = await response.TextAsync();
        if (!response.Ok) throw new InvalidOperationException($"insert da campanha → HTTP {response.Status}: {Truncate(body)}");
        using (var doc = JsonDocument.Parse(body)) inserted = doc.RootElement.Clone();
        EnsureSuccess(inserted, "insert da campanha");

        await Expect(Page.GetByText("Campanha publicada").First).ToBeVisibleAsync(new() { Timeout = 60_000 });

        var id = FindProperty(inserted, "campaignId")?.GetInt64()
                 ?? throw new InvalidOperationException("insert da campanha sem campaignId");
        var slug = FindProperty(inserted, "slug")?.GetString() ?? data.ExpectedSlug;
        return new PublishedCampaign(id, slug);
    }

    /// <summary>Clicks "Próximo: …" until the card of <paramref name="stepId"/> shows (order-agnostic).</summary>
    private async Task GoToStepAsync(string stepId)
    {
        var target = Section(stepId);
        for (var i = 0; i < 8 && !await target.IsVisibleAsync(); i++)
        {
            await Page.GetByRole(AriaRole.Button, new() { NameRegex = StartsWith("Próximo") }).First.ClickAsync();
            try { await target.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 3_000 }); }
            catch (TimeoutException) { /* another step in between: click again */ }
        }
        await Expect(target).ToBeVisibleAsync(new() { Timeout = 5_000 });
    }

    private async Task AddTaskAsync(BuilderTask task)
    {
        var entries = Section("entries");
        await entries.GetByRole(AriaRole.Button, new() { Name = "Adicionar método de pontuar" }).First.ClickAsync();

        var picker = Page.GetByRole(AriaRole.Dialog);
        await Expect(picker).ToBeVisibleAsync();
        await picker.GetByLabel("Buscar ação").FillAsync(task.ActionName);
        await picker.GetByRole(AriaRole.Button, new() { NameRegex = StartsWith(task.ActionName) }).First.ClickAsync();
        await Expect(picker).ToBeHiddenAsync();

        // The new task comes collapsed: "Editar “{rótulo padrão}”" opens its form.
        await entries.GetByRole(AriaRole.Button, new() { Name = $"Editar “{task.DefaultLabel}”", Exact = true }).Last.ClickAsync();
        var form = entries.Locator("div[id^='entry-'][id$='-form']");
        await Expect(form).ToHaveCountAsync(1);

        await form.Locator("input[id$='-title']").FillAsync(task.Title);
        await form.Locator("input[id$='-points']").FillAsync(task.Points.ToString(CultureInfo.InvariantCulture));
        if (task.Question != null) await form.Locator("input[id$='-label'], textarea[id$='-label']").First.FillAsync(task.Question);
        if (task.Code != null) await form.Locator("input[id$='-code']").FillAsync(task.Code);

        // Collapse ("Fechar “{rótulo}”"; the next task is added collapsed anyway).
        await entries.GetByRole(AriaRole.Button, new() { Name = $"Fechar “{task.Title}”", Exact = true }).ClickAsync();
        await Expect(form).ToHaveCountAsync(0);
    }
}
