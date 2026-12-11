using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T011 (feature 014, research R2/R3/R4) — <see cref="BrandUrlRules"/>: every network of the R2 table
/// accepts the brand profile and content of the brand and refuses another account (networks whose
/// content link contains the profile), another host, and content of a network the brand has no profile
/// of; types without network accept the brand website (and its subdomains) or the prefix of an extra
/// link (99); Instagram follow/visit compare the profile itself (also from <c>@handle</c>); URLs are
/// compared normalized (case, <c>www.</c>/<c>m.</c>, trailing slash, query/fragment).
/// </summary>
public class BrandUrlRulesTests
{
    private const string Website = "https://www.marca.com.br";

    private static Brand BrandWith(params (BrandNetwork Network, string Url)[] profiles)
    {
        var brand = new Brand { BrandId = 1, UserId = 7, Name = "Marca", WebsiteUrl = Website };
        foreach (var (network, url) in profiles)
            brand.Profiles.Add(new BrandProfile { Network = (int)network, Url = url, Label = network == BrandNetwork.Link ? "Link" : null });
        return brand;
    }

    // ---------------------------------------------------------------- R2 table, one row per network

    /// <summary>
    /// (network, entry type, profile, content of the brand, content of another account — null when the
    /// content link does not contain the profile —, URL of another host).
    /// </summary>
    public static TheoryData<BrandNetwork, EntryActionType, string, string, string, string> Networks => new()
    {
        { BrandNetwork.Instagram, EntryActionType.InstagramLike, "https://www.instagram.com/marca/", "https://www.instagram.com/p/ABC123/", null, "https://www.facebook.com/p/ABC123/" },
        { BrandNetwork.Facebook, EntryActionType.Facebook, "https://www.facebook.com/marca", "https://www.facebook.com/watch/?v=123", null, "https://www.instagram.com/marca" },
        { BrandNetwork.X, EntryActionType.X, "https://x.com/marca", "https://x.com/marca/status/123", "https://x.com/outra/status/123", "https://bsky.app/marca/status/123" },
        { BrandNetwork.TikTok, EntryActionType.TikTok, "https://www.tiktok.com/@marca", "https://www.tiktok.com/@marca/video/123", "https://www.tiktok.com/@outra/video/123", "https://www.youtube.com/@marca/video/123" },
        { BrandNetwork.YouTube, EntryActionType.YouTube, "https://www.youtube.com/@marca", "https://youtu.be/abc123", null, "https://vimeo.com/abc123" },
        { BrandNetwork.LinkedIn, EntryActionType.LinkedIn, "https://www.linkedin.com/company/marca", "https://www.linkedin.com/posts/qualquer-123", null, "https://www.facebook.com/posts/qualquer-123" },
        { BrandNetwork.Threads, EntryActionType.Threads, "https://www.threads.net/@marca", "https://www.threads.net/@marca/post/abc", "https://www.threads.net/@outra/post/abc", "https://www.instagram.com/@marca/post/abc" },
        { BrandNetwork.Pinterest, EntryActionType.Pinterest, "https://br.pinterest.com/marca/", "https://pin.it/abc123", null, "https://www.etsy.com/pin/abc123" },
        { BrandNetwork.Twitch, EntryActionType.Twitch, "https://www.twitch.tv/marca", "https://www.twitch.tv/marca/videos", "https://www.twitch.tv/outra/videos", "https://kick.com/marca/videos" },
        { BrandNetwork.Telegram, EntryActionType.Telegram, "https://t.me/marca", "https://t.me/marca/42", "https://t.me/outra/42", "https://discord.gg/marca/42" },
        { BrandNetwork.Discord, EntryActionType.Discord, "https://discord.gg/marca", "https://discord.com/invite/xyz", null, "https://t.me/invite/xyz" },
        { BrandNetwork.Spotify, EntryActionType.Spotify, "https://open.spotify.com/artist/abc", "https://open.spotify.com/track/xyz", null, "https://soundcloud.com/track/xyz" },
        { BrandNetwork.SoundCloud, EntryActionType.SoundCloud, "https://soundcloud.com/marca", "https://soundcloud.com/marca/musica-nova", "https://soundcloud.com/outra/musica-nova", "https://marca.bandcamp.com/musica-nova" },
        { BrandNetwork.Bluesky, EntryActionType.Bluesky, "https://bsky.app/profile/marca.bsky.social", "https://bsky.app/profile/marca.bsky.social/post/3k", "https://bsky.app/profile/outra.bsky.social/post/3k", "https://x.com/profile/marca.bsky.social/post/3k" },
        { BrandNetwork.Kick, EntryActionType.Kick, "https://kick.com/marca", "https://kick.com/marca/videos/1", "https://kick.com/outra/videos/1", "https://www.twitch.tv/marca/videos/1" },
        { BrandNetwork.Reddit, EntryActionType.Reddit, "https://www.reddit.com/r/marca", "https://www.reddit.com/r/marca/comments/abc/titulo", "https://www.reddit.com/r/outra/comments/abc/titulo", "https://www.tumblr.com/r/marca/comments/abc" },
        { BrandNetwork.Snapchat, EntryActionType.Snapchat, "https://www.snapchat.com/add/marca", "https://www.snapchat.com/add/marca/story", "https://www.snapchat.com/add/outra/story", "https://www.tiktok.com/add/marca/story" },
        { BrandNetwork.Tumblr, EntryActionType.Tumblr, "https://www.tumblr.com/marca", "https://www.tumblr.com/marca/123/post", "https://www.tumblr.com/outra/123/post", "https://medium.com/marca/123/post" },
        { BrandNetwork.Medium, EntryActionType.Medium, "https://medium.com/@marca", "https://medium.com/@marca/artigo-123", "https://medium.com/@outra/artigo-123", "https://substack.com/@marca/artigo-123" },
        { BrandNetwork.Substack, EntryActionType.Substack, "https://marca.substack.com", "https://marca.substack.com/p/edicao-1", "https://outra.substack.com/p/edicao-1", "https://marca.medium.com/p/edicao-1" },
        { BrandNetwork.Patreon, EntryActionType.Patreon, "https://www.patreon.com/marca", "https://www.patreon.com/marca/posts", "https://www.patreon.com/outra/posts", "https://ko-fi.com/marca/posts" },
        { BrandNetwork.Vimeo, EntryActionType.Vimeo, "https://vimeo.com/marca", "https://vimeo.com/123456", null, "https://www.youtube.com/123456" },
        { BrandNetwork.Bandcamp, EntryActionType.Bandcamp, "https://marca.bandcamp.com", "https://marca.bandcamp.com/album/disco", "https://outra.bandcamp.com/album/disco", "https://marca.substack.com/album/disco" },
        { BrandNetwork.Steam, EntryActionType.Steam, "https://store.steampowered.com/developer/marca", "https://steamcommunity.com/app/123", null, "https://www.ebay.com/app/123" },
        { BrandNetwork.Etsy, EntryActionType.Etsy, "https://www.etsy.com/shop/Marca", "https://www.etsy.com/shop/marca/reviews", "https://www.etsy.com/shop/outra/reviews", "https://www.ebay.com/shop/marca/reviews" },
        { BrandNetwork.Ebay, EntryActionType.Ebay, "https://www.ebay.com/str/marca", "https://www.ebay.com/itm/123", null, "https://www.etsy.com/itm/123" },
        { BrandNetwork.Goodreads, EntryActionType.Goodreads, "https://www.goodreads.com/author/show/1.marca", "https://www.goodreads.com/book/show/99", null, "https://www.amazon.com/book/show/99" },
    };

