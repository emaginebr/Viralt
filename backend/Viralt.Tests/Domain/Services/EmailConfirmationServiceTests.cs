using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Email;
using Viralt.GraphQL.Public;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T015 (feature 010, US1, research R5/R7, contracts/api.md §2) — <see cref="EmailConfirmationService"/>
/// for the participant and the confirm-e-mail entry (50): 32-byte code with only its SHA-256 stored,
/// 24 h validity, expired/used/tampered links, a new request invalidates the previous one, the entry
/// credited once, a closed campaign confirms without points, 1 request per minute, no e-mail / already
/// confirmed, <c>complete-entry</c> of the type 50, GraphQL <c>myParticipant</c> and send failures
/// (<c>SEND_FAILED</c>, nothing secret in the log). Real services over <see cref="EmailFixture"/>.
/// </summary>
public class EmailConfirmationServiceTests : IDisposable
{
    private const string Email = "ana@example.com";

    private readonly EmailFixture _f = new();
    private readonly Campaign _campaign;
    private readonly Client _client;

    public EmailConfirmationServiceTests()
    {
        _campaign = _f.NewCampaign(title: "Kit Verão");
        _client = _f.NewClient(_campaign, Email, name: "Ana");
    }

    public void Dispose() => _f.Dispose();

    private async Task<string> SendAndGetCode(Client client = null)
    {
        var result = await _f.Confirmation.SendParticipantConfirmationAsync((client ?? _client).Token);
        Assert.True(result.Sucesso, result.Code);
        return _f.LastCode();
    }

