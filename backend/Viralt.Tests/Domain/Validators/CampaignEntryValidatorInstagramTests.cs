using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;

namespace Viralt.Tests.Domain.Validators;

/// <summary>
/// T014 (feature 011, data-model §2, contracts/api.md §1) — Instagram rules of
/// <see cref="CampaignEntryValidator"/> for the seven actions: follow (2), visit profile (52), like
/// (53), comment (54), tag friends (55), share (56) and publish post (57). One case per row/column of
/// the validator table: target (profile or post), <c>entryLabel</c> (keyword / hashtags),
/// <c>minMentions</c> and <c>daily</c> (<c>requireVerification</c> is not validated: every Instagram
/// action is honor system and <c>CampaignEntryService</c> stores it false).
/// </summary>
public class CampaignEntryValidatorInstagramTests
{
    private const string Profile = "https://www.instagram.com/marca/";
    private const string Post = "https://www.instagram.com/p/C1a2B3c4D5e/";

    private readonly CampaignEntryValidator _sut = new();

    /// <summary>A valid entry of <paramref name="type"/>.</summary>
    private static CampaignEntryDefinitionInfo OfType(EntryActionType type, Action<CampaignEntryDefinitionInfo> change = null)
    {
        var dto = new CampaignEntryDefinitionInfo
        {
            CampaignId = 12,
            EntryType = (int)type,
            Title = "Tarefa de Instagram",
            Entries = 2,
            UnlockAfterPoints = 0
        };
        switch (type)
        {
            case EntryActionType.InstagramFollow:
            case EntryActionType.InstagramVisitProfile:
                dto.TargetUrl = Profile;
                break;
            case EntryActionType.InstagramLike:
            case EntryActionType.InstagramComment:
            case EntryActionType.InstagramShare:
                dto.TargetUrl = Post;
                break;
            case EntryActionType.InstagramTagFriends:
                dto.TargetUrl = Post;
                dto.MinMentions = 2;
                break;
            case EntryActionType.InstagramPublishPost:
                dto.EntryLabel = "#marca #promo";
                break;
        }
        change?.Invoke(dto);
        return dto;
    }

    private List<string> Errors(CampaignEntryDefinitionInfo dto) =>
        _sut.Validate(dto).Errors.Select(e => e.ErrorMessage).ToList();

    private void AssertValid(CampaignEntryDefinitionInfo dto) => Assert.Empty(Errors(dto));

    private void AssertOnly(CampaignEntryDefinitionInfo dto, string message) =>
        Assert.Equal(new[] { message }, Errors(dto).Distinct());

    public static IEnumerable<object[]> InstagramTypes() => new[]
    {
        new object[] { EntryActionType.InstagramFollow },
        new object[] { EntryActionType.InstagramVisitProfile },
        new object[] { EntryActionType.InstagramLike },
        new object[] { EntryActionType.InstagramComment },
        new object[] { EntryActionType.InstagramTagFriends },
        new object[] { EntryActionType.InstagramShare },
        new object[] { EntryActionType.InstagramPublishPost }
    };

    // ---------- type sets (data-model §1) ----------

    [Fact]
    public void Sets_ShouldMatchDataModel()
    {
        Assert.Equal(
            new[] { 2, 52, 53, 54, 55, 56, 57 },
            EntryActionTypes.InstagramTypes.Select(t => (int)t).OrderBy(t => t));
        Assert.DoesNotContain(EntryActionType.InstagramFollow, EntryActionTypes.LinkTypes);
        Assert.Equal(35, EntryActionTypes.LinkTypes.Count);
        Assert.Equal(55, EntryActionTypes.Enabled.Count);
        foreach (var type in new[] { 52, 53, 54, 55, 56, 57 })
            Assert.True(EntryActionTypes.IsEnabled(type));
        Assert.False(EntryActionTypes.IsEnabled((int)EntryActionType.ShopifyPurchase));
        Assert.False(EntryActionTypes.IsEnabled((int)EntryActionType.WooCommercePurchase));

        foreach (var type in new[] { EntryActionType.InstagramFollow, EntryActionType.InstagramLike, EntryActionType.InstagramComment, EntryActionType.InstagramTagFriends })
            Assert.True(EntryActionTypes.IsOnceOnly((int)type));
        foreach (var type in new[] { EntryActionType.InstagramVisitProfile, EntryActionType.InstagramShare, EntryActionType.InstagramPublishPost })
            Assert.False(EntryActionTypes.IsOnceOnly((int)type));
    }

    // ---------- valid defaults ----------

    [Theory]
    [MemberData(nameof(InstagramTypes))]
    public void Validate_ShouldPass_WhenInstagramEntryHasItsRequiredData(EntryActionType type)
    {
        AssertValid(OfType(type));
    }

