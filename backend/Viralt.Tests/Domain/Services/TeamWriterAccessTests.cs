using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.DTO.Access;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.DTO.Team;
using Viralt.Tests.Helpers;
using static Viralt.Tests.Helpers.AccessMatrixWorld;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T026 / T032 (feature 016, contracts/access-matrix.md, research R3) — ownership and the writer member:
/// insert by a writer stores <c>UserId</c> = brand owner and <c>CreatedByUserId</c> = member; <c>Update</c>
/// never transfers the owner; brand change needs Write on source and destination of the same owner;
/// revoking the permission or removing the member has immediate effect; the writer cannot delete a brand;
/// <c>Brand.Delete</c> removes the write permissions of the brand.
/// </summary>
public class TeamWriterAccessTests
{
    private readonly AccessMatrixWorld _w = new();

    private static CampaignInfo NewCampaign(long brandId) => new() { BrandId = brandId, Title = "Natal", Slug = "natal" };

    private static CampaignInfo Edit(long campaignId, long brandId) => new()
    {
        CampaignId = campaignId, BrandId = brandId, Title = "Editada", Slug = $"campanha-{campaignId}"
    };

    [Fact]
    public void Insert_ShouldStoreOwnerAsUserId_AndMemberAsCreatedBy_WhenWriterCreatesOnBrandA()
    {
        var result = _w.CampaignService().Insert(NewCampaign(BrandA), Writer);

        var saved = Assert.Single(_w.InsertedCampaigns);
        Assert.Equal(Owner, saved.UserId);
        Assert.Equal(Writer, saved.CreatedByUserId);
        Assert.Equal(BrandA, saved.BrandId);
        Assert.Equal(AccessRoles.WRITER, result.Access?.Role);
        Assert.Equal(Owner, result.Owner?.UserId);
    }

    [Fact]
    public void Insert_ShouldStoreOwnerAsCreatedBy_WhenOwnerCreates()
    {
        _w.CampaignService().Insert(NewCampaign(BrandA), Owner);

        var saved = Assert.Single(_w.InsertedCampaigns);
        Assert.Equal(Owner, saved.UserId);
        Assert.Equal(Owner, saved.CreatedByUserId);
    }