    [Fact]
    public void NetworksData_ShouldCoverEveryNetworkOfTheCatalog()
    {
        var covered = Networks.Select(row => (BrandNetwork)row[0]).ToHashSet();

        var catalog = BrandNetworks.All.Select(n => (BrandNetwork)n.Network).Where(n => n != BrandNetwork.Link);

        Assert.All(catalog, network => Assert.Contains(network, covered));
    }

    [Theory]
    [MemberData(nameof(Networks))]
    public void BelongsToBrand_ShouldAcceptContentOfTheBrand_WhenBrandHasProfileOfTheNetwork(
        BrandNetwork network, EntryActionType type, string profile, string content, string otherAccount, string otherHost)
    {
        var brand = BrandWith((network, profile));

        Assert.True(BrandUrlRules.BelongsToBrand((int)type, content, brand));
    }

    [Theory]
    [MemberData(nameof(Networks))]
    public void BelongsToBrand_ShouldAcceptTheProfileItself_WhenContentLinkContainsProfile(
        BrandNetwork network, EntryActionType type, string profile, string content, string otherAccount, string otherHost)
    {
        var brand = BrandWith((network, profile));

        Assert.True(BrandUrlRules.BelongsToBrand((int)type, profile, brand));
    }

    [Theory]
    [MemberData(nameof(Networks))]
    public void BelongsToBrand_ShouldRefuseContentOfAnotherAccount_WhenContentLinkContainsProfile(
        BrandNetwork network, EntryActionType type, string profile, string content, string otherAccount, string otherHost)
    {
        if (otherAccount == null)
            return; // Network whose content link does not contain the profile: only the host is checked.

        var brand = BrandWith((network, profile));

        Assert.True(BrandNetworks.Get(network).ContentUrlHasProfile);
        Assert.False(BrandUrlRules.BelongsToBrand((int)type, otherAccount, brand));
    }