    [Theory]
    [MemberData(nameof(InstagramTypes))]
    public void Validate_ShouldAllowMandatory_ForInstagramActions(EntryActionType type)
    {
        // The refer-a-friend restriction (never mandatory) does not apply to Instagram.
        AssertValid(OfType(type, d => d.Mandatory = true));
    }

    // ---------- daily (FR-002, FR-003, SC-001) ----------

    [Theory]
    [InlineData(EntryActionType.InstagramFollow)]
    [InlineData(EntryActionType.InstagramLike)]
    [InlineData(EntryActionType.InstagramComment)]
    [InlineData(EntryActionType.InstagramTagFriends)]
    public void Validate_ShouldRefuseDaily_WhenActionIsOnceOnly(EntryActionType type)
    {
        var errors = Errors(OfType(type, d => d.Daily = true));

        Assert.Equal(new[] { CampaignEntryValidator.INSTAGRAM_DAILY_NOT_ALLOWED }, errors);
        Assert.Contains("só pode ser feita uma vez", errors[0], StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramVisitProfile)]
    [InlineData(EntryActionType.InstagramShare)]
    [InlineData(EntryActionType.InstagramPublishPost)]
    public void Validate_ShouldAllowDaily_WhenActionMayRepeat(EntryActionType type)
    {
        AssertValid(OfType(type, d => d.Daily = true));
    }

    // ---------- profile target (2, 52, optional 57) ----------

    [Theory]
    [InlineData(EntryActionType.InstagramFollow, null)]
    [InlineData(EntryActionType.InstagramFollow, "https://facebook.com/marca")]
    [InlineData(EntryActionType.InstagramFollow, Post)]
    [InlineData(EntryActionType.InstagramFollow, "marca.")]
    [InlineData(EntryActionType.InstagramVisitProfile, null)]
    [InlineData(EntryActionType.InstagramVisitProfile, "https://www.instagram.com/explore/")]
    [InlineData(EntryActionType.InstagramVisitProfile, "https://exemplo.com/marca")]
    public void Validate_ShouldRefuseProfile_WhenTargetIsNotAnInstagramProfile(EntryActionType type, string target)
    {
        var errors = Errors(OfType(type, d => d.TargetUrl = target));

        Assert.Equal(new[] { CampaignEntryValidator.INSTAGRAM_PROFILE_INVALID }, errors);
        Assert.Contains("perfil do Instagram", errors[0]);
    }

    [Theory]
    [InlineData("@Marca")]
    [InlineData("marca")]
    [InlineData("https://instagram.com/marca/?hl=pt")]
    public void Validate_ShouldAcceptProfileInAnySupportedForm(string target)
    {
        AssertValid(OfType(EntryActionType.InstagramFollow, d => d.TargetUrl = target));
        AssertValid(OfType(EntryActionType.InstagramVisitProfile, d => d.TargetUrl = target));
    }

    // ---------- post target (53–56) ----------

