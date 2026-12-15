using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Viralt.E2ETests.Pages;

/// <summary>Card data used by the checkout (from E2E__* variables; never logged).</summary>
public sealed record CardData(string Number, string ExpiryMmYy, string Cvv, string Holder, string HolderDocument);

/// <summary>
/// Checkout wizard <c>/account/plan/checkout?plan=</c> (feature 018): steps <c>wizard-plan</c> →
/// <c>wizard-payer</c> → <c>wizard-method</c> → <c>wizard-payment</c> → <c>wizard-done</c>; "Continuar"/"Voltar".
/// The card form (CreditCardForm, idPrefix <c>checkout-card</c>) uses ids <c>checkout-card-*</c>; its expiry input keeps only 4 digits (MMYY).
/// </summary>
public sealed class CheckoutWizardPage : PageBase
{
    // Address/phone of the card holder: required by the form, fake but well-formed values for the sandbox.
    public const string TEST_POSTAL_CODE = "01310100";
    public const string TEST_ADDRESS_NUMBER = "100";
    public const string TEST_PHONE = "11987654321";

    public CheckoutWizardPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    private ILocator Step(string testId) => Page.GetByTestId(testId);

    private Task ContinueAsync(ILocator step) =>
        step.GetByRole(AriaRole.Button, new() { Name = "Continuar", Exact = true }).ClickAsync();

    public async Task PayWithCardAsync(string planKey, CardData card, TimeSpan doneTimeout)
    {
        await GotoAsync($"/account/plan/checkout?plan={planKey}");
        await Expect(Step("checkout-page-wizard")).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });

        var plan = Step("wizard-plan");
        await Expect(plan).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await ContinueAsync(plan);

        var payer = Step("wizard-payer");
        await Expect(payer).ToBeVisibleAsync();
        if (await payer.GetByTestId("payer-summary").CountAsync() == 0)
        {
            // No billing profile yet: PayerForm (saving moves forward).
            await payer.GetByLabel("Nome completo").FillAsync(card.Holder);
            await payer.GetByLabel("CPF ou CNPJ").FillAsync(card.HolderDocument);
        }
        await ContinueAsync(payer);

        var method = Step("wizard-method");
        await Expect(method).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await method.Locator("input[name='wizard-method'][value='credit_card']").CheckAsync(new() { Force = true });
        await ContinueAsync(method);

        var payment = Step("wizard-payment");
        await Expect(payment).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
        await payment.Locator("#checkout-card-number").FillAsync(card.Number);
        await payment.Locator("#checkout-card-holderName").FillAsync(card.Holder);
        await payment.Locator("#checkout-card-expiry").FillAsync(card.ExpiryMmYy);
        await payment.Locator("#checkout-card-ccv").FillAsync(card.Cvv);
        // The holder CPF/CNPJ shows only when the payer has none or the holder is someone else.
        var ownerDocument = payment.Locator("#checkout-card-ownerCpfCnpj");
        if (await ownerDocument.IsVisibleAsync()) await ownerDocument.FillAsync(card.HolderDocument);
        await payment.Locator("#checkout-card-postalCode").FillAsync(TEST_POSTAL_CODE);
        await payment.Locator("#checkout-card-addressNumber").FillAsync(TEST_ADDRESS_NUMBER);
        await payment.Locator("#checkout-card-phone").FillAsync(TEST_PHONE);
        await payment.GetByRole(AriaRole.Button, new() { NameRegex = StartsWith("Pagar") }).ClickAsync();

        await Expect(Step("wizard-done")).ToBeVisibleAsync(new() { Timeout = Ms(doneTimeout) });
    }
}

/// <summary><c>/account/plan</c>: plan hero (<c>#plan-hero-title</c>) and the payment history.</summary>
public sealed class AccountPlanPage : PageBase
{
    public AccountPlanPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public async Task ExpectPlanWithPaidChargeAsync(string planName)
    {
        await GotoAsync("/account/plan");
        await Expect(Page.Locator("#plan-hero-title")).ToContainTextAsync(planName, new() { Timeout = Ms(DefaultTimeout) });
        // History badge of a paid charge: billing.status.paid = "Paga".
        // The history renders a table (md+) and a phone list; the run uses a desktop viewport → the table.
        await Expect(Page.Locator("table").GetByText("Paga", new() { Exact = true }).First).ToBeVisibleAsync(new() { Timeout = Ms(DefaultTimeout) });
    }
}
