using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Viralt.E2ETests.Pages;

/// <summary>
/// <c>/brands/new</c> (BrandFormPage): name <c>#brand-name</c>, logo by upload (ImageUpload, sr-only file input;
/// saving waits for "Enviada agora"), site <c>#brand-website</c>, Instagram via "Adicionar perfil" (menu) and
/// "Salvar marca", which goes back to <c>/brands</c>.
/// </summary>
public sealed class BrandFormPage : PageBase
{
    public BrandFormPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public async Task CreateAsync(string name, string logoPath, string website, string instagramUrl)
    {
        await GotoAsync("/brands/new");
        await Expect(Page.Locator("#brand-name")).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await Page.Locator("#brand-name").FillAsync(name);

        var identity = Page.Locator("section[aria-labelledby='brand-identity-title']");
        await identity.Locator("input[type='file']").First.SetInputFilesAsync(logoPath);
        await Expect(identity.GetByText("Enviada agora")).ToBeVisibleAsync(new() { Timeout = 60_000 });

        await Page.Locator("#brand-website").FillAsync(website);

        var profiles = Page.Locator("section[aria-labelledby='brand-profiles-title']");
        await profiles.GetByRole(AriaRole.Button, new() { Name = "Adicionar perfil" }).ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Instagram", Exact = true }).ClickAsync();
        var instagram = profiles.Locator("input[type='url']").Last;
        await instagram.FillAsync(instagramUrl);
        await instagram.BlurAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Salvar marca", Exact = true }).ClickAsync();
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath.TrimEnd('/').EndsWith("/brands", StringComparison.OrdinalIgnoreCase),
            new() { Timeout = Ms(DefaultTimeout) });
        await Expect(Page.GetByText(name).First).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
    }
}