    [Theory]
    [InlineData(EntryActionType.InstagramLike, null)]
    [InlineData(EntryActionType.InstagramLike, Profile)]
    [InlineData(EntryActionType.InstagramComment, "@marca")]
    [InlineData(EntryActionType.InstagramComment, "https://www.tiktok.com/p/C1a2B3c4D5e/")]
    [InlineData(EntryActionType.InstagramTagFriends, "https://www.instagram.com/p/abc/")]
    [InlineData(EntryActionType.InstagramShare, "https://www.instagram.com/stories/marca/123456/")]
    public void Validate_ShouldRefusePost_WhenTargetIsNotAnInstagramPost(EntryActionType type, string target)
    {
        var errors = Errors(OfType(type, d => d.TargetUrl = target));

        Assert.Equal(new[] { CampaignEntryValidator.INSTAGRAM_POST_INVALID }, errors);
        Assert.Contains("publicação do Instagram", errors[0]);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramLike, "https://www.instagram.com/reel/Abc_12-xY/")]
    [InlineData(EntryActionType.InstagramComment, "https://www.instagram.com/marca/p/C1a2B3c4D5e/?igsh=1")]
    [InlineData(EntryActionType.InstagramShare, "instagram.com/p/C1a2B3c4D5e")]
    public void Validate_ShouldAcceptPostOrReel(EntryActionType type, string target)
    {
        AssertValid(OfType(type, d => d.TargetUrl = target));
    }

    // ---------- minMentions (55) ----------

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Validate_ShouldAcceptMinMentionsBetween1And5_WhenTagFriends(int value)
    {
        AssertValid(OfType(EntryActionType.InstagramTagFriends, d => d.MinMentions = value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public void Validate_ShouldRefuseMinMentions_WhenTagFriendsIsOutOf1To5(int? value)
    {
        AssertOnly(OfType(EntryActionType.InstagramTagFriends, d => d.MinMentions = value), CampaignEntryValidator.MIN_MENTIONS_RANGE);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramFollow)]
    [InlineData(EntryActionType.InstagramVisitProfile)]
    [InlineData(EntryActionType.InstagramLike)]
    [InlineData(EntryActionType.InstagramComment)]
    [InlineData(EntryActionType.InstagramShare)]
    [InlineData(EntryActionType.InstagramPublishPost)]
    [InlineData(EntryActionType.VisitPage)]
    public void Validate_ShouldRefuseMinMentions_WhenTypeIsNotTagFriends(EntryActionType type)
    {
        var dto = OfType(type, d => d.MinMentions = 2);
        if (type == EntryActionType.VisitPage)
            dto.TargetUrl = "https://exemplo.com";

        Assert.Contains(CampaignEntryValidator.MIN_MENTIONS_RANGE, Errors(dto));
    }

    // ---------- keyword (54) ----------

    [Theory]
    [InlineData(null)]
    [InlineData("eu quero")]
    public void Validate_ShouldAcceptOptionalKeyword_WhenComment(string keyword)
    {
        AssertValid(OfType(EntryActionType.InstagramComment, d => d.EntryLabel = keyword));
    }

    [Fact]
    public void Validate_ShouldAcceptKeywordOf100AndRefuse101_WhenComment()
    {
        AssertValid(OfType(EntryActionType.InstagramComment, d => d.EntryLabel = new string('k', 100)));
        AssertOnly(OfType(EntryActionType.InstagramComment, d => d.EntryLabel = new string('k', 101)), CampaignEntryValidator.INSTAGRAM_KEYWORD_TOO_LONG);
    }

    // ---------- publish post (57) ----------

    [Fact]
    public void Validate_ShouldRefusePublishPost_WithoutHashtagNorProfile()
    {
        var errors = Errors(OfType(EntryActionType.InstagramPublishPost, d => { d.EntryLabel = null; d.TargetUrl = null; }));

        Assert.Equal(new[] { CampaignEntryValidator.INSTAGRAM_PUBLISH_TARGET_REQUIRED }, errors);
        Assert.Contains("hashtag ou um perfil", errors[0]);
    }

    [Fact]
    public void Validate_ShouldAcceptPublishPost_WithProfileOnly()
    {
        AssertValid(OfType(EntryActionType.InstagramPublishPost, d => { d.EntryLabel = null; d.TargetUrl = "@marca"; }));
    }

    [Fact]
    public void Validate_ShouldAcceptPublishPost_WithHashtagsAndProfile()
    {
        AssertValid(OfType(EntryActionType.InstagramPublishPost, d => d.TargetUrl = Profile));
    }

    [Theory]
    [InlineData("marca")]
    [InlineData("#marca promo")]
    [InlineData("#marca-promo")]
    [InlineData("#")]
    public void Validate_ShouldRefuseInvalidHashtags_WhenPublishPost(string hashtags)
    {
        var errors = Errors(OfType(EntryActionType.InstagramPublishPost, d => d.EntryLabel = hashtags));

        Assert.Equal(new[] { CampaignEntryValidator.INSTAGRAM_HASHTAGS_INVALID }, errors);
        Assert.Contains("hashtags inválidas", errors[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_ShouldRefuseHashtagsAbove100Characters_WhenPublishPost()
    {
        AssertValid(OfType(EntryActionType.InstagramPublishPost, d => d.EntryLabel = "#" + new string('a', 99)));
        AssertOnly(OfType(EntryActionType.InstagramPublishPost, d => d.EntryLabel = "#" + new string('a', 100)), CampaignEntryValidator.INSTAGRAM_HASHTAGS_INVALID);
    }

    [Fact]
    public void Validate_ShouldRefuseInvalidOptionalProfile_WhenPublishPost()
    {
        AssertOnly(OfType(EntryActionType.InstagramPublishPost, d => d.TargetUrl = "https://facebook.com/marca"), CampaignEntryValidator.INSTAGRAM_PROFILE_INVALID);
    }

    // ---------- requireVerification (not validated: the service stores it false) ----------

    [Theory]
    [MemberData(nameof(InstagramTypes))]
    public void Validate_ShouldIgnoreRequireVerification_ForInstagramActions(EntryActionType type)
    {
        AssertValid(OfType(type, d => d.RequireVerification = false));
        AssertValid(OfType(type, d => d.RequireVerification = true));
    }
}
