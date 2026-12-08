using Viralt.Domain.Utils;

namespace Viralt.Tests.Domain.Utils;

/// <summary>
/// T014 (feature 011, research R4) — <see cref="InstagramUrl"/>: profile, post/reel and profile
/// handle normalization, plus the hashtags of "Publicar post" (57). The backend is the
/// source of truth: one stored form per profile/post, querystring discarded, other hosts refused.
/// </summary>
public class InstagramUrlTests
{
    private const string MarcaProfile = "https://www.instagram.com/marca/";

    // ---------- profile ----------

    [Theory]
    [InlineData("@Marca")]
    [InlineData("marca")]
    [InlineData("MARCA")]
    [InlineData("  @marca  ")]
    [InlineData("https://instagram.com/marca/")]
    [InlineData("https://www.instagram.com/Marca")]
    [InlineData("https://www.instagram.com/marca/?hl=pt-br")]
    [InlineData("https://www.instagram.com/marca?igsh=abc#top")]
    [InlineData("http://m.instagram.com/marca")]
    [InlineData("instagram.com/marca")] // accepted without scheme (known deviation)
    public void TryNormalizeProfile_ShouldReturnSingleForm_WhenInputIsAValidProfile(string input)
    {
        Assert.True(InstagramUrl.TryNormalizeProfile(input, out var url));
        Assert.Equal(MarcaProfile, url);
    }

    [Theory]
    [InlineData("marca.oficial_2026", "https://www.instagram.com/marca.oficial_2026/")]
    [InlineData("a", "https://www.instagram.com/a/")]
    [InlineData("_marca_", "https://www.instagram.com/_marca_/")]
    public void TryNormalizeProfile_ShouldAcceptDotsUnderscoresAndDigits(string input, string expected)
    {
        Assert.True(InstagramUrl.TryNormalizeProfile(input, out var url));
        Assert.Equal(expected, url);
    }

