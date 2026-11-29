using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class CampaignFieldService : ICampaignFieldService
{
    public const string FIELD_NOT_FOUND = "Campo não encontrado";

    private readonly ICampaignFieldRepository<CampaignField> _repository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;

    public CampaignFieldService(
        ICampaignFieldRepository<CampaignField> repository,
        ICampaignRepository<Campaign> campaignRepository)
    {
        _repository = repository;
        _campaignRepository = campaignRepository;
    }

    public CampaignFieldInfo Insert(CampaignFieldInfo dto, long userId)
    {
        _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        var model = MapToModel(dto);
        model.FieldId = 0;
        return MapToDto(_repository.Insert(model));
    }

    public CampaignFieldInfo Update(CampaignFieldInfo dto, long userId)
    {
        GetOwnedField(dto.FieldId, userId);
        // The target campaign must be owned as well (a field cannot be moved to another organizer).
        _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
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
        if (field == null || !_campaignRepository.IsOwnedBy(field.CampaignId, userId))
            throw new NotFoundException(FIELD_NOT_FOUND);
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
