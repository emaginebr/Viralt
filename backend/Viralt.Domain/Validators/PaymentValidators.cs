using FluentValidation;
using Viralt.Domain.Utils;
using Viralt.DTO.Billing;

namespace Viralt.Domain.Validators;

/// <summary>
/// Shared rules of the card and payer data (feature 017, skill <c>pagamento-asaas</c>
/// references/api-e-erros.md "PaymentInfo"). The messages never repeat the value sent.
/// </summary>
public static class PaymentRules
{
    public const string MSG_METHOD = "Forma de pagamento inválida.";
    public const string MSG_CARD_REQUIRED = "Informe os dados do cartão.";
    public const string MSG_HOLDER_REQUIRED = "Informe os dados do titular do cartão.";
    public const string MSG_CARD_NAME = "Informe o nome impresso no cartão.";
    public const string MSG_CARD_NUMBER = "Número do cartão inválido.";
    public const string MSG_CARD_EXPIRY = "Validade do cartão inválida ou vencida.";
    public const string MSG_CARD_CCV = "Código de segurança inválido.";
    public const string MSG_HOLDER_NAME = "Informe o nome do titular.";
    public const string MSG_HOLDER_EMAIL = "E-mail do titular inválido.";
    public const string MSG_CPF_CNPJ = "CPF ou CNPJ inválido.";
    public const string MSG_POSTAL_CODE = "CEP inválido.";
    public const string MSG_ADDRESS_NUMBER = "Informe o número do endereço.";
    public const string MSG_PHONE = "Telefone inválido.";
    public const string MSG_SAVE_CARD = "O cartão salvo só vale no pagamento com cartão de crédito.";
    public const string MSG_USE_SAVED_CARD = "Para usar o cartão salvo, não envie os dados de outro cartão.";
    public const string MSG_CARD_ONLY_CREDIT = "Os dados de cartão só valem no pagamento com cartão de crédito.";
    public const string MSG_PLAN = "Plano inválido.";
    public const string MSG_PROFILE_NAME = "Informe o nome do pagador.";

    public static bool IsLuhn(string number)
    {
        var digits = CpfCnpj.Digits(number);
        if (digits.Length < 13 || digits.Length > 19)
            return false;
        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (doubleIt)
            {
                d *= 2;
                if (d > 9)
                    d -= 9;
            }
            sum += d;
            doubleIt = !doubleIt;
        }
        return sum % 10 == 0;
    }

    /// <summary>Month 1–12 and year (2 or 4 digits) not before the current month.</summary>
    public static bool IsValidExpiry(string month, string year, DateTime nowUtc)
    {
        if (!int.TryParse(month, out var m) || m < 1 || m > 12)
            return false;
        if (!int.TryParse(year, out var y))
            return false;
        if (year.Trim().Length == 2)
            y += 2000;
        if (y < 2000 || y > nowUtc.Year + 30)
            return false;
        return y > nowUtc.Year || (y == nowUtc.Year && m >= nowUtc.Month);
    }

    public static bool IsValidCcv(string ccv)
    {
        var value = (ccv ?? string.Empty).Trim();
        return value.Length is 3 or 4 && value.All(char.IsDigit);
    }

    public static bool IsValidPostalCode(string value) => CpfCnpj.Digits(value).Length == 8;

    public static bool IsValidPhone(string value) => CpfCnpj.Digits(value).Length is 10 or 11;

    public static bool IsValidEmail(string value) =>
        !string.IsNullOrWhiteSpace(value) && EmailValidator.IsValidEmail(value.Trim());
}

/// <summary>Card typed in the checkout or in the card change of the subscription.</summary>
public class PaymentCreditCardValidator : AbstractValidator<PaymentCreditCardInfo>
{
    public PaymentCreditCardValidator(TimeProvider timeProvider = null)
    {
        var clock = timeProvider ?? TimeProvider.System;
        RuleFor(x => x.HolderName).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 100)
            .WithMessage(PaymentRules.MSG_CARD_NAME);
        RuleFor(x => x.Number).Must(PaymentRules.IsLuhn).WithMessage(PaymentRules.MSG_CARD_NUMBER);
        RuleFor(x => x).Must(x => PaymentRules.IsValidExpiry(x.ExpiryMonth, x.ExpiryYear, clock.GetUtcNow().UtcDateTime))
            .WithName("expiry").WithMessage(PaymentRules.MSG_CARD_EXPIRY);
        RuleFor(x => x.Ccv).Must(PaymentRules.IsValidCcv).WithMessage(PaymentRules.MSG_CARD_CCV);
    }
}

