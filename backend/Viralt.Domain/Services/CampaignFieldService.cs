using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Access;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class CampaignFieldService : ICampaignFieldService
{
    public const string FIELD_NOT_FOUND = "Campo não encontrado";

    private readonly ICampaignFieldRepository<CampaignField> _repository;
    private readonly IAccessService _access;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public CampaignFieldService(
        ICampaignFieldRepository<CampaignField> repository,
        ICampaignRepository<Campaign> campaignRepository,
        IAccessService access = null)
    {
        _repository = repository;
        _access = access ?? AccessService.OwnerOnly(campaignRepository);
    }

    public CampaignFieldInfo Insert(CampaignFieldInfo dto, long userId)
    {
        _access.GetCampaign(dto.CampaignId, userId, AccessLevel.Write);
        var model = MapToModel(dto);
        model.FieldId = 0;
        return MapToDto(_repository.Insert(model));
    }

    public CampaignFieldInfo Update(CampaignFieldInfo dto, long userId)
    {
        GetOwnedField(dto.FieldId, userId);
        // The target campaign must be writable as well (a field cannot be moved to another organizer).
        _access.GetCampaign(dto.CampaignId, userId, AccessLevel.Write);
        return MapToDto(_repository.Update(MapToModel(dto)));
    }

    public void Delete(long fieldId, long userId)
    {
        GetOwnedField(fieldId, userId);
        _repository.Delete(fieldId);
    }

    private CampaignField GetOwnedField(long fieldId, long userId)
    {
        var field = _repository.GetById(fieldId);
        _access.GetCampaignOf(field?.CampaignId, userId, AccessLevel.Write, () => new NotFoundException(FIELD_NOT_FOUND));
        return field;
    }

    private static CampaignFieldInfo MapToDto(CampaignField model)
    {
        if (model == null) return null;
        return new CampaignFieldInfo
        {
            FieldId = model.FieldId,
            CampaignId = model.CampaignId,
            FieldType = model.FieldType,
            Title = model.Title,
            Required = model.Required
        };
    }

    private static CampaignField MapToModel(CampaignFieldInfo dto) => new()
    {
        FieldId = dto.FieldId,
        CampaignId = dto.CampaignId,
        FieldType = dto.FieldType,
        Title = dto.Title,
        Required = dto.Required
    };
}