    [Fact]
    public void Insert_ShouldThrowWriteRequired_WhenWriterCreatesOnBrandB()
    {
        var ex = Assert.Throws<ForbiddenException>(() => _w.CampaignService().Insert(NewCampaign(BrandB), Writer));

        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, ex.Code);
        Assert.Empty(_w.InsertedCampaigns);
    }

    [Fact]
    public void Insert_ShouldThrowNotFound_WhenStrangerUsesBrandA()
    {
        var ex = Assert.Throws<NotFoundException>(() => _w.CampaignService().Insert(NewCampaign(BrandA), Stranger));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
    }

    [Fact]
    public void Duplicate_ShouldKeepOwner_AndRecordWriterAsCreator()
    {
        _w.CampaignService().Duplicate(CampaignA, Writer);

        var saved = Assert.Single(_w.InsertedCampaigns);
        Assert.Equal(Owner, saved.UserId);
        Assert.Equal(Writer, saved.CreatedByUserId);
        Assert.Equal(BrandA, saved.BrandId);
    }

    [Fact]
    public void Update_ShouldNotTransferOwner_WhenWriterEdits()
    {
        _w.StoredCreatedBy = Owner;

        _w.CampaignService().Update(Edit(CampaignA, BrandA), Writer);

        var updated = Assert.Single(_w.UpdatedCampaigns);
        Assert.Equal(Owner, updated.UserId);
        Assert.Equal(Owner, updated.CreatedByUserId);
    }

    [Fact]
    public void Update_ShouldKeepTheOriginalCreator_WhenOwnerEditsACampaignCreatedByTheWriter()
    {
        _w.StoredCreatedBy = Writer;

        _w.CampaignService().Update(Edit(CampaignA, BrandA), Owner);

        var updated = Assert.Single(_w.UpdatedCampaigns);
        Assert.Equal(Owner, updated.UserId);
        Assert.Equal(Writer, updated.CreatedByUserId);
    }

    [Fact]
    public void Update_ShouldMoveCampaignToBrandB_WhenOwnerChangesBrand()
    {
        _w.CampaignService().Update(Edit(CampaignA, BrandB), Owner);

        var updated = Assert.Single(_w.UpdatedCampaigns);
        Assert.Equal(BrandB, updated.BrandId);
        Assert.Equal(Owner, updated.UserId);
    }

    [Fact]
    public void Update_ShouldThrowWriteRequired_WhenWriterMovesCampaignToBrandWithoutPermission()
    {
        var ex = Assert.Throws<ForbiddenException>(() => _w.CampaignService().Update(Edit(CampaignA, BrandB), Writer));

        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, ex.Code);
        Assert.Empty(_w.UpdatedCampaigns);
    }

    [Fact]
    public void Update_ShouldThrowWriteRequired_WhenWriterMovesCampaignFromBrandWithoutPermission()
    {
        var ex = Assert.Throws<ForbiddenException>(() => _w.CampaignService().Update(Edit(CampaignB, BrandA), Writer));

        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, ex.Code);
        Assert.Empty(_w.UpdatedCampaigns);
    }

    [Fact]
    public void Update_ShouldThrowBrandNotFound_WhenWriterMovesCampaignToABrandOfAnotherOwner()
    {
        // Writer writes on ForeignBrand (other team), but a campaign never changes owner.
        var ex = Assert.Throws<NotFoundException>(() => _w.CampaignService().Update(Edit(CampaignA, ForeignBrand), Writer));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
        Assert.Empty(_w.UpdatedCampaigns);
    }

    [Fact]
    public void Writer_ShouldLoseWriteImmediately_WhenPermissionIsRevoked()
    {
        var service = _w.CampaignService();
        service.Update(Edit(CampaignA, BrandA), Writer);

        _w.Grants.Remove((BrandA, Writer));

        var ex = Assert.Throws<ForbiddenException>(() => service.Update(Edit(CampaignA, BrandA), Writer));
        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, ex.Code);
        // Still a reader of the team.
        Assert.NotNull(service.GetById(CampaignA, Writer));
    }

    [Fact]
    public void Writer_ShouldLoseAccessImmediately_WhenRemovedFromTheTeam()
    {
        var service = _w.CampaignService();
        Assert.NotNull(service.GetById(CampaignA, Writer));

        _w.Memberships.Remove((Owner, Writer));

        Assert.Throws<NotFoundException>(() => service.GetById(CampaignA, Writer));
        Assert.Throws<NotFoundException>(() => service.Update(Edit(CampaignA, BrandA), Writer));
    }

    [Fact]
    public void Reader_ShouldGainWriteImmediately_WhenPermissionIsGranted()
    {
        var service = _w.CampaignService();
        Assert.Throws<ForbiddenException>(() => service.Update(Edit(CampaignB, BrandB), Reader));

        _w.Grants.Add((BrandB, Reader));

        service.Update(Edit(CampaignB, BrandB), Reader);
        Assert.Single(_w.UpdatedCampaigns);
    }

    [Fact]
    public void BrandUpdate_ShouldBeAllowed_ForWriterOnBrandA_AndRefusedOnBrandB()
    {
        var service = _w.BrandService();

        service.Update(new BrandSaveInfo { BrandId = BrandA, Name = "Marca A nova" }, Writer);
        var ex = Assert.Throws<ForbiddenException>(() => service.Update(new BrandSaveInfo { BrandId = BrandB, Name = "X" }, Writer));

        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, ex.Code);
    }

    [Theory]
    [InlineData(BrandA)]
    [InlineData(BrandB)]
    public void BrandDelete_ShouldThrowOwnerRequired_ForWriter(long brandId)
    {
        var ex = Assert.Throws<ForbiddenException>(() => _w.BrandService().Delete(brandId, Writer));

        Assert.Equal(AccessCodes.ACCESS_OWNER_REQUIRED, ex.Code);
        _w.BrandRepository.Verify(r => r.Delete(It.IsAny<long>()), Times.Never);
        _w.PermissionRepository.Verify(r => r.DeleteByBrand(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void BrandDelete_ShouldDeleteTheWritePermissionsOfTheBrand_WhenOwnerDeletes()
    {
        _w.BrandRepository.Setup(r => r.CountCampaigns(BrandB)).Returns(0);

        _w.BrandService().Delete(BrandB, Owner);

        _w.BrandRepository.Verify(r => r.Delete(BrandB), Times.Once);
        _w.PermissionRepository.Verify(r => r.DeleteByBrand(BrandB), Times.Once);
    }

    [Fact]
    public void BrandDelete_ShouldKeepPermissions_WhenBrandHasCampaigns()
    {
        _w.BrandRepository.Setup(r => r.CountCampaigns(BrandA)).Returns(1);

        var ex = Assert.Throws<ConflictException>(() => _w.BrandService().Delete(BrandA, Owner));

        Assert.Equal(BrandCodes.BRAND_HAS_CAMPAIGNS, ex.Code);
        _w.PermissionRepository.Verify(r => r.DeleteByBrand(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void BrandGet_ShouldExposeWriterAccess_OnBrandA_AndReaderOnBrandB()
    {
        var service = _w.BrandService();

        Assert.Equal(AccessRoles.WRITER, service.Get(BrandA, Writer).Access?.Role);
        Assert.Equal(AccessRoles.READER, service.Get(BrandB, Writer).Access?.Role);
    }
}