/// <summary>Card holder (payer data sent to the provider with the card).</summary>
public class PaymentCardHolderValidator : AbstractValidator<PaymentCardHolderInfo>
{
    public PaymentCardHolderValidator()
    {
        RuleFor(x => x.Name).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 100)
            .WithMessage(PaymentRules.MSG_HOLDER_NAME);
        RuleFor(x => x.Email).Must(PaymentRules.IsValidEmail).WithMessage(PaymentRules.MSG_HOLDER_EMAIL);
        RuleFor(x => x.CpfCnpj).Must(CpfCnpj.IsValid).WithMessage(PaymentRules.MSG_CPF_CNPJ);
        RuleFor(x => x.PostalCode).Must(PaymentRules.IsValidPostalCode).WithMessage(PaymentRules.MSG_POSTAL_CODE);
        RuleFor(x => x.AddressNumber).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 20)
            .WithMessage(PaymentRules.MSG_ADDRESS_NUMBER);
        RuleFor(x => x.Phone).Must(PaymentRules.IsValidPhone).WithMessage(PaymentRules.MSG_PHONE);
    }
}

/// <summary><c>payment</c> of the checkout (method, open card or saved card).</summary>
public class PaymentInfoValidator : AbstractValidator<PaymentInfo>
{
    public PaymentInfoValidator(TimeProvider timeProvider = null)
    {
        RuleFor(x => x.Method).Must(m => m != null && PaymentMethods.All.Contains(m))
            .WithMessage(PaymentRules.MSG_METHOD);

        When(x => x.Method == PaymentMethods.CREDIT_CARD && !x.UseSavedCard, () =>
        {
            RuleFor(x => x.CreditCard).NotNull().WithMessage(PaymentRules.MSG_CARD_REQUIRED)
                .SetValidator(new PaymentCreditCardValidator(timeProvider));
            RuleFor(x => x.CreditCardHolder).NotNull().WithMessage(PaymentRules.MSG_HOLDER_REQUIRED)
                .SetValidator(new PaymentCardHolderValidator());
        });

        When(x => x.Method != PaymentMethods.CREDIT_CARD, () =>
        {
            RuleFor(x => x.SaveCard).Equal(false).WithMessage(PaymentRules.MSG_SAVE_CARD);
            RuleFor(x => x.UseSavedCard).Equal(false).WithMessage(PaymentRules.MSG_SAVE_CARD);
            RuleFor(x => x).Must(x => x.CreditCard == null && x.CreditCardHolder == null)
                .WithName("creditCard").WithMessage(PaymentRules.MSG_CARD_ONLY_CREDIT);
        });

        When(x => x.Method == PaymentMethods.CREDIT_CARD && x.UseSavedCard, () =>
        {
            RuleFor(x => x).Must(x => x.CreditCard == null && x.CreditCardHolder == null && !x.SaveCard)
                .WithName("useSavedCard").WithMessage(PaymentRules.MSG_USE_SAVED_CARD);
        });
    }
}

/// <summary>Body of <c>POST api/Billing/subscription</c>.</summary>
public class SubscribeInfoValidator : AbstractValidator<SubscribeInfo>
{
    public SubscribeInfoValidator(TimeProvider timeProvider = null)
    {
        RuleFor(x => x.PlanKey).Must(k => PlanCatalog.Find(k) != null).WithMessage(PaymentRules.MSG_PLAN);
        RuleFor(x => x.Payment).NotNull().WithMessage(PaymentRules.MSG_METHOD)
            .SetValidator(new PaymentInfoValidator(timeProvider));
    }
}

/// <summary>Body of <c>PUT api/Billing/subscription/card</c>: a new card, or the saved card.</summary>
public class UpdateSubscriptionCardValidator : AbstractValidator<UpdateSubscriptionCardInfo>
{
    public UpdateSubscriptionCardValidator(TimeProvider timeProvider = null)
    {
        When(x => !x.UseSavedCard, () =>
        {
            RuleFor(x => x.CreditCard).NotNull().WithMessage(PaymentRules.MSG_CARD_REQUIRED)
                .SetValidator(new PaymentCreditCardValidator(timeProvider));
            RuleFor(x => x.CreditCardHolder).NotNull().WithMessage(PaymentRules.MSG_HOLDER_REQUIRED)
                .SetValidator(new PaymentCardHolderValidator());
        });
        When(x => x.UseSavedCard, () =>
        {
            RuleFor(x => x).Must(x => x.CreditCard == null && x.CreditCardHolder == null && !x.SaveCard)
                .WithName("useSavedCard").WithMessage(PaymentRules.MSG_USE_SAVED_CARD);
        });
    }
}

/// <summary>Body of <c>PUT api/Billing/profile</c>: payer name and CPF/CNPJ (check digits).</summary>
public class BillingProfileValidator : AbstractValidator<BillingProfileInfo>
{
    public BillingProfileValidator()
    {
        RuleFor(x => x.Name).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 200)
            .WithMessage(PaymentRules.MSG_PROFILE_NAME);
        RuleFor(x => x.CpfCnpj).Must(CpfCnpj.IsValid).WithMessage(PaymentRules.MSG_CPF_CNPJ);
    }
}
