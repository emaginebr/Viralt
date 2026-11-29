using Viralt.GraphQL.Public;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.GraphQL.Public;

/// <summary>
/// SC-004 for the GraphQL public resolvers: <c>myEntries</c>, <c>myReferrals</c> and
/// <c>referralCount</c> accept only the secret token; the public referral code returns no data.
/// The resolver bodies are plain IQueryable filters, so they are executed against an in-memory context.
/// </summary>
public class PublicQueryTests : IDisposable
{
    private readonly ReferralFixture _db = new();
    private readonly PublicQuery _sut = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public void GetMyEntries_ShouldReturnEntriesOfA_WhenSecretTokenOfAIsUsed()
    {
        var entries = _sut.GetMyEntries(_db.Context, ReferralFixture.SecretTokenA).ToList();

        var entry = Assert.Single(entries);
        Assert.Equal(_db.CompletedEntryOfA.ClientEntryId, entry.ClientEntryId);
    }

    [Fact]
    public void GetMyEntries_ShouldReturnNothing_WhenReferralTokenOfAIsUsed()
    {
        var entries = _sut.GetMyEntries(_db.Context, ReferralFixture.ReferralTokenA).ToList();

        Assert.Empty(entries);
    }

    [Fact]
    public void GetMyReferralsAndCount_ShouldReturnNothing_WhenReferralTokenOfAIsUsed()
    {
        // Arrange: A has one referral
        _db.Context.Referrals.Add(new Viralt.Domain.Models.Referral
        {
            CampaignId = _db.CampaignX.CampaignId,
            ReferrerClientId = _db.ClientA.ClientId,
            ReferredClientId = _db.ClientC.ClientId,
            CreatedAt = new DateTime(2026, 11, 3),
            BonusEntriesAwarded = 1
        });
        _db.Context.SaveChanges();

        // Act / Assert
        Assert.Empty(_sut.GetMyReferrals(_db.Context, ReferralFixture.ReferralTokenA).ToList());
        Assert.Equal(0, _sut.GetReferralCount(_db.Context, ReferralFixture.ReferralTokenA));

        Assert.Single(_sut.GetMyReferrals(_db.Context, ReferralFixture.SecretTokenA).ToList());
        Assert.Equal(1, _sut.GetReferralCount(_db.Context, ReferralFixture.SecretTokenA));
    }
}
