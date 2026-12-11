using Microsoft.Extensions.Caching.Memory;
using Moq;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Auth;
using Viralt.DTO.MailerSend;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T009 (feature 016, research R6) — the 30 s "e-mail confirmed" cache read by the API filter and the admin
/// GraphQL (<see cref="AccessService.IsEmailConfirmedAsync"/>) is invalidated by <see cref="AuthService"/>:
/// confirming the e-mail releases the account at once and changing the e-mail blocks it at once. Real
/// services sharing the <see cref="AuthEmailFixture.Cache"/>.
/// </summary>
public class EmailConfirmedCacheTests : IDisposable
{
    private readonly AuthEmailFixture _f = new();

    public void Dispose() => _f.Dispose();

    private AccessService Access() => new(
        Mock.Of<IBrandRepository<Brand>>(), Mock.Of<ICampaignRepository<Campaign>>(),
        Mock.Of<ITeamMemberRepository<TeamMember>>(), Mock.Of<IBrandWritePermissionRepository<BrandWritePermission>>(),
        _f.UserRepository.Object, _f.Cache);

    private static string Code(MailerInfo mail) => AuthEmailFixture.LinkParameter(mail, "code");

    [Fact]
    public async Task ConfirmEmail_ShouldReleaseTheAccountAtOnce()
    {
        var registered = await _f.Auth.RegisterAsync(new RegisterInfo { Name = "Nova", Email = "nova@example.com", Password = AuthEmailFixture.Password });
        var userId = registered.User.UserId;
        var access = Access();
        Assert.False(await access.IsEmailConfirmedAsync(userId)); // now cached as false

        Assert.True((await _f.Auth.ConfirmEmailAsync(Code(_f.Sent[0]))).Sucesso);

        Assert.True(await Access().IsEmailConfirmedAsync(userId));
        Assert.True(await access.IsEmailConfirmedAsync(userId));
    }

    [Fact]
    public async Task UpdateProfile_WithANewEmail_ShouldBlockTheAccountAtOnce()
    {
        var user = _f.AddUser(confirmedAt: AuthEmailFixture.Start.UtcDateTime.AddDays(-10));
        Assert.True(await Access().IsEmailConfirmedAsync(user.UserId)); // cached as true

        await _f.Auth.UpdateProfileAsync(user.UserId, new UpdateProfileInfo { Name = "Ana", Email = "outra@example.com" });

        Assert.False(await Access().IsEmailConfirmedAsync(user.UserId));
    }

    [Fact]
    public async Task UpdateProfile_WithTheSameEmail_ShouldKeepTheCache()
    {
        var user = _f.AddUser(confirmedAt: AuthEmailFixture.Start.UtcDateTime.AddDays(-10));
        await Access().IsEmailConfirmedAsync(user.UserId);

        await _f.Auth.UpdateProfileAsync(user.UserId, new UpdateProfileInfo { Name = "Ana Maria", Email = user.Email });

        Assert.True(_f.Cache.TryGetValue(EmailConfirmedCache.Key(user.UserId), out bool cached));
        Assert.True(cached);
    }
}