    [Theory]
    [MemberData(nameof(Networks))]
    public void BelongsToBrand_ShouldRefuseAnotherHost(
        BrandNetwork network, EntryActionType type, string profile, string content, string otherAccount, string otherHost)
    {
        var brand = BrandWith((network, profile));

        Assert.False(BrandUrlRules.BelongsToBrand((int)type, otherHost, brand));
    }

    [Theory]
    [MemberData(nameof(Networks))]
    public void BelongsToBrand_ShouldRefuseContent_WhenBrandHasNoProfileOfTheNetwork(
        BrandNetwork network, EntryActionType type, string profile, string content, string otherAccount, string otherHost)
    {
        // Brand with the website and an extra link only: no profile of the network of the entry.
        var brand = BrandWith((BrandNetwork.Link, "https://apps.apple.com/app/marca"));

        Assert.False(BrandUrlRules.BelongsToBrand((int)type, content, brand));
    }

    [Theory]
    [MemberData(nameof(Networks))]
    public void IsUrlOfNetwork_ShouldAcceptProfileAndContent_AndRefuseAnotherHost(
        BrandNetwork network, EntryActionType type, string profile, string content, string otherAccount, string otherHost)
    {
        Assert.True(BrandUrlRules.IsUrlOfNetwork(profile, network));
        Assert.True(BrandUrlRules.IsUrlOfNetwork(content, network));
        Assert.False(BrandUrlRules.IsUrlOfNetwork(otherHost, network));
    }

    [Theory]
    [MemberData(nameof(Networks))]
    public void NetworkForEntryType_ShouldMatchTheR2Table(
        BrandNetwork network, EntryActionType type, string profile, string content, string otherAccount, string otherHost)
    {
        Assert.Equal(network, BrandNetworks.NetworkForEntryType(type));
        Assert.Equal(otherAccount != null, BrandNetworks.Get(network).ContentUrlHasProfile);
    }

    // ---------------------------------------------------------------- prefix boundary and normalization

