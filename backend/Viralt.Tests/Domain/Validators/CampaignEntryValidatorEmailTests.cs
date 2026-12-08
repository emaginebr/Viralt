using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;

namespace Viralt.Tests.Domain.Validators;

/// <summary>
/// T026 (feature 010, contracts/api.md §4) — <see cref="CampaignEntryValidator"/> for the e-mail
/// actions: confirm e-mail (50) and invite by e-mail (51) are enabled, never daily; 51 is never
/// mandatory and its <c>referralLimit</c> is null or 1–20; 50 may be mandatory.
/// </summary>
public class CampaignEntryValidatorEmailTests
{
    private readonly CampaignEntryValidator _sut = new();

    private static CampaignEntryDefinitionInfo OfType(EntryActionType type, Action<CampaignEntryDefinitionInfo> change = null)
    {
        var dto = new CampaignEntryDefinitionInfo
        {
            CampaignId = 12,
            EntryType = (int)type,
            Title = "Tarefa",
            Entries = 2,
            UnlockAfterPoints = 0
        };
        change?.Invoke(dto);
        return dto;
    }

    private List<string> Errors(CampaignEntryDefinitionInfo dto) =>
        _sut.Validate(dto).Errors.Select(e => e.ErrorMessage).ToList();

    [Theory]
    [InlineData(EntryActionType.ConfirmEmail, 50)]
    [InlineData(EntryActionType.EmailInvite, 51)]
    public void Types_ShouldBeEnabledAndOnceOnly(EntryActionType type, int value)
    {
        Assert.Equal(value, (int)type);
        Assert.True(EntryActionTypes.IsEnabled(value));
        Assert.True(EntryActionTypes.IsOnceOnly(value));
        // Feature 011: the Instagram actions 52–57 are enabled too (49 → 55).
        Assert.Equal(55, EntryActionTypes.Enabled.Count);
    }

    [Theory]
    [InlineData(EntryActionType.ConfirmEmail)]
    [InlineData(EntryActionType.EmailInvite)]
    public void Validate_ShouldPass_WhenEntryIsComplete(EntryActionType type)
    {
        Assert.Empty(Errors(OfType(type)));
    }

    [Theory]
    [InlineData(EntryActionType.ConfirmEmail)]
    [InlineData(EntryActionType.EmailInvite)]
    public void Validate_ShouldRefuseDaily(EntryActionType type)
    {
        Assert.Contains(CampaignEntryValidator.DAILY_NOT_ALLOWED, Errors(OfType(type, d => d.Daily = true)));
    }

    [Fact]
    public void Validate_ShouldAllowMandatory_ForConfirmEmail()
    {
        Assert.Empty(Errors(OfType(EntryActionType.ConfirmEmail, d => d.Mandatory = true)));
    }

    [Fact]
    public void Validate_ShouldRefuseMandatory_ForEmailInvite()
    {
        var errors = Errors(OfType(EntryActionType.EmailInvite, d => d.Mandatory = true));

        Assert.Equal(new[] { CampaignEntryValidator.INVITE_NOT_MANDATORY }, errors);
        Assert.Equal("mandatory: a ação de convite não pode ser obrigatória", CampaignEntryValidator.INVITE_NOT_MANDATORY);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(20, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(21, false)]
    public void Validate_ShouldAcceptInviteLimitBetween1And20(int? limit, bool valid)
    {
        var errors = Errors(OfType(EntryActionType.EmailInvite, d => d.ReferralLimit = limit));

        if (valid)
            Assert.Empty(errors);
        else
            Assert.Equal(new[] { CampaignEntryValidator.INVITE_LIMIT_RANGE }, errors);
        Assert.Equal("referralLimit: o limite de convites deve estar entre 1 e 20", CampaignEntryValidator.INVITE_LIMIT_RANGE);
    }
}
