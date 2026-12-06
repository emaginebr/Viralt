using Viralt.Domain.Exceptions;
using Viralt.Domain.Services;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T014 — image value rules of campaigns and prizes (feature 007, data-model §4):
/// empty clears; equal to the stored value is kept; a key of the current user is accepted; any other
/// key or a new http(s) link is refused with "Imagem inválida: envie um arquivo".
/// </summary>
public class CampaignImageRulesTests
{
    private const long Owner = 42;
    private const long OtherOwner = 43;
    private const string Hex = "0123456789abcdef0123456789abcdef";
    private const string OwnKey = "campaigns/42/" + Hex + ".webp";
    private const string OtherKey = "campaigns/43/" + Hex + ".webp";
    private const string LegacyUrl = "http://old.example.com/img/logo.png";

    // ---------- ValidateIncoming / IsValidIncoming ----------

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("", OwnKey)]
    [InlineData(null, LegacyUrl)]
    public void ValidateIncoming_ShouldAccept_WhenNewValueIsEmpty(string newValue, string currentValue)
    {
        // Act
        var ex = Record.Exception(() => CampaignImageRules.ValidateIncoming(newValue, currentValue, Owner));

        // Assert
        Assert.Null(ex);
        Assert.True(CampaignImageRules.IsValidIncoming(newValue, currentValue, Owner));
    }

    [Theory]
    [InlineData(LegacyUrl)]
    [InlineData("https://old.example.com/img/top.jpg")]
    [InlineData(OwnKey)]
    [InlineData(OtherKey)]
    [InlineData("some-old-file-name.png")]
    public void ValidateIncoming_ShouldAccept_WhenNewValueEqualsStoredValue(string value)
    {
        // Act
        var ex = Record.Exception(() => CampaignImageRules.ValidateIncoming(value, value, Owner));

        // Assert
        Assert.Null(ex);
        Assert.True(CampaignImageRules.IsValidIncoming(value, value, Owner));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(LegacyUrl)]
    [InlineData("campaigns/42/ffffffffffffffffffffffffffffffff.png")]
    public void ValidateIncoming_ShouldAccept_WhenNewValueIsKeyOfCurrentUser(string currentValue)
    {
        // Act
        var ex = Record.Exception(() => CampaignImageRules.ValidateIncoming(OwnKey, currentValue, Owner));

        // Assert
        Assert.Null(ex);
    }

    [Theory]
    [InlineData("jpg")]
    [InlineData("png")]
    [InlineData("gif")]
    [InlineData("webp")]
    public void ValidateIncoming_ShouldAccept_WhenOwnKeyHasSupportedExtension(string extension)
    {
        // Act
        var ok = CampaignImageRules.IsValidIncoming($"campaigns/42/{Hex}.{extension}", null, Owner);

        // Assert
        Assert.True(ok);
    }

    [Fact]
    public void ValidateIncoming_ShouldThrowInvalidImage_WhenKeyBelongsToAnotherUser()
    {
        // Act
        var ex = Assert.Throws<DomainValidationException>(() => CampaignImageRules.ValidateIncoming(OtherKey, OwnKey, Owner));

        // Assert
        Assert.Equal(CampaignImageRules.INVALID_IMAGE, ex.Message);
        Assert.Contains(CampaignImageRules.INVALID_IMAGE, ex.Errors);
    }

    [Theory]
    [InlineData(LegacyUrl, null)]
    [InlineData(LegacyUrl, "")]
    [InlineData("https://evil.example.com/x.png", LegacyUrl)]
    [InlineData("https://evil.example.com/x.png", OwnKey)]
    public void ValidateIncoming_ShouldThrowInvalidImage_WhenNewHttpLinkDiffersFromStored(string newValue, string currentValue)
    {
        // Act
        var ex = Assert.Throws<DomainValidationException>(() => CampaignImageRules.ValidateIncoming(newValue, currentValue, Owner));

        // Assert
        Assert.Equal(CampaignImageRules.INVALID_IMAGE, ex.Message);
    }

    [Theory]
    [InlineData("campaigns/42/0123456789abcdef.webp")]                              // short hex
    [InlineData("campaigns/42/0123456789abcdef0123456789abcdef0.webp")]             // 33 hex
    [InlineData("campaigns/42/0123456789abcdef0123456789abcdeg.webp")]              // non-hex char
    [InlineData("campaigns/42/" + Hex + ".svg")]                                    // svg
    [InlineData("campaigns/42/" + Hex + ".pdf")]                                    // other extension
    [InlineData("campaigns/42/" + Hex)]                                             // no extension
    [InlineData("prizes/42/" + Hex + ".webp")]                                      // wrong root folder
    [InlineData("campaigns/42/sub/" + Hex + ".webp")]                               // extra sub folder
    [InlineData(Hex + ".webp")]                                                     // prefix root
    [InlineData("campaigns/42/../43/" + Hex + ".webp")]                             // traversal
    [InlineData("campaigns/../campaigns/42/" + Hex + ".webp")]                      // traversal
    [InlineData("/campaigns/42/" + Hex + ".webp")]                                  // leading slash
    [InlineData("campaigns\\42\\" + Hex + ".webp")]                                 // backslash
    [InlineData("campaigns/42/" + Hex + ".webp\n")]                                 // trailing newline
    [InlineData("viralt/campaigns/42/" + Hex + ".webp")]                            // full key with prefix
    public void ValidateIncoming_ShouldThrowInvalidImage_WhenKeyFormatIsInvalid(string newValue)
    {
        // Act
        var ex = Assert.Throws<DomainValidationException>(() => CampaignImageRules.ValidateIncoming(newValue, null, Owner));

        // Assert
        Assert.Equal(CampaignImageRules.INVALID_IMAGE, ex.Message);
        Assert.False(CampaignImageRules.IsValidIncoming(newValue, null, Owner));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidateIncoming_ShouldThrowInvalidImage_WhenUserIdIsNotPositive(long userId)
    {
        // Act & Assert
        Assert.Throws<DomainValidationException>(() =>
            CampaignImageRules.ValidateIncoming($"campaigns/{userId}/{Hex}.png", null, userId));
    }

    [Fact]
    public void ValidateIncoming_ShouldBeCaseSensitive_WhenComparingWithStoredValue()
    {
        // Act
        var ok = CampaignImageRules.IsValidIncoming(LegacyUrl.ToUpperInvariant(), LegacyUrl, Owner);

        // Assert
        Assert.False(ok);
    }

    // ---------- IsPlatformKey ----------

    [Theory]
    [InlineData(OwnKey)]
    [InlineData(OtherKey)]
    [InlineData("campaigns/1/" + Hex + ".jpg")]
    [InlineData("campaigns/9223372036854775807/" + Hex + ".gif")]
    public void IsPlatformKey_ShouldReturnTrue_WhenValueIsCampaignKey(string value)
    {
        // Act & Assert
        Assert.True(CampaignImageRules.IsPlatformKey(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(LegacyUrl)]
    [InlineData("https://cdn.example.com/viralt/campaigns/42/" + Hex + ".webp")]
    [InlineData("campaigns/0/" + Hex + ".webp")]
    [InlineData("campaigns/042/" + Hex + ".webp")]
    [InlineData("campaigns/abc/" + Hex + ".webp")]
    [InlineData("campaigns/42/" + Hex + ".svg")]
    [InlineData("campaigns/42/0123456789abcdef.webp")]
    [InlineData("campaigns/42/../43/" + Hex + ".webp")]
    [InlineData("some-old-file-name.png")]
    public void IsPlatformKey_ShouldReturnFalse_WhenValueIsNotCampaignKey(string value)
    {
        // Act & Assert
        Assert.False(CampaignImageRules.IsPlatformKey(value));
    }

    // ---------- IsOwnedBy ----------

    [Fact]
    public void IsOwnedBy_ShouldReturnTrue_WhenKeyIsInsideUserFolder()
    {
        // Act & Assert
        Assert.True(CampaignImageRules.IsOwnedBy(OwnKey, Owner));
    }

    [Theory]
    [InlineData(OtherKey, Owner)]
    [InlineData(OwnKey, OtherOwner)]
    [InlineData("campaigns/420/" + Hex + ".webp", Owner)]   // folder prefix must match exactly
    [InlineData("campaigns/4/" + Hex + ".webp", Owner)]
    [InlineData(LegacyUrl, Owner)]
    [InlineData("", Owner)]
    [InlineData(null, Owner)]
    [InlineData(OwnKey, 0)]
    [InlineData("campaigns/42/" + Hex + ".svg", Owner)]
    public void IsOwnedBy_ShouldReturnFalse_WhenKeyIsNotOwnPlatformKey(string value, long userId)
    {
        // Act & Assert
        Assert.False(CampaignImageRules.IsOwnedBy(value, userId));
    }

    [Fact]
    public void FolderFor_ShouldReturnCampaignsUserFolder_WhenUserIdIsGiven()
    {
        // Act & Assert
        Assert.Equal("campaigns/42", CampaignImageRules.FolderFor(Owner));
    }
}