    private static byte[] FromBase64Url(string code)
    {
        var base64 = code.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '='));
    }

    // ---------- token ----------

    [Fact]
    public async Task SendParticipantConfirmation_ShouldStoreOnlyTheHashOfA32ByteCodeValidFor24Hours()
    {
        var result = await _f.Confirmation.SendParticipantConfirmationAsync(_client.Token);

        Assert.True(result.Sucesso);
        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, EmailFixture.TemplateOf(mail));
        Assert.Equal(Email, Assert.Single(mail.To).Email);
        var code = EmailFixture.CodeOf(mail);
        Assert.Equal(32, FromBase64Url(code).Length);
        Assert.Contains($"{EmailFixture.BaseUrl}/c/{_campaign.Slug}/confirm-email?code={code}", mail.Html);

        var token = Assert.Single(_f.Context.EmailConfirmationTokens);
        Assert.Equal((int)EmailConfirmationPurpose.Participant, token.Purpose);
        Assert.Equal(_client.ClientId, token.ClientId);
        Assert.Null(token.UserId);
        Assert.Equal(Email, token.Email);
        Assert.Equal(EmailConfirmationService.HashCode(code), token.TokenHash);
        Assert.Equal(64, token.TokenHash.Length);
        Assert.NotEqual(code, token.TokenHash);
        Assert.DoesNotContain(code, token.TokenHash);
        Assert.Equal(_f.Clock.NowUnspecified, token.CreatedAt);
        Assert.Equal(TimeSpan.FromHours(24), token.ExpiresAt - token.CreatedAt);
        Assert.Null(token.UsedAt);
    }

    [Fact]
    public void GenerateCode_ShouldBeRandomBase64Url()
    {
        var codes = Enumerable.Range(0, 50).Select(_ => EmailConfirmationService.GenerateCode()).ToList();

        Assert.Equal(50, codes.Distinct().Count());
        Assert.All(codes, c =>
        {
            Assert.Matches("^[A-Za-z0-9_-]{43}$", c);
            Assert.Equal(32, FromBase64Url(c).Length);
        });
    }

    [Fact]
    public async Task ConfirmParticipantEmail_ShouldVerifyTheParticipant_WhenLinkIsValid()
    {
        var code = await SendAndGetCode();
        _f.Clock.Advance(TimeSpan.FromHours(23).Add(TimeSpan.FromMinutes(59)));

        var result = await _f.Confirmation.ConfirmParticipantEmailAsync(code);

        Assert.True(result.Sucesso);
        Assert.Equal(_campaign.Slug, result.CampaignSlug);
        Assert.Equal(0, result.EntriesEarned);
        Assert.Null(result.Code);
        _f.Reload(_client);
        Assert.True(_client.EmailVerified);
        Assert.Equal(_f.Clock.NowUnspecified, _client.EmailVerifiedAt);
        Assert.NotNull(Assert.Single(_f.Context.EmailConfirmationTokens).UsedAt);
    }

    [Theory]
    [InlineData(24 * 60)]
    [InlineData(24 * 60 + 1)]
    [InlineData(3 * 24 * 60)]
    public async Task ConfirmParticipantEmail_ShouldRefuseExpired_WhenLinkIsOlderThan24Hours(int minutes)
    {
        var code = await SendAndGetCode();
        _f.Clock.Advance(TimeSpan.FromMinutes(minutes));

        var result = await _f.Confirmation.ConfirmParticipantEmailAsync(code);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.CONFIRMATION_LINK_EXPIRED, result.Code);
        Assert.Equal(_campaign.Slug, result.CampaignSlug); // the page offers a new link
        Assert.False(_f.Reload(_client).EmailVerified);
    }

    [Fact]
    public async Task ConfirmParticipantEmail_ShouldRefuseUsed_WhenLinkIsOpenedTwice()
    {
        var code = await SendAndGetCode();
        Assert.True((await _f.Confirmation.ConfirmParticipantEmailAsync(code)).Sucesso);

        var second = await _f.Confirmation.ConfirmParticipantEmailAsync(code);

        Assert.False(second.Sucesso);
        Assert.Equal(EntryCompletionCodes.CONFIRMATION_LINK_USED, second.Code);
        Assert.Equal(_campaign.Slug, second.CampaignSlug);
    }

    [Theory]
    [InlineData("tampered")]
    [InlineData("unknown")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task ConfirmParticipantEmail_ShouldRefuseInvalid_WhenCodeIsTamperedUnknownOrBlank(string scenario)
    {
        var code = await SendAndGetCode();
        var sent = scenario switch
        {
            "tampered" => code[..^1] + (code[^1] == 'A' ? 'B' : 'A'),
            "unknown" => EmailConfirmationService.GenerateCode(),
            _ => scenario
        };

        var result = await _f.Confirmation.ConfirmParticipantEmailAsync(sent);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, result.Code);
        Assert.Null(result.CampaignSlug);
        Assert.False(_f.Reload(_client).EmailVerified);
        Assert.Null(Assert.Single(_f.Context.EmailConfirmationTokens).UsedAt); // the real link still works
    }

    [Fact]
    public async Task ConfirmParticipantEmail_ShouldRefuseInvalid_WhenCodeBelongsToAnOrganizerAccount()
    {
        var code = await _f.Confirmation.CreateTokenAsync(EmailConfirmationPurpose.Account, 7, "org@example.com");

        var result = await _f.Confirmation.ConfirmParticipantEmailAsync(code);

        Assert.Equal(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, result.Code);
    }

    [Fact]
    public async Task ConfirmParticipantEmail_ShouldRefuseInvalid_WhenParticipantEmailChangedAfterTheLink()
    {
        var code = await SendAndGetCode();
        _client.Email = "outro@example.com";
        _f.Context.SaveChanges();

        var result = await _f.Confirmation.ConfirmParticipantEmailAsync(code);

        Assert.Equal(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, result.Code);
        Assert.False(_f.Reload(_client).EmailVerified);
    }

    [Fact]
    public async Task SendParticipantConfirmation_ShouldInvalidatePreviousLink_WhenANewOneIsRequested()
    {
        var first = await SendAndGetCode();
        _f.Clock.Advance(TimeSpan.FromSeconds(61));
        var second = await SendAndGetCode();

        var oldResult = await _f.Confirmation.ConfirmParticipantEmailAsync(first);
        var newResult = await _f.Confirmation.ConfirmParticipantEmailAsync(second);

        Assert.NotEqual(first, second);
        Assert.Equal(EntryCompletionCodes.CONFIRMATION_LINK_USED, oldResult.Code);
        Assert.True(newResult.Sucesso);
        Assert.Equal(2, _f.Context.EmailConfirmationTokens.Count());
    }

    // ---------- confirm-e-mail entry (50) ----------

    [Fact]
    public async Task ConfirmParticipantEmail_ShouldCreditConfirmEmailEntryOnce()
    {
        var entry = _f.AddEntry(_campaign, EntryActionType.ConfirmEmail, entries: 4);
        _client.TotalEntries = 2;
        _f.Context.SaveChanges();
        var code = await SendAndGetCode();

        var result = await _f.Confirmation.ConfirmParticipantEmailAsync(code);

        Assert.True(result.Sucesso);
        Assert.Equal(4, result.EntriesEarned);
        Assert.Equal(6, result.TotalEntries);
        Assert.Single(_f.RowsOf(_client, entry));
        Assert.Equal(6, _f.Reload(_client).TotalEntries);

        // A second valid token (e.g. created before the change) confirms again without new points.
        var again = await _f.Confirmation.CreateTokenAsync(EmailConfirmationPurpose.Participant, _client.ClientId, Email);
        var secondResult = await _f.Confirmation.ConfirmParticipantEmailAsync(again);
        var completeAgain = _f.Completion.Complete(_client.Token, entry.EntryId, null);

        Assert.True(secondResult.Sucesso);
        Assert.Equal(0, secondResult.EntriesEarned);
        Assert.Equal(6, secondResult.TotalEntries);
        Assert.Equal(EntryCompletionCodes.ALREADY_COMPLETED, completeAgain.Code);
        Assert.Single(_f.RowsOf(_client, entry));
        Assert.Equal(6, _f.Reload(_client).TotalEntries);
    }

    [Fact]
    public async Task ConfirmParticipantEmail_ShouldConfirmWithoutPoints_WhenCampaignIsClosed()
    {
        var entry = _f.AddEntry(_campaign, EntryActionType.ConfirmEmail, entries: 4);
        var code = await SendAndGetCode();
        _campaign.EndTime = _f.Clock.NowUnspecified.AddMinutes(1);
        _f.Context.SaveChanges();
        _f.Clock.Advance(TimeSpan.FromMinutes(5));

        var result = await _f.Confirmation.ConfirmParticipantEmailAsync(code);

        Assert.True(result.Sucesso);
        Assert.Equal(0, result.EntriesEarned);
        Assert.True(_f.Reload(_client).EmailVerified);
        Assert.Empty(_f.RowsOf(_client, entry));
    }

    [Fact]
    public async Task CompleteEntry_ShouldCreditConfirmEmail_WhenParticipantIsAlreadyConfirmed()
    {
        // Entry added after the participant confirmed: complete-entry credits it directly.
        Assert.True((await _f.Confirmation.ConfirmParticipantEmailAsync(await SendAndGetCode())).Sucesso);
        var entry = _f.AddEntry(_campaign, EntryActionType.ConfirmEmail, entries: 5);

        var result = _f.Completion.Complete(_client.Token, entry.EntryId, null);
        var again = _f.Completion.Complete(_client.Token, entry.EntryId, null);

        Assert.True(result.Sucesso);
        Assert.Equal(5, result.EntriesEarned);
        Assert.Equal(EntryCompletionCodes.ALREADY_COMPLETED, again.Code);
        Assert.Single(_f.RowsOf(_client, entry));
    }

    [Fact]
    public void CompleteEntry_ShouldRefuseConfirmEmail_WhenParticipantIsNotConfirmed()
    {
        var entry = _f.AddEntry(_campaign, EntryActionType.ConfirmEmail);

        var result = _f.Completion.Complete(_client.Token, entry.EntryId, null);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.EMAIL_NOT_CONFIRMED, result.Code);
        Assert.Empty(_f.RowsOf(_client, entry));
    }

    [Fact]
    public void CompleteEntry_ShouldRefuseConfirmEmailWithEmailRequired_WhenParticipantHasNoEmail()
    {
        var entry = _f.AddEntry(_campaign, EntryActionType.ConfirmEmail);
        var noEmail = _f.NewClient(_campaign, null);

        var result = _f.Completion.Complete(noEmail.Token, entry.EntryId, null);

        Assert.Equal(EntryCompletionCodes.EMAIL_REQUIRED, result.Code);
    }

    // ---------- send-confirmation refusals ----------

    [Fact]
    public async Task SendParticipantConfirmation_ShouldRefuseRateLimited_WhenAskedTwiceInAMinute()
    {
        await SendAndGetCode();
        _f.Clock.Advance(TimeSpan.FromSeconds(20));

        var second = await _f.Confirmation.SendParticipantConfirmationAsync(_client.Token);

        Assert.False(second.Sucesso);
        Assert.Equal(EntryCompletionCodes.CONFIRMATION_RATE_LIMITED, second.Code);
        Assert.Equal(40, second.RetryAfterSeconds);
        Assert.Single(_f.Sent);
        Assert.Single(_f.Context.EmailConfirmationTokens); // no new token, the first link still works

        _f.Clock.Advance(TimeSpan.FromSeconds(40));
        Assert.True((await _f.Confirmation.SendParticipantConfirmationAsync(_client.Token)).Sucesso);
        Assert.Equal(2, _f.Sent.Count);
    }

    [Fact]
    public async Task SendParticipantConfirmation_ShouldLimitEachParticipantSeparately()
    {
        var other = _f.NewClient(_campaign, "bia@example.com");
        await SendAndGetCode();

        var result = await _f.Confirmation.SendParticipantConfirmationAsync(other.Token);

        Assert.True(result.Sucesso);
    }

    [Fact]
    public async Task SendParticipantConfirmation_ShouldRefuseEmailRequired_WhenParticipantHasNoEmail()
    {
        var noEmail = _f.NewClient(_campaign, null);

        var result = await _f.Confirmation.SendParticipantConfirmationAsync(noEmail.Token);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.EMAIL_REQUIRED, result.Code);
        Assert.Empty(_f.Attempts);
        Assert.Empty(_f.Context.EmailConfirmationTokens);
    }

    [Fact]
    public async Task SendParticipantConfirmation_ShouldRefuseAlreadyConfirmed_WhenEmailIsVerified()
    {
        var verified = _f.NewClient(_campaign, "bia@example.com", verified: true);

        var result = await _f.Confirmation.SendParticipantConfirmationAsync(verified.Token);

        Assert.Equal(EntryCompletionCodes.EMAIL_ALREADY_CONFIRMED, result.Code);
        Assert.Empty(_f.Attempts);
    }

    [Theory]
    [InlineData("nao-existe")]
    [InlineData("")]
    [InlineData(null)]
    public async Task SendParticipantConfirmation_ShouldRefuseClientNotFound_WhenTokenIsUnknown(string token)
    {
        var result = await _f.Confirmation.SendParticipantConfirmationAsync(token);

        Assert.Equal(EntryCompletionCodes.CLIENT_NOT_FOUND, result.Code);
        Assert.Empty(_f.Attempts);
    }

    [Fact]
    public async Task SendParticipantConfirmation_ShouldRefuseClientNotFound_WhenPublicReferralCodeIsUsed()
    {
        var result = await _f.Confirmation.SendParticipantConfirmationAsync(_client.ReferralToken);

        Assert.Equal(EntryCompletionCodes.CLIENT_NOT_FOUND, result.Code);
    }

    [Fact]
    public async Task SendParticipantConfirmation_ShouldReturnSendFailedWithoutSecretsInTheLog_WhenProviderFails()
    {
        _f.FailWhen = _ => true;

        var result = await _f.Confirmation.SendParticipantConfirmationAsync(_client.Token);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.SEND_FAILED, result.Code);
        Assert.Empty(_f.Sent);
        var attempt = Assert.Single(_f.Attempts);
        var code = EmailFixture.CodeOf(attempt);

        var log = _f.NotificationLog.AllText + _f.ConfirmationLog.AllText;
        Assert.Contains(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, log);
        Assert.Contains(_client.ClientId.ToString(), log);
        Assert.DoesNotContain(code, log);
        Assert.DoesNotContain("confirm-email?code", log);
        Assert.DoesNotContain(_client.Token, log);
        Assert.DoesNotContain(attempt.Subject, log);
    }

    // ---------- GraphQL myParticipant ----------

    [Fact]
    public async Task MyParticipant_ShouldReportEmailVerified_BeforeAndAfterConfirmation()
    {
        var query = new PublicQuery();

        Assert.False(query.GetMyParticipant(_f.Context, _client.Token)!.EmailVerified);

        await _f.Confirmation.ConfirmParticipantEmailAsync(await SendAndGetCode());

        Assert.True(query.GetMyParticipant(_f.Context, _client.Token)!.EmailVerified);
    }

    [Theory]
    [InlineData("referral")]
    [InlineData("unknown")]
    [InlineData("")]
    [InlineData(null)]
    public void MyParticipant_ShouldReturnNull_WhenTokenIsNotTheSecretOne(string scenario)
    {
        var token = scenario switch
        {
            "referral" => _client.ReferralToken,
            "unknown" => "nao-existe",
            _ => scenario
        };

        Assert.Null(new PublicQuery().GetMyParticipant(_f.Context, token));
    }
}
