using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class PrizeService : IPrizeService
{
    public const string PRIZE_NOT_FOUND = "Prêmio não encontrado";

    private readonly IPrizeRepository<Prize> _repository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;

    public PrizeService(IPrizeRepository<Prize> repository, ICampaignRepository<Campaign> campaignRepository)
    {
        _repository = repository;
        _campaignRepository = campaignRepository;
    }

    public PrizeInfo GetById(long prizeId, long userId)
    {
        return MapToDto(GetOwnedPrize(prizeId, userId));
    }

    public IEnumerable<PrizeInfo> ListByCampaign(long campaignId, long userId)
    {
        _campaignRepository.GetOwnedCampaign(campaignId, userId);
        return _repository.ListByCampaign(campaignId).Select(MapToDto).ToList();
    }

    public PrizeInfo Insert(PrizeInsertInfo dto, long userId)
    {
        _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        var model = MapToModel(dto);
        var saved = _repository.Insert(model);
        return MapToDto(saved);
    }

    public PrizeInfo Update(PrizeUpdateInfo dto, long userId)
    {
        GetOwnedPrize(dto.PrizeId, userId);
        // The target campaign must be owned as well (a prize cannot be moved to another organizer).
        _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        var model = MapToModel(dto);
        var updated = _repository.Update(model);
        return MapToDto(updated);
    }

    public void Delete(long prizeId, long userId)
    {
        GetOwnedPrize(prizeId, userId);
        _repository.Delete(prizeId);
    }

    private Prize GetOwnedPrize(long prizeId, long userId)
    {
        var prize = _repository.GetById(prizeId);
        if (prize == null || !_campaignRepository.IsOwnedBy(prize.CampaignId, userId))
            throw new NotFoundException(PRIZE_NOT_FOUND);
        return prize;
    }

    private static PrizeInfo MapToDto(Prize model)
    {
        if (model == null) return null;
        return new PrizeInfo
        {
            PrizeId = model.PrizeId,
            CampaignId = model.CampaignId,
            Title = model.Title,
            Description = model.Description,
            Image = model.Image,
            Quantity = model.Quantity,
            PrizeType = model.PrizeType.ToString(),
            CouponCode = model.CouponCode,
            SortOrder = model.SortOrder,
            MinEntriesRequired = model.MinEntriesRequired ?? 0
        };
    }

    private static Prize MapToModel(PrizeInsertInfo dto) => new()
    {
        CampaignId = dto.CampaignId,
        Title = dto.Title,
        Description = dto.Description,
        Image = dto.Image,
        Quantity = dto.Quantity,
        PrizeType = int.TryParse(dto.PrizeType, out var pt) ? pt : 0,
        CouponCode = dto.CouponCode,
        SortOrder = dto.SortOrder,
        MinEntriesRequired = dto.MinEntriesRequired
    };

    private static Prize MapToModel(PrizeUpdateInfo dto)
    {
        var model = MapToModel((PrizeInsertInfo)dto);
        model.PrizeId = dto.PrizeId;
        return model;
    }
}
