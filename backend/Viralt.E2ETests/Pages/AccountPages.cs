using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Viralt.E2ETests.Pages;

/// <summary>
/// Organizer account screens: <c>/account/new-account</c> (UserPage, ids <c>user-*</c>), the confirmation
/// gate <c>/account/confirm-email</c> and <c>/account/login</c> (ids <c>login-*</c>).
/// Required labels carry a sr-only "(obrigatório)", so the fields are found by id.
/// </summary>
public sealed class AccountPages : PageBase
{
    public const string CONFIRM_GATE_TITLE = "Confirme seu e-mail para continuar";

    public AccountPages(IPage page, string baseUrl) : base(page, baseUrl) { }

    public async Task RegisterAsync(string name, string email, string password)
    {
        await GotoAsync("/account/new-account");
        await Page.Locator("#user-name").FillAsync(name);
        await Page.Locator("#user-email").FillAsync(email);
        await Page.Locator("#user-password").FillAsync(password);
        await Page.Locator("#user-confirm-password").FillAsync(password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Criar conta", Exact = true }).ClickAsync();
    }

    /// <summary>After the sign-up the unconfirmed account lands on the gate (RequireAuth → /account/confirm-email).</summary>
    public async Task WaitForConfirmationGateAsync()
    {
        await Page.WaitForURLAsync("**/account/confirm-email**", new() { Timeout = Ms(DefaultTimeout) });
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = CONFIRM_GATE_TITLE })).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
    }

    /// <summary>Drops the stored session (localStorage <c>viralt:auth</c>), so the next screen asks to sign in.</summary>
    public async Task SignOutLocallyAsync()
    {
        await Page.EvaluateAsync("() => localStorage.removeItem('viralt:auth')");
    }

    public async Task LoginAsync(string email, string password, string returnUrl = "/admin")
    {
        await GotoAsync($"/account/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        await Page.Locator("#login-email").FillAsync(email);
        await Page.Locator("#login-password").FillAsync(password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Entrar", Exact = true }).ClickAsync();
    }

    /// <summary>The panel <c>/admin</c> opens without the "confirme seu e-mail" gate.</summary>
    public async Task WaitForPanelAsync()
    {
        await Page.WaitForURLAsync(url => url.Contains("/admin", StringComparison.OrdinalIgnoreCase)
                                          && !url.Contains("confirm-email", StringComparison.OrdinalIgnoreCase),
            new() { Timeout = Ms(DefaultTimeout) });
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = Ms(DefaultTimeout) });
        if (Page.Url.Contains("confirm-email", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("o painel redirecionou para a confirmação de e-mail");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = CONFIRM_GATE_TITLE })).ToHaveCountAsync(0);
    }
}