    [Theory]
    [InlineData("https://x.com/marcaoficial/status/1")]   // same start, another account
    [InlineData("https://x.com/marc/status/1")]
    [InlineData("https://x.com/")]
    public void BelongsToBrand_ShouldRefuse_WhenProfileIsNotAPathPrefix(string url)
    {
        var brand = BrandWith((BrandNetwork.X, "https://x.com/marca"));

        Assert.False(BrandUrlRules.BelongsToBrand((int)EntryActionType.X, url, brand));
    }

    [Theory]
    [InlineData("https://WWW.X.COM/Marca/status/1")]
    [InlineData("http://x.com/marca/status/1/")]
    [InlineData("https://m.x.com/marca/status/1?s=20#top")]
    [InlineData("https://www.x.com/marca")]
    [InlineData("  https://x.com/MARCA/  ")]
    public void BelongsToBrand_ShouldCompareNormalized(string url)
    {
        var brand = BrandWith((BrandNetwork.X, "https://www.x.com/Marca/"));

        Assert.True(BrandUrlRules.BelongsToBrand((int)EntryActionType.X, url, brand));
    }

    [Theory]
    [InlineData("https://WWW.X.com/Marca/", "x.com/marca")]
    [InlineData("https://m.facebook.com/marca?ref=1#x", "facebook.com/marca")]
    [InlineData("http://www.marca.com.br/", "marca.com.br")]
    [InlineData("https://marca.com.br/loja/", "marca.com.br/loja")]
    [InlineData("https://www.Marca.com.br/Loja/Item?x=1#frag", "marca.com.br/loja/item")]
    public void Normalize_ShouldLowerCaseAndStripPrefixesQueryAndTrailingSlash(string url, string expected)
    {
        Assert.Equal(expected, BrandUrlRules.Normalize(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("x.com/marca")]
    [InlineData("@marca")]
    [InlineData("ftp://x.com/marca")]
    [InlineData("javascript:alert(1)")]
    public void Normalize_ShouldReturnNull_WhenNotAnAbsoluteHttpUrl(string url)
    {
        Assert.Null(BrandUrlRules.Normalize(url));
        Assert.Null(BrandUrlRules.HostOf(url));
    }

    [Theory]
    [InlineData("https://mobile.twitter.com/marca", BrandNetwork.X, true)]
    [InlineData("https://twitter.com/marca", BrandNetwork.X, true)]
    [InlineData("https://notx.com/marca", BrandNetwork.X, false)]
    [InlineData("https://x.com.evil.io/marca", BrandNetwork.X, false)]
    [InlineData("https://qualquer.site/qualquer", BrandNetwork.Link, true)]
    [InlineData("marca.com", BrandNetwork.Link, false)]
    public void IsUrlOfNetwork_ShouldMatchDomainOrSubdomain(string url, BrandNetwork network, bool expected)
    {
        Assert.Equal(expected, BrandUrlRules.IsUrlOfNetwork(url, network));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nao-e-url")]
    public void BelongsToBrand_ShouldBeFalse_WhenUrlIsBlankOrInvalid(string url)
    {
        var brand = BrandWith((BrandNetwork.X, "https://x.com/marca"));

        Assert.False(BrandUrlRules.BelongsToBrand((int)EntryActionType.X, url, brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)EntryActionType.VisitPage, url, brand));
    }

    [Fact]
    public void BelongsToBrand_ShouldBeFalse_WhenBrandIsNull()
    {
        Assert.False(BrandUrlRules.BelongsToBrand((int)EntryActionType.VisitPage, Website, null));
    }

    [Theory]
    [InlineData(EntryActionType.AddToCalendar)]
    [InlineData(EntryActionType.SecretCode)]
    [InlineData(EntryActionType.ReferAFriend)]
    public void BelongsToBrand_ShouldBeFalse_ForTypesThatTakeNoUrl(EntryActionType type)
    {
        var brand = BrandWith();

        Assert.False(BrandUrlRules.BelongsToBrand((int)type, Website, brand));
    }

    // ---------------------------------------------------------------- X / Threads equivalent domains

    [Fact]
    public void BelongsToBrand_ShouldAcceptTwitterContent_WhenProfileIsOnXDotCom()
    {
        var brand = BrandWith((BrandNetwork.X, "https://x.com/marca"));

        Assert.True(BrandUrlRules.BelongsToBrand((int)EntryActionType.X, "https://twitter.com/marca/status/1", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)EntryActionType.X, "https://twitter.com/outra/status/1", brand));
    }

    [Fact]
    public void BelongsToBrand_ShouldAcceptXContent_WhenProfileIsOnTwitterDotCom()
    {
        var brand = BrandWith((BrandNetwork.X, "https://twitter.com/marca"));

        Assert.True(BrandUrlRules.BelongsToBrand((int)EntryActionType.X, "https://x.com/marca/status/1", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)EntryActionType.X, "https://x.com/outra/status/1", brand));
    }

