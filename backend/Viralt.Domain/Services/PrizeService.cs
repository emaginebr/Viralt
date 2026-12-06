using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class PrizeService : IPrizeService
{
    public const string PRIZE_NOT_FOUND = "Prêmio não encontrado";

    private readonly IPrizeRepository<Prize> _repository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IImageAppService _imageAppService;
    private readonly ICampaignImageCleanupService _imageCleanup;

    public PrizeService(
        IPrizeRepository<Prize> repository,
        ICampaignRepository<Campaign> campaignRepository,
        IImageAppService imageAppService,
        ICampaignImageCleanupService imageCleanup)
    {
        _repository = repository;
        _campaignRepository = campaignRepository;
        _imageAppService = imageAppService;
        _imageCleanup = imageCleanup;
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
        // data-model §4: a new prize has no stored image to keep.
        CampaignImageRules.ValidateIncoming(dto.Image, null, userId);
        var model = MapToModel(dto);
        var saved = _repository.Insert(model);
        return MapToDto(saved);
    }

    public PrizeInfo Update(PrizeUpdateInfo dto, long userId)
    {
        var existing = GetOwnedPrize(dto.PrizeId, userId);
        // The target campaign must be owned as well (a prize cannot be moved to another organizer).
        _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        // Captured before the update: the repository overwrites the tracked entity.
        var previousImage = existing.Image;
        CampaignImageRules.ValidateIncoming(dto.Image, previousImage, userId);
        var model = MapToModel(dto);
        var updated = _repository.Update(model);

        if (!string.Equals(previousImage, updated.Image, StringComparison.Ordinal))
            _imageCleanup.DeleteUnreferenced(new[] { previousImage });
        return MapToDto(updated);
    }

    public void Delete(long prizeId, long userId)
    {
        var image = GetOwnedPrize(prizeId, userId).Image;
        _repository.Delete(prizeId);
        _imageCleanup.DeleteUnreferenced(new[] { image });
    }

    private Prize GetOwnedPrize(long prizeId, long userId)
    {
        var prize = _repository.GetById(prizeId);
        if (prize == null || !_campaignRepository.IsOwnedBy(prize.CampaignId, userId))
            throw new NotFoundException(PRIZE_NOT_FOUND);
        return prize;
    }

    private PrizeInfo MapToDto(Prize model)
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
            MinEntriesRequired = model.MinEntriesRequired ?? 0,
            ImageUrl = ResolveImageUrl(model.Image)
        };
    }

    /// <summary>Key or legacy link → public URL; empty → null (feature 007, research R3).</summary>
    private string ResolveImageUrl(string value)
    {
        var url = _imageAppService.GetImageUrl(value);
        return string.IsNullOrEmpty(url) ? null : url;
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
