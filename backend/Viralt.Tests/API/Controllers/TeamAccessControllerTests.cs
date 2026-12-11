using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Access;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;
using Viralt.DTO.Storage;
using Viralt.DTO.Team;
using Viralt.Tests.Helpers;
using static Viralt.Tests.Helpers.AccessMatrixWorld;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T026 / T032 (feature 016, contracts/access-matrix.md) — HTTP answers of the team access rules with the
/// real services and <c>AccessService</c>: reader 403 <c>ACCESS_WRITE_REQUIRED</c>, member 403
/// <c>ACCESS_OWNER_REQUIRED</c>, outside the team 404; <c>POST api/image/campaign</c> with <c>brandId</c>
/// stores under <c>campaigns/{owner}/</c> and refuses without Write; <c>PUT api/Team/member/{id}/permissions</c>.
/// </summary>
public class TeamAccessControllerTests
{
    private readonly AccessMatrixWorld _w = new();

    private static T As<T>(T controller, long userId) where T : ControllerBase
    {
        var identity = new ClaimsIdentity(new[] { new Claim("sub", userId.ToString()) }, "Test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    private static CodedStatusResult Coded(IActionResult result, int status)
    {
        var obj = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(status, obj.StatusCode);
        return Assert.IsType<CodedStatusResult>(obj.Value);
    }

    private static void AssertNotFound(IActionResult result) =>
        Assert.Equal(StatusCodes.Status404NotFound, Assert.IsAssignableFrom<ObjectResult>(result).StatusCode);

    private CampaignController Campaign(long user) =>
        As(new CampaignController(_w.CampaignService(), _w.WinnerService(), _w.CampaignPerformanceService()), user);

    private CampaignEntryController Entries(long user) => As(new CampaignEntryController(_w.CampaignEntryService()), user);

    private ClientController Clients(long user) => As(new ClientController(_w.ClientService(), _w.EntryAnswerService()), user);

    private BrandController Brands(long user) => As(new BrandController(_w.BrandService()), user);

    // ---------- campaign ----------

    [Fact]
    public void CampaignGet_ShouldReturnOkWithReaderAccess_WhenUserIsReader()
    {
        var ok = Assert.IsType<OkObjectResult>(Campaign(Reader).Get(CampaignA));
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        Assert.Contains(AccessRoles.READER, json);
    }

    [Fact]
    public void CampaignGet_ShouldReturn404_WhenUserIsOutsideTheTeam() =>
        AssertNotFound(Campaign(Stranger).Get(CampaignA));

    [Fact]
    public void CampaignUpdate_ShouldReturn403WriteRequired_WhenUserIsReader()
    {
        var dto = new CampaignInfo { CampaignId = CampaignA, BrandId = BrandA, Title = "x", Slug = "x" };
        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, Coded(Campaign(Reader).Update(dto), 403).Code);
    }

    [Fact]
    public void CampaignDelete_ShouldReturn403WriteRequired_WhenUserIsReader() =>
        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, Coded(Campaign(Reader).Delete(CampaignA), 403).Code);

    [Fact]
    public void CampaignDelete_ShouldReturn404_WhenUserIsOutsideTheTeam() =>
        AssertNotFound(Campaign(Stranger).Delete(CampaignA));

