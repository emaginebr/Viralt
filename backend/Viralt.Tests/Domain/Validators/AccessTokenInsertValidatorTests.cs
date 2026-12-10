using Viralt.Domain.Validators;
using Viralt.DTO.AccessToken;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Validators;

/// <summary>
/// T021 (feature 013, data-model) — <see cref="AccessTokenInsertValidator"/>: name 1–60 characters after
/// trim, expiration more than 1 hour and at most 366 days from now, each failure with its code.
/// </summary>
public class AccessTokenInsertValidatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);
    private readonly AccessTokenInsertValidator _sut = new(new FixedTimeProvider(Start));

    private static AccessTokenInsertInfo Info(string name = "Claude", DateTime? expiresAt = null) =>
        new() { Name = name, ExpiresAt = expiresAt ?? Start.UtcDateTime.AddDays(30) };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public void Validate_ShouldFailWithNameRequired_WhenNameIsEmpty(string name)
    {
        var result = _sut.Validate(Info(name));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(AccessTokenCodes.NAME_REQUIRED, error.ErrorCode);
        Assert.Equal(AccessTokenInsertValidator.MSG_NAME_REQUIRED, error.ErrorMessage);
    }

    [Fact]
    public void Validate_ShouldFailWithNameTooLong_WhenNameHas61Chars()
    {
        var result = _sut.Validate(Info(new string('a', 61)));

        var error = Assert.Single(result.Errors);
        Assert.Equal(AccessTokenCodes.NAME_TOO_LONG, error.ErrorCode);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(60)]
    public void Validate_ShouldAcceptName_WhenLengthIsWithinLimits(int length)
    {
        Assert.True(_sut.Validate(Info(new string('a', length))).IsValid);
    }

    [Fact]
    public void Validate_ShouldAcceptName_When60CharsAreSurroundedBySpaces()
    {
        Assert.True(_sut.Validate(Info("  " + new string('a', 60) + "  ")).IsValid);
    }

    public static IEnumerable<object[]> RefusedExpirations() => new[]
    {
        new object[] { TimeSpan.FromDays(-1) },
        new object[] { TimeSpan.FromMinutes(-1) },
        new object[] { TimeSpan.FromMinutes(30) },
        new object[] { TimeSpan.FromHours(1) },
        new object[] { TimeSpan.FromDays(366).Add(TimeSpan.FromSeconds(1)) },
        new object[] { TimeSpan.FromDays(367) }
    };

    [Theory]
    [MemberData(nameof(RefusedExpirations))]
    public void Validate_ShouldFailWithExpiresAtInvalid_WhenOutOfRange(TimeSpan fromNow)
    {
        var result = _sut.Validate(Info(expiresAt: Start.UtcDateTime.Add(fromNow)));

        var error = Assert.Single(result.Errors);
        Assert.Equal(AccessTokenCodes.EXPIRES_AT_INVALID, error.ErrorCode);
        Assert.Equal(AccessTokenInsertValidator.MSG_EXPIRES_AT_INVALID, error.ErrorMessage);
    }

    public static IEnumerable<object[]> AcceptedExpirations() => new[]
    {
        new object[] { TimeSpan.FromHours(1).Add(TimeSpan.FromSeconds(1)) },
        new object[] { TimeSpan.FromHours(2) },
        new object[] { TimeSpan.FromDays(30) },
        new object[] { TimeSpan.FromDays(365) },
        new object[] { TimeSpan.FromDays(366) }
    };

    [Theory]
    [MemberData(nameof(AcceptedExpirations))]
    public void Validate_ShouldAcceptExpiration_WhenWithinRange(TimeSpan fromNow)
    {
        Assert.True(_sut.Validate(Info(expiresAt: Start.UtcDateTime.Add(fromNow))).IsValid);
    }

    [Fact]
    public void Validate_ShouldTreatUnspecifiedKindAsUtcWallClock()
    {
        var unspecified = DateTime.SpecifyKind(Start.UtcDateTime.AddHours(2), DateTimeKind.Unspecified);

        Assert.True(_sut.Validate(Info(expiresAt: unspecified)).IsValid);
    }

    [Fact]
    public void Validate_ShouldConvertOffsetsToUtc_WhenKindIsUtc()
    {
        // 2 h in the future expressed as UTC: accepted; 30 min: refused.
        Assert.True(_sut.Validate(Info(expiresAt: Start.AddHours(2).UtcDateTime)).IsValid);
        Assert.False(_sut.Validate(Info(expiresAt: Start.AddMinutes(30).UtcDateTime)).IsValid);
    }

    [Fact]
    public void Validate_ShouldReportBothErrors_WhenNameAndExpirationAreInvalid()
    {
        var result = _sut.Validate(Info("", Start.UtcDateTime.AddDays(-1)));

        Assert.Equal(
            new[] { AccessTokenCodes.NAME_REQUIRED, AccessTokenCodes.EXPIRES_AT_INVALID },
            result.Errors.Select(e => e.ErrorCode));
    }
}
