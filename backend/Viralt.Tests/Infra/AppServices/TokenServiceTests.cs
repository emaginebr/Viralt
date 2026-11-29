using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Infra.AppServices;

public class TokenServiceTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef-test-secret";
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 30, 45, 678, TimeSpan.Zero);

    private static TokenService CreateSut(int expirationDays = 90, string secret = Secret) =>
        new(Options.Create(new JwtSettings
        {
            Secret = secret,
            Issuer = "viralt",
            Audience = "viralt",
            ExpirationDays = expirationDays
        }), new FixedTimeProvider(Now));

    [Fact]
    public void Generate_ShouldEmitSubEmailNameAndJtiClaims_WhenCalled()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var (token, _) = sut.Generate(42, "ana@example.com", "Ana");
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        // Assert
        Assert.Equal("42", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("ana@example.com", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Email).Value);
        Assert.Equal("Ana", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Name).Value);
        Assert.False(string.IsNullOrWhiteSpace(jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Jti).Value));
        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Equal("viralt", jwt.Issuer);
        Assert.Contains("viralt", jwt.Audiences);
    }

    [Fact]
    public void Generate_ShouldUseDifferentJti_WhenCalledTwice()
    {
        // Arrange
        var sut = CreateSut();
        var handler = new JwtSecurityTokenHandler();

        // Act
        var first = handler.ReadJwtToken(sut.Generate(42, "ana@example.com", "Ana").Token);
        var second = handler.ReadJwtToken(sut.Generate(42, "ana@example.com", "Ana").Token);

        // Assert
        Assert.NotEqual(first.Id, second.Id);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(1)]
    [InlineData(7)]
    public void Generate_ShouldSetExpEqualToExpirationDaysAndToExpiresAt_WhenCalled(int expirationDays)
    {
        // Arrange
        var sut = CreateSut(expirationDays);
        var expected = new DateTime(Now.UtcDateTime.AddDays(expirationDays).Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, DateTimeKind.Utc);

        // Act
        var (token, expiresAt) = sut.Generate(42, "ana@example.com", "Ana");
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        var exp = long.Parse(jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Exp).Value);

        // Assert
        Assert.Equal(expected, expiresAt);
        Assert.Equal(DateTimeKind.Utc, expiresAt.Kind);
        Assert.Equal(new DateTimeOffset(expected).ToUnixTimeSeconds(), exp);
        Assert.Equal(expiresAt, jwt.ValidTo);
    }

    [Fact]
    public void Generate_ShouldProduceTokenValidForTheConfiguredSecret_WhenValidated()
    {
        // Arrange
        var sut = CreateSut();
        var (token, _) = sut.Generate(42, "ana@example.com", "Ana");
        var parameters = new TokenValidationParameters
        {
            ValidIssuer = "viralt",
            ValidAudience = "viralt",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)),
            ValidateLifetime = false
        };

        // Act
        var ex = Record.Exception(() => new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _));

        // Assert
        Assert.Null(ex);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("short-secret")]
    [InlineData("0123456789abcdef0123456789abcde")] // 31 bytes
    public void Constructor_ShouldFailFast_WhenSecretIsShorterThan32Bytes(string secret)
    {
        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => CreateSut(secret: secret));

        // Assert
        Assert.Contains("32", ex.Message);
    }

    [Fact]
    public void Constructor_ShouldAccept_WhenSecretHasExactly32Bytes()
    {
        // Act
        var ex = Record.Exception(() => CreateSut(secret: "0123456789abcdef0123456789abcdef"));

        // Assert
        Assert.Null(ex);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_ShouldFailFast_WhenExpirationDaysIsNotPositive(int expirationDays)
    {
        Assert.Throws<InvalidOperationException>(() => CreateSut(expirationDays));
    }
}