    [Fact]
    public void TryNormalizeProfile_ShouldAccept30CharactersAndRefuse31()
    {
        Assert.True(InstagramUrl.TryNormalizeProfile(new string('a', 30), out _));
        Assert.False(InstagramUrl.TryNormalizeProfile(new string('a', 31), out var url));
        Assert.Null(url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("@")]
    [InlineData(".marca")]
    [InlineData("marca.")]
    [InlineData("ma..rca")]
    [InlineData("mar ca")]
    [InlineData("mar-ca")]
    [InlineData("marca!")]
    [InlineData("p")]
    [InlineData("reel")]
    [InlineData("explore")]
    [InlineData("https://www.instagram.com/p/")]
    [InlineData("https://www.instagram.com/reels/")]
    [InlineData("https://www.instagram.com/explore/")]
    [InlineData("https://www.instagram.com/stories/")]
    [InlineData("https://www.instagram.com/accounts/")]
    [InlineData("https://www.instagram.com/direct/")]
    [InlineData("https://www.instagram.com/tv/")]
    [InlineData("https://www.instagram.com/p/C1a2B3c4D5e/")] // a post is not a profile
    [InlineData("https://www.instagram.com/marca/extra")]
    [InlineData("https://www.instagram.com/")]
    [InlineData("https://facebook.com/marca")]
    [InlineData("https://instagram.com.evil.com/marca")]
    [InlineData("https://instagr.am/marca")]
    [InlineData("ftp://instagram.com/marca")]
    [InlineData("https://user@instagram.com/marca")]
    [InlineData("https://instagram.com:8443/marca")]
    public void TryNormalizeProfile_ShouldRefuse_WhenInputIsNotAnInstagramProfile(string input)
    {
        Assert.False(InstagramUrl.TryNormalizeProfile(input, out var url));
        Assert.Null(url);
    }

    // ---------- post / reel ----------

    [Theory]
    [InlineData("https://www.instagram.com/p/C1a2B3c4D5e/?igsh=xyz", "https://www.instagram.com/p/C1a2B3c4D5e/")]
    [InlineData("https://instagram.com/p/C1a2B3c4D5e", "https://www.instagram.com/p/C1a2B3c4D5e/")]
    [InlineData("http://m.instagram.com/p/C1a2B3c4D5e/#comentarios", "https://www.instagram.com/p/C1a2B3c4D5e/")]
    [InlineData("instagram.com/p/C1a2B3c4D5e/", "https://www.instagram.com/p/C1a2B3c4D5e/")]
    [InlineData("https://www.instagram.com/reel/Abc_12-xY/", "https://www.instagram.com/reel/Abc_12-xY/")]
    [InlineData("https://www.instagram.com/reel/Abc_12-xY/?utm_source=ig_web", "https://www.instagram.com/reel/Abc_12-xY/")]
    [InlineData("https://www.instagram.com/usuario/p/C1a2B3c4D5e/", "https://www.instagram.com/p/C1a2B3c4D5e/")]
    [InlineData("https://www.instagram.com/usuario/reel/C1a2B3c4D5e", "https://www.instagram.com/reel/C1a2B3c4D5e/")]
    [InlineData("https://www.instagram.com/P/C1a2B3c4D5e/", "https://www.instagram.com/p/C1a2B3c4D5e/")]
    public void TryNormalizePost_ShouldReturnSingleForm_WhenInputIsAPostOrReel(string input, string expected)
    {
        Assert.True(InstagramUrl.TryNormalizePost(input, out var url));
        Assert.Equal(expected, url);
    }

    [Fact]
    public void TryNormalizePost_ShouldKeepTheIdCase()
    {
        Assert.True(InstagramUrl.TryNormalizePost("https://www.instagram.com/p/AbCdEf/", out var url));
        Assert.Equal("https://www.instagram.com/p/AbCdEf/", url);
    }

    [Fact]
    public void TryNormalizePost_ShouldAcceptIdOf5To64Characters()
    {
        Assert.True(InstagramUrl.TryNormalizePost("https://www.instagram.com/p/abcde/", out _));
        Assert.True(InstagramUrl.TryNormalizePost($"https://www.instagram.com/p/{new string('a', 64)}/", out _));
        Assert.False(InstagramUrl.TryNormalizePost("https://www.instagram.com/p/abcd/", out _));
        Assert.False(InstagramUrl.TryNormalizePost($"https://www.instagram.com/p/{new string('a', 65)}/", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("@marca")]
    [InlineData("marca")]
    [InlineData("https://www.instagram.com/marca/")]
    [InlineData("https://www.instagram.com/p/")]
    [InlineData("https://www.instagram.com/p/C1a2B3c4D5e/extra/")]
    [InlineData("https://www.instagram.com/tv/C1a2B3c4D5e/")]
    [InlineData("https://www.instagram.com/stories/marca/1234567890/")]
    [InlineData("https://www.instagram.com/p/C1a2.B3c4/")]
    [InlineData("https://www.instagram.com/.marca/p/C1a2B3c4D5e/")]
    [InlineData("https://www.tiktok.com/p/C1a2B3c4D5e/")]
    [InlineData("https://instagram.com.evil.com/p/C1a2B3c4D5e/")]
    [InlineData("ftp://www.instagram.com/p/C1a2B3c4D5e/")]
    public void TryNormalizePost_ShouldRefuse_WhenInputIsNotAnInstagramPost(string input)
    {
        Assert.False(InstagramUrl.TryNormalizePost(input, out var url));
        Assert.Null(url);
    }

    // ---------- profile handle ----------

    [Theory]
    [InlineData("@Ana")]
    [InlineData("ana")]
    [InlineData("ANA")]
    [InlineData(" @ana ")]
    [InlineData("https://www.instagram.com/Ana/")]
    [InlineData("instagram.com/ana?hl=pt")]
    public void TryNormalizeHandle_ShouldReturnLowerCaseWithoutAt(string input)
    {
        Assert.True(InstagramUrl.TryNormalizeHandle(input, out var handle));
        Assert.Equal("ana", handle);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("@")]
    [InlineData("@@ana")]
    [InlineData("ana souza")]
    [InlineData("ana-souza")]
    [InlineData("ana.")]
    [InlineData(".ana")]
    [InlineData("an..a")]
    [InlineData("ana#1")]
    [InlineData("stories")]
    [InlineData("https://facebook.com/ana")]
    [InlineData("https://www.instagram.com/p/C1a2B3c4D5e/")]
    public void TryNormalizeHandle_ShouldRefuse_WhenFormatIsInvalid(string input)
    {
        Assert.False(InstagramUrl.TryNormalizeHandle(input, out var handle));
        Assert.Null(handle);
    }

    [Fact]
    public void TryNormalizeHandle_ShouldRefuse31Characters()
    {
        Assert.True(InstagramUrl.TryNormalizeHandle("@" + new string('b', 30), out _));
        Assert.False(InstagramUrl.TryNormalizeHandle(new string('b', 31), out _));
    }

    // ---------- hashtags (57) ----------

    [Theory]
    [InlineData("  #marca   #promo ", "#marca #promo")]
    [InlineData("#marca\t#promo", "#marca #promo")]
    [InlineData("#marca", "#marca")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void NormalizeHashtags_ShouldUseSingleSpacesAndTrim(string input, string expected)
    {
        Assert.Equal(expected, InstagramUrl.NormalizeHashtags(input));
    }

    [Theory]
    [InlineData("#marca")]
    [InlineData("#marca #promo")]
    [InlineData("  #marca   #promo2026 ")]
    [InlineData("#promoção #año_nuevo")]
    public void AreValidHashtags_ShouldAccept_WhenEveryTokenIsAHashtag(string input)
    {
        Assert.True(InstagramUrl.AreValidHashtags(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("marca")]
    [InlineData("#")]
    [InlineData("#marca promo")]
    [InlineData("#marca-promo")]
    [InlineData("#marca,#promo")]
    [InlineData("##marca")]
    public void AreValidHashtags_ShouldRefuse_WhenATokenIsInvalid(string input)
    {
        Assert.False(InstagramUrl.AreValidHashtags(input));
    }

    [Fact]
    public void AreValidHashtags_ShouldAccept100CharactersAndRefuse101()
    {
        Assert.True(InstagramUrl.AreValidHashtags("#" + new string('a', 99)));
        Assert.False(InstagramUrl.AreValidHashtags("#" + new string('a', 100)));
    }
}