    [Fact]
    public void BelongsToBrand_ShouldTreatThreadsNetAndThreadsComAsEquivalent()
    {
        var brand = BrandWith((BrandNetwork.Threads, "https://www.threads.net/@marca"));

        Assert.True(BrandUrlRules.BelongsToBrand((int)EntryActionType.Threads, "https://www.threads.com/@marca/post/abc", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)EntryActionType.Threads, "https://www.threads.com/@outra/post/abc", brand));

        var brandOnCom = BrandWith((BrandNetwork.Threads, "https://www.threads.com/@marca"));
        Assert.True(BrandUrlRules.BelongsToBrand((int)EntryActionType.Threads, "https://www.threads.net/@marca/post/abc", brandOnCom));
    }

    // ---------------------------------------------------------------- types without network (R3, R4)

    public static TheoryData<EntryActionType> NoNetworkTypes => new()
    {
        EntryActionType.VisitPage, EntryActionType.CreateYourOwn, EntryActionType.BlogComment, EntryActionType.DownloadApp,
        EntryActionType.LeaveReview, EntryActionType.Eventbrite, EntryActionType.Rss, EntryActionType.Podcast,
        EntryActionType.Crowdfunding, EntryActionType.ProductHunt
    };

    [Theory]
    [MemberData(nameof(NoNetworkTypes))]
    public void BelongsToBrand_ShouldAcceptWebsiteAndItsSubdomains_ForTypesWithoutNetwork(EntryActionType type)
    {
        var brand = BrandWith();

        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "https://marca.com.br/promo?utm=1", brand));
        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "http://www.marca.com.br", brand));
        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "https://blog.marca.com.br/post/1", brand));
        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "https://loja.app.marca.com.br", brand));
    }

    [Theory]
    [MemberData(nameof(NoNetworkTypes))]
    public void BelongsToBrand_ShouldRefuseOtherHosts_ForTypesWithoutNetwork(EntryActionType type)
    {
        var brand = BrandWith();

        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://outramarca.com.br/promo", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://marca.com.br.golpe.io/promo", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://com.br/promo", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://www.instagram.com/marca", brand));
    }

    [Theory]
    [MemberData(nameof(NoNetworkTypes))]
    public void BelongsToBrand_ShouldAcceptExtraLinkPrefix_ForTypesWithoutNetwork(EntryActionType type)
    {
        var brand = BrandWith(
            (BrandNetwork.Link, "https://apps.apple.com/br/app/marca/id123"),
            (BrandNetwork.Link, "https://play.google.com/store/apps/details"));

        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "https://apps.apple.com/br/app/marca/id123", brand));
        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "https://apps.apple.com/br/app/marca/id123/reviews?x=1", brand));
        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "https://www.apps.apple.com/BR/app/marca/id123/", brand));
        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "https://play.google.com/store/apps/details?id=br.marca", brand));
    }

    [Theory]
    [MemberData(nameof(NoNetworkTypes))]
    public void BelongsToBrand_ShouldRefuseUrlsOutsideTheExtraLinkPrefix(EntryActionType type)
    {
        var brand = BrandWith((BrandNetwork.Link, "https://apps.apple.com/br/app/marca/id123"));
        brand.WebsiteUrl = null;

        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://apps.apple.com/br/app/marca/id1234", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://apps.apple.com/br/app/outra/id999", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://apps.apple.com/br/app", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://marca.com.br", brand));
    }

    [Fact]
    public void BelongsToBrand_ShouldNotUseSocialProfilesAsPrefix_ForTypesWithoutNetwork()
    {
        var brand = BrandWith((BrandNetwork.X, "https://x.com/marca"));
        brand.WebsiteUrl = null;

        Assert.False(BrandUrlRules.BelongsToBrand((int)EntryActionType.VisitPage, "https://x.com/marca/status/1", brand));
    }

    // ---------------------------------------------------------------- Instagram (R3)

    [Theory]
    [InlineData(EntryActionType.InstagramFollow, "https://www.instagram.com/marca/")]
    [InlineData(EntryActionType.InstagramFollow, "https://instagram.com/Marca")]
    [InlineData(EntryActionType.InstagramFollow, "https://m.instagram.com/marca?igsh=abc")]
    [InlineData(EntryActionType.InstagramVisitProfile, "http://www.instagram.com/MARCA/")]
    public void BelongsToBrand_ShouldAcceptTheBrandProfile_ForInstagramFollowAndVisit(EntryActionType type, string url)
    {
        var brand = BrandWith((BrandNetwork.Instagram, "https://www.instagram.com/marca/"));

        Assert.True(BrandUrlRules.BelongsToBrand((int)type, url, brand));
    }

    [Theory]
    [InlineData(EntryActionType.InstagramFollow, "https://www.instagram.com/outra/")]
    [InlineData(EntryActionType.InstagramFollow, "https://www.instagram.com/p/ABC123/")]
    [InlineData(EntryActionType.InstagramFollow, "https://www.instagram.com/marca/p/ABC123/")]
    [InlineData(EntryActionType.InstagramVisitProfile, "https://www.instagram.com/marcaoficial/")]
    [InlineData(EntryActionType.InstagramVisitProfile, "https://www.facebook.com/marca/")]
    public void BelongsToBrand_ShouldRefuseOtherProfilesAndPosts_ForInstagramFollowAndVisit(EntryActionType type, string url)
    {
        var brand = BrandWith((BrandNetwork.Instagram, "https://www.instagram.com/marca/"));

        Assert.False(BrandUrlRules.BelongsToBrand((int)type, url, brand));
    }

    [Theory]
    [InlineData(EntryActionType.InstagramLike)]
    [InlineData(EntryActionType.InstagramComment)]
    [InlineData(EntryActionType.InstagramTagFriends)]
    [InlineData(EntryActionType.InstagramShare)]
    public void BelongsToBrand_ShouldAcceptAnyInstagramPost_WhenBrandHasInstagramProfile(EntryActionType type)
    {
        var withProfile = BrandWith((BrandNetwork.Instagram, "https://www.instagram.com/marca/"));
        var withoutProfile = BrandWith((BrandNetwork.Facebook, "https://www.facebook.com/marca"));

        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "https://www.instagram.com/p/ABC123/", withProfile));
        Assert.True(BrandUrlRules.BelongsToBrand((int)type, "https://instagram.com/reel/XyZ987", withProfile));
        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://www.instagram.com/p/ABC123/", withoutProfile));
        Assert.False(BrandUrlRules.BelongsToBrand((int)type, "https://www.facebook.com/p/ABC123/", withProfile));
    }

    [Theory]
    [InlineData("@marca")]
    [InlineData("@Marca")]
    [InlineData("marca")]
    [InlineData("https://instagram.com/marca")]
    [InlineData("https://m.instagram.com/Marca/?hl=pt")]
    [InlineData("  https://www.instagram.com/marca/  ")]
    public void NormalizeProfileUrl_ShouldStoreInstagramProfileCanonical(string input)
    {
        Assert.Equal("https://www.instagram.com/marca/", BrandUrlRules.NormalizeProfileUrl(BrandNetwork.Instagram, input));
    }

    [Fact]
    public void BelongsToBrand_ShouldMatchProfileStoredFromHandle_ForInstagramFollow()
    {
        var stored = BrandUrlRules.NormalizeProfileUrl(BrandNetwork.Instagram, "@Marca");
        var brand = BrandWith((BrandNetwork.Instagram, stored));

        Assert.True(BrandUrlRules.BelongsToBrand((int)EntryActionType.InstagramFollow, "https://instagram.com/marca", brand));
        Assert.False(BrandUrlRules.BelongsToBrand((int)EntryActionType.InstagramFollow, "https://instagram.com/outra", brand));
    }

    [Theory]
    [InlineData(BrandNetwork.Instagram, "")]
    [InlineData(BrandNetwork.Instagram, "https://www.facebook.com/marca")]
    [InlineData(BrandNetwork.X, "@marca")]
    [InlineData(BrandNetwork.X, "https://www.instagram.com/marca")]
    [InlineData(BrandNetwork.Facebook, "facebook.com/marca")]
    [InlineData(BrandNetwork.Link, "apps.apple.com/app")]
    public void NormalizeProfileUrl_ShouldReturnNull_WhenUrlIsNotOfTheNetwork(BrandNetwork network, string input)
    {
        Assert.Null(BrandUrlRules.NormalizeProfileUrl(network, input));
    }

    [Theory]
    [InlineData(BrandNetwork.X, "  https://x.com/Marca  ", "https://x.com/Marca")]
    [InlineData(BrandNetwork.Link, "https://apps.apple.com/app/marca", "https://apps.apple.com/app/marca")]
    public void NormalizeProfileUrl_ShouldTrimOtherNetworks(BrandNetwork network, string input, string expected)
    {
        Assert.Equal(expected, BrandUrlRules.NormalizeProfileUrl(network, input));
    }

    // ---------------------------------------------------------------- ResolveProfileUrl

    [Fact]
    public void ResolveProfileUrl_ShouldReturnProfileOfTheEntryNetwork_OrWebsiteForVisitPage()
    {
        var brand = BrandWith(
            (BrandNetwork.Instagram, "https://www.instagram.com/marca/"),
            (BrandNetwork.X, "https://x.com/marca"));

        Assert.Equal("https://www.instagram.com/marca/", BrandUrlRules.ResolveProfileUrl((int)EntryActionType.InstagramFollow, brand));
        Assert.Equal("https://www.instagram.com/marca/", BrandUrlRules.ResolveProfileUrl((int)EntryActionType.InstagramVisitProfile, brand));
        Assert.Equal("https://x.com/marca", BrandUrlRules.ResolveProfileUrl((int)EntryActionType.X, brand));
        Assert.Equal(Website, BrandUrlRules.ResolveProfileUrl((int)EntryActionType.VisitPage, brand));
    }

    [Fact]
    public void ResolveProfileUrl_ShouldReturnNull_WhenBrandHasNoProfileOrTypeHasNone()
    {
        var brand = BrandWith((BrandNetwork.Link, "https://apps.apple.com/app/marca"));

        Assert.Null(BrandUrlRules.ResolveProfileUrl((int)EntryActionType.TikTok, brand));
        Assert.Null(BrandUrlRules.ResolveProfileUrl((int)EntryActionType.DownloadApp, brand));
        Assert.Null(BrandUrlRules.ResolveProfileUrl((int)EntryActionType.AddToCalendar, brand));
        Assert.Null(BrandUrlRules.ResolveProfileUrl((int)EntryActionType.X, null));

        brand.WebsiteUrl = "  ";
        Assert.Null(BrandUrlRules.ResolveProfileUrl((int)EntryActionType.VisitPage, brand));
    }
}
