using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Viralt.E2ETests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace Viralt.E2ETests.Pages;

/// <summary>
/// Public page <c>/c/{slug}</c> (CampaignPageView): join form (<c>…join-name</c>, <c>…join-email</c>,
/// "Participar agora") and the tasks as compact rows (<c>article</c> named by the task title). Link tasks
/// complete with the row's inline action; the others open an accordion body with their form.
/// </summary>
public sealed class PublicCampaignPage : PageBase
{
    public const string JOIN_BUTTON = "Participar agora";
    public const string WINNERS_TITLE = "Ganhadores";

    public PublicCampaignPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenAsync(string slug, string? refCode = null) =>
        GotoAsync(refCode == null ? $"/c/{slug}" : $"/c/{slug}?ref={Uri.EscapeDataString(refCode)}");

    private ILocator NameInput => Page.Locator("input[id$='join-name']").First;
    private ILocator EmailInput => Page.Locator("input[id$='join-email']").First;

    /// <summary>Registers and returns the public referral code (<c>referralLink</c> of <c>POST api/Public/register</c>, a bare code).</summary>
    public async Task<string?> JoinAsync(string name, string email)
    {
        await Expect(EmailInput).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        if (await NameInput.CountAsync() > 0) await NameInput.FillAsync(name);
        await EmailInput.FillAsync(email);
        var json = await RunAndReadJsonAsync("/api/Public/register",
            // Scoped to the join form: the hero/sticky bar also have a "Participar agora" that only focuses the form.
            () => EmailInput.Locator("xpath=ancestor::form[1]").GetByRole(AriaRole.Button, new() { Name = JOIN_BUTTON }).ClickAsync());
        EnsureSuccess(json, $"cadastro de {email}");
        return FindProperty(json, "referralLink")?.GetString();
    }

    private ILocator TaskRow(string title) => Page.GetByRole(AriaRole.Article, new() { Name = title }).First;

    /// <summary>Opens the accordion body of a task (no-op when it is already open or has no body).</summary>
    private static async Task ExpandAsync(ILocator row)
    {
        var toggle = row.Locator("button[aria-expanded]").First;
        if (await toggle.CountAsync() > 0 && await toggle.GetAttributeAsync("aria-expanded") != "true")
            await toggle.ClickAsync();
    }

    /// <summary>Visit page (type 1): the row's inline action opens the link in a new tab and completes the task.</summary>
    public async Task CompleteVisitAsync(string title)
    {
        var row = TaskRow(title);
        await Expect(row).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        var json = await RunAndReadJsonAsync("/api/Public/complete-entry",
            () => row.GetByRole(AriaRole.Button, new() { NameRegex = StartsWith("Visitar") }).Last.ClickAsync());
        EnsureSuccess(json, $"tarefa \"{title}\"");
    }

    /// <summary>Secret code (8) and question (7): the body holds a form "Responder: {título}" with "Enviar".</summary>
    public async Task CompleteAnswerAsync(string title, string answer)
    {
        var row = TaskRow(title);
        await Expect(row).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await ExpandAsync(row);
        var form = row.Locator("form").First;
        await Expect(form).ToBeVisibleAsync();
        await form.Locator("input:not([type='hidden']), textarea").First.FillAsync(answer);
        var json = await RunAndReadJsonAsync("/api/Public/complete-entry",
            () => form.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(@"^Enviar\b") }).ClickAsync());
        EnsureSuccess(json, $"tarefa \"{title}\"");
    }

    /// <summary>Instagram visit profile (52, honor system): "Abrir no Instagram" (new tab), then "Já fiz".</summary>
    public async Task CompleteInstagramAsync(string title)
    {
        var row = TaskRow(title);
        await Expect(row).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await ExpandAsync(row);
        await row.GetByRole(AriaRole.Link, new() { NameRegex = StartsWith("Abrir no Instagram") }).First.ClickAsync();
        var json = await RunAndReadJsonAsync("/api/Public/complete-entry",
            () => row.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(@"^Já fiz\b") }).ClickAsync());
        EnsureSuccess(json, $"tarefa \"{title}\"");
    }

    /// <summary>After the end: winners shown, no join form and no task action.</summary>
    public async Task ExpectEndedWithWinnersAsync()
    {
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WINNERS_TITLE, Exact = true }).First)
            .ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await Expect(Page.Locator("input[id$='join-email']")).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = JOIN_BUTTON })).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(@"^Já fiz\b") })).ToHaveCountAsync(0);
    }
}

