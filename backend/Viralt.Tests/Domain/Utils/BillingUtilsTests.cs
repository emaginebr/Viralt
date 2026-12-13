using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Viralt.Domain.Services;
using Viralt.Domain.Utils;
using Viralt.Domain.Validators;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;

namespace Viralt.Tests.Domain.Utils;

/// <summary>
/// T024 (feature 017) — <see cref="SecretProtector"/> (AES-GCM round-trip and tampering), <see cref="CpfCnpj"/>,
/// <see cref="PlanPeriod"/> (30-day period, proportional credit) and the card validators.
/// </summary>
public class BillingUtilsTests
{
    private static SecretProtector Protector(string key = null) => new(Options.Create(new SecuritySettings
    {
        SecretEncryptionKey = key ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretProtector.KEY_BYTES))
    }));

    // ------------------------------------------------------------------ SecretProtector

    [Fact]
    public void SecretProtector_RoundTrip_ShouldReturnTheOriginal_WithADifferentCipherEachTime()
    {
        var sut = Protector();

        var a = sut.Protect("card-token-abc");
        var b = sut.Protect("card-token-abc");

        Assert.True(sut.IsConfigured);
        Assert.NotEqual(a, b);
        Assert.DoesNotContain("card-token-abc", a);
        Assert.Equal("card-token-abc", sut.Unprotect(a));
        Assert.Equal("card-token-abc", sut.Unprotect(b));
    }

    [Theory]
    [InlineData(0)]    // nonce
    [InlineData(12)]   // tag
    [InlineData(-1)]   // cipher text
    public void SecretProtector_Tampered_ShouldAnswerNull(int index)
    {
        var sut = Protector();
        var bytes = Convert.FromBase64String(sut.Protect("card-token-abc"));
        bytes[index < 0 ? bytes.Length + index : index] ^= 0x01;

        Assert.Null(sut.Unprotect(Convert.ToBase64String(bytes)));
    }

    [Fact]
    public void SecretProtector_OtherKeyOrGarbage_ShouldAnswerNull()
    {
        var cipher = Protector().Protect("card-token-abc");

        Assert.Null(Protector().Unprotect(cipher));
        Assert.Null(Protector().Unprotect("not-base64-@@"));
        Assert.Null(Protector().Unprotect(Convert.ToBase64String(new byte[5])));
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA==")] // 16 bytes
    public void SecretProtector_WithoutAValidKey_ShouldNotBeConfigured(string key)
    {
        Assert.False(Protector(key).IsConfigured);
    }

    // ------------------------------------------------------------------ CPF / CNPJ

    [Theory]
    [InlineData("529.982.247-25", true)]
    [InlineData("52998224725", true)]
    [InlineData("11.222.333/0001-81", true)]
    [InlineData("11222333000181", true)]
    [InlineData("529.982.247-24", false)]
    [InlineData("111.111.111-11", false)]
    [InlineData("11.222.333/0001-80", false)]
    [InlineData("00000000000000", false)]
    [InlineData("1234567890", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void CpfCnpj_IsValid(string value, bool expected)
    {
        Assert.Equal(expected, CpfCnpj.IsValid(value));
    }

    [Fact]
    public void CpfCnpj_Mask_ShouldHideTheEdges()
    {
        Assert.Equal("***.982.247-**", CpfCnpj.Mask("52998224725"));
        Assert.Equal("**.222.333/0001-**", CpfCnpj.Mask("11222333000181"));
        Assert.Null(CpfCnpj.Mask(null));
        Assert.Equal("52998224725", CpfCnpj.Digits("529.982.247-25"));
    }

    // ------------------------------------------------------------------ PlanPeriod

    [Fact]
    public void PlanPeriod_Compute_ShouldEndAtTheEndOfTheLocalDayThirtyDaysLater()
    {
        // 2026-12-10 15:00 UTC = 12:00 in São Paulo.
        var result = PlanPeriod.Compute(new DateTime(2026, 12, 10, 15, 0, 0), null, 30);

        Assert.Equal(new DateOnly(2027, 1, 9), result.DueDate);
        Assert.Equal(new DateTime(2027, 1, 10, 2, 59, 59), result.End); // 23:59:59 -03:00
    }

    [Fact]
    public void PlanPeriod_Compute_PaidOnTime_ShouldChainFromThePreviousEnd_AndLatePaymentStartsToday()
    {
        var previousEnd = new DateTime(2026, 12, 20, 2, 59, 59);

        var onTime = PlanPeriod.Compute(new DateTime(2026, 12, 18, 12, 0, 0), previousEnd, 30);
        var late = PlanPeriod.Compute(new DateTime(2026, 12, 25, 12, 0, 0), previousEnd, 30);

        Assert.Equal(previousEnd, onTime.Start);
        Assert.Equal(new DateOnly(2027, 1, 18), onTime.DueDate);
        Assert.Equal(new DateTime(2026, 12, 25, 12, 0, 0), late.Start);
    }

    [Theory]
    [InlineData(49.90, 14, 30, 23.28)]
    [InlineData(49.90, 29, 30, 48.23)]
    [InlineData(49.90, 0, 30, 0)]
    [InlineData(0, 10, 30, 0)]
    public void PlanPeriod_ProrationCredit_ShouldTruncateToCents(decimal paid, int days, int period, decimal expected)
    {
        Assert.Equal(expected, PlanPeriod.ProrationCredit(paid, days, period));
    }

    [Fact]
    public void PlanPeriod_RemainingDays_ShouldNotCountTodayNorTheLastDay_AndBeClamped()
    {
        var now = new DateTime(2026, 12, 10, 15, 0, 0);

        Assert.Equal(14, PlanPeriod.RemainingDays(now, now.AddDays(15), 30));
        Assert.Equal(0, PlanPeriod.RemainingDays(now, now.AddDays(-3), 30));
        Assert.Equal(29, PlanPeriod.RemainingDays(now, now.AddDays(90), 30));
        Assert.Equal(0, PlanPeriod.RemainingDays(now, null, 30));
    }

    // ------------------------------------------------------------------ validators

    [Theory]
    [InlineData("4111 1111 1111 1111", true)]
    [InlineData("4111111111111112", false)]
    [InlineData("1234", false)]
    public void PaymentRules_Luhn(string number, bool expected)
    {
        Assert.Equal(expected, PaymentRules.IsLuhn(number));
    }

    [Fact]
    public void SubscribeValidator_Card_ShouldRefuseAMissingHolderAndAnInvalidCcv()
    {
        var input = new SubscribeInfo
        {
            PlanKey = PlanCatalog.BASIC,
            Payment = new PaymentInfo
            {
                Method = PaymentMethods.CREDIT_CARD,
                CreditCard = new PaymentCreditCardInfo
                {
                    HolderName = "MARIA", Number = "4111111111111111", ExpiryMonth = "12", ExpiryYear = "2030", Ccv = "1"
                }
            }
        };

        var result = new SubscribeInfoValidator().Validate(input);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage == PaymentRules.MSG_HOLDER_REQUIRED);
        Assert.Contains(result.Errors, e => e.ErrorMessage == PaymentRules.MSG_CARD_CCV);
        Assert.All(result.Errors, e => Assert.DoesNotContain("4111", e.ErrorMessage));
    }
}