    [Fact]
    public void EntryList_ShouldReturn403WriteRequired_WhenUserIsReader() =>
        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, Coded(Entries(Reader).List(CampaignA), 403).Code);

    [Fact]
    public void EntryList_ShouldReturnOk_WhenWriterHasWriteOnTheBrand() =>
        Assert.IsType<OkObjectResult>(Entries(Writer).List(CampaignA));

    [Fact]
    public async Task Newsletter_ShouldReturn403WriteRequired_WhenUserIsReader()
    {
        var result = await Clients(Reader).Newsletter(CampaignA, _w.NewsletterExportService());
        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, Coded(result, 403).Code);
    }

    [Fact]
    public async Task Answers_ShouldReturn404_WhenUserIsOutsideTheTeam() =>
        AssertNotFound(await Clients(Stranger).Answers(CampaignA));

    // ---------- brand ----------

    [Fact]
    public void BrandDelete_ShouldReturn403OwnerRequired_WhenWriterDeletesTheOwnerBrand() =>
        Assert.Equal(AccessCodes.ACCESS_OWNER_REQUIRED, Coded(Brands(Writer).Delete(BrandA), 403).Code);

    [Fact]
    public void BrandDelete_ShouldReturn404_WhenUserIsOutsideTheTeam() =>
        AssertNotFound(Brands(Stranger).Delete(BrandA));

    [Fact]
    public void BrandUpdate_ShouldReturn403WriteRequired_WhenUserIsReader()
    {
        var result = Brands(Reader).Update(new BrandSaveInfo { BrandId = BrandA, Name = "Nova" });
        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, Coded(result, 403).Code);
    }

    // ---------- image upload with brandId ----------

    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private static IFormFile File() => new FormFile(new MemoryStream(Png), 0, Png.Length, "file", "a.png");

    private ImageController Image(long user) => As(new ImageController(_w.Images.Object, _w.Access()), user);

    [Fact]
    public async Task ImageCampaign_ShouldStoreUnderTheOwnerFolder_WhenWriterSendsBrandId()
    {
        _w.Images.Setup(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Stream _, string folder, CancellationToken _) =>
                new ImageUploadResult { Key = $"{folder}/x.png", ContentType = "image/png", Size = Png.Length });

        var result = await Image(Writer).Campaign(File(), BrandA, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        _w.Images.Verify(s => s.UploadAsync(It.IsAny<Stream>(), $"campaigns/{Owner}", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ImageCampaign_ShouldReturn403AndNotUpload_WhenWriterHasNoWriteOnTheBrand()
    {
        var result = await Image(Writer).Campaign(File(), BrandB, CancellationToken.None);

        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, Coded(result, 403).Code);
        _w.Images.Verify(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImageCampaign_ShouldReturn403_WhenReaderSendsBrandId()
    {
        var result = await Image(Reader).Campaign(File(), BrandA, CancellationToken.None);
        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, Coded(result, 403).Code);
    }

    [Fact]
    public async Task ImageCampaign_ShouldReturn404AndNotUpload_WhenUserIsOutsideTheTeam()
    {
        var result = await Image(Stranger).Campaign(File(), BrandA, CancellationToken.None);

        AssertNotFound(result);
        _w.Images.Verify(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- PUT api/Team/member/{id}/permissions ----------

    [Fact]
    public void SetPermissions_ShouldReturnTheMemberWithTheNewBrands()
    {
        var f = new TeamFixture();
        f.AddUser(1, "dono@x.com", "Dono");
        f.AddUser(2, "membro@x.com", "Membro");
        f.AddBrand(10, 1, "A");
        f.AddBrand(11, 1, "B");
        f.AddMember(1, 2, 10);

        var result = f.TeamController(1).SetPermissions(2, new SetPermissionsInput { WriteBrandIds = new List<long> { 11 } });

        var ok = Assert.IsType<OkObjectResult>(result);
        var member = Assert.IsType<TeamMemberResult>(ok.Value).Member;
        Assert.Equal(new long[] { 11 }, member.WriteBrandIds);
    }

    [Fact]
    public void SetPermissions_ShouldReturn404MemberNotFound_WhenUserIsNotAMember()
    {
        var f = new TeamFixture();
        f.AddUser(1, "dono@x.com", "Dono");

        var result = f.TeamController(1).SetPermissions(99, new SetPermissionsInput());

        Assert.Equal(TeamCodes.MEMBER_NOT_FOUND, Coded(result, 404).Code);
    }

    [Fact]
    public void SetPermissions_ShouldReturn404BrandNotFound_WhenBrandIsNotOfTheAccount()
    {
        var f = new TeamFixture();
        f.AddUser(1, "dono@x.com", "Dono");
        f.AddUser(2, "membro@x.com", "Membro");
        f.AddUser(5, "outro@x.com", "Outro");
        f.AddBrand(10, 1, "A");
        f.AddBrand(20, 5, "Alheia");
        f.AddMember(1, 2, 10);

        var result = f.TeamController(1).SetPermissions(2, new SetPermissionsInput { WriteBrandIds = new List<long> { 20 } });

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, Coded(result, 404).Code);
        Assert.Contains(f.Permissions, p => p.BrandId == 10 && p.MemberUserId == 2);
    }

    [Fact]
    public void SetPermissions_ShouldAnswerMemberNotFound_WhenAMemberTriesToManageTheTeam()
    {
        // Team management is the owner's own team: a writer acting on "its" team finds nobody (owner only).
        var f = new TeamFixture();
        f.AddUser(1, "dono@x.com", "Dono");
        f.AddUser(2, "membro@x.com", "Membro");
        f.AddUser(3, "leitor@x.com", "Leitor");
        f.AddBrand(10, 1, "A");
        f.AddMember(1, 2, 10);
        f.AddMember(1, 3);

        var result = f.TeamController(2).SetPermissions(3, new SetPermissionsInput { WriteBrandIds = new List<long> { 10 } });

        Assert.Equal(TeamCodes.MEMBER_NOT_FOUND, Coded(result, 404).Code);
        Assert.DoesNotContain(f.Permissions, p => p.MemberUserId == 3);
    }
}