/// <summary>Organizer screens of one campaign: detail, winners and participants.</summary>
public sealed class CampaignAdminPages : PageBase
{
    public CampaignAdminPages(IPage page, string baseUrl) : base(page, baseUrl) { }

    /// <summary>Number in the "Participantes" stat card of <c>/campaigns/:id</c> (reloads until it matches).</summary>
    public async Task ExpectParticipantCountAsync(long campaignId, int expected, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        string? last = null;
        while (true)
        {
            await GotoAsync($"/campaigns/{campaignId}");
            var value = Page.Locator("xpath=//dt[normalize-space()='Participantes']/following-sibling::dd[1]").First;
            try
            {
                await value.WaitForAsync(new() { Timeout = Ms(DefaultTimeout) });
                last = new string((await value.InnerTextAsync()).Where(char.IsDigit).ToArray());
                if (last == expected.ToString()) return;
            }
            catch (TimeoutException) { last = "(sem número)"; }
            if (DateTime.UtcNow > deadline)
                throw new InvalidOperationException($"o painel mostra {last} participantes; esperado {expected}");
            await Task.Delay(3_000);
        }
    }

    /// <summary>Draw on <c>/campaigns/:id/winners</c> with the default method; returns the drawn clientIds.</summary>
    public async Task<IReadOnlyList<long>> DrawWinnersAsync(long campaignId, int count)
    {
        await GotoAsync($"/campaigns/{campaignId}/winners");
        var countInput = Page.GetByLabel("Número de vencedores");
        await Expect(countInput).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await Expect(Page.GetByLabel("Método de seleção")).ToBeVisibleAsync();
        await countInput.FillAsync(count.ToString());
        var json = await RunAndReadJsonAsync($"/api/Campaign/draw/{campaignId}",
            () => Page.GetByRole(AriaRole.Button, new() { Name = "Sortear vencedores", Exact = true }).ClickAsync(),
            timeout: TimeSpan.FromSeconds(60));
        EnsureSuccess(json, "sorteio");
        await Expect(Page.GetByText($"Vencedores selecionados ({count})").First).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });

        var ids = new List<long>();
        var winners = FindProperty(json, "winners");
        if (winners is { ValueKind: JsonValueKind.Array } list)
            foreach (var winner in list.EnumerateArray())
                if (FindProperty(winner, "clientId") is { } id && id.TryGetInt64(out var clientId)) ids.Add(clientId);
        return ids;
    }

    /// <summary>E-mails of the rows marked "Vencedor" in <c>/campaigns/:id/participants</c>.</summary>
    public async Task<IReadOnlyList<string>> WinnerEmailsAsync(long campaignId)
    {
        await GotoAsync($"/campaigns/{campaignId}/participants");
        var rows = Page.Locator("table tbody tr");
        await Expect(rows.First).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        var winnerRows = rows.Filter(new() { HasText = "Vencedor" });
        var emails = new List<string>();
        foreach (var text in await winnerRows.AllInnerTextsAsync())
        {
            var match = System.Text.RegularExpressions.Regex.Match(text, @"[^\s@]+@[^\s@]+\.[^\s@]+");
            if (match.Success) emails.Add(match.Value);
        }
        return emails;
    }

    /// <summary>"Encerrar campanha" → inline confirmation "Encerrar" → badge "Encerrada".</summary>
    public async Task EndCampaignAsync(long campaignId)
    {
        await GotoAsync($"/campaigns/{campaignId}");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Encerrar campanha", Exact = true }).ClickAsync(new() { Timeout = Ms(DefaultTimeout) });
        var confirm = Page.GetByTestId("end-campaign-confirm");
        await Expect(confirm).ToBeVisibleAsync();
        var json = await RunAndReadJsonAsync($"/api/Campaign/end/{campaignId}",
            () => confirm.GetByRole(AriaRole.Button, new() { Name = "Encerrar", Exact = true }).ClickAsync());
        EnsureSuccess(json, "encerramento");
        await Expect(Page.GetByText("Encerrada", new() { Exact = true }).First).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
    }
}
