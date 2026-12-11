using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Access;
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
    private readonly IAccessService _access;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public PrizeService(
        IPrizeRepository<Prize> repository,
        ICampaignRepository<Campaign> campaignRepository,
        IImageAppService imageAppService,
        ICampaignImageCleanupService imageCleanup,
        IAccessService access = null)
    {
        _repository = repository;
        _campaignRepository = campaignRepository;
        _imageAppService = imageAppService;
        _imageCleanup = imageCleanup;
        _access = access ?? AccessService.OwnerOnly(campaignRepository);
    }

    public PrizeInfo GetById(long prizeId, long userId)
    {
        return MapToDto(GetPrize(prizeId, userId, AccessLevel.Read).Prize);
    }

    public IEnumerable<PrizeInfo> ListByCampaign(long campaignId, long userId)
    {
        _access.GetCampaign(campaignId, userId, AccessLevel.Read);
        return _repository.ListByCampaign(campaignId).Select(MapToDto).ToList();
    }

    public PrizeInfo Insert(PrizeInsertInfo dto, long userId)
    {
        var campaign = _access.GetCampaign(dto.CampaignId, userId, AccessLevel.Write);
        // data-model §4: a new prize has no stored image to keep. Keys live in the folder of the campaign
        // owner (feature 016, research R4), also when a team member uploads them.
        CampaignImageRules.ValidateIncoming(dto.Image, null, campaign.UserId);
        var model = MapToModel(dto);
        var saved = _repository.Insert(model);
        return MapToDto(saved);
    }

    public PrizeInfo Update(PrizeUpdateInfo dto, long userId)
    {
        var (existing, _) = GetPrize(dto.PrizeId, userId, AccessLevel.Write);
        // The target campaign must be writable as well (a prize cannot be moved to another organizer).
        var campaign = _access.GetCampaign(dto.CampaignId, userId, AccessLevel.Write);
        // Captured before the update: the repository overwrites the tracked entity.
        var previousImage = existing.Image;
        CampaignImageRules.ValidateIncoming(dto.Image, previousImage, campaign.UserId);
        var model = MapToModel(dto);
        var updated = _repository.Update(model);

        if (!string.Equals(previousImage, updated.Image, StringComparison.Ordinal))
            _imageCleanup.DeleteUnreferenced(new[] { previousImage });
        return MapToDto(updated);
    }

    public void Delete(long prizeId, long userId)
    {
        var image = GetPrize(prizeId, userId, AccessLevel.Write).Prize.Image;
        _repository.Delete(prizeId);
        _imageCleanup.DeleteUnreferenced(new[] { image });
    }

    /// <summary>Prize with <paramref name="level"/> on its campaign; missing or no access → 404 prize.</summary>
    private (Prize Prize, Campaign Campaign) GetPrize(long prizeId, long userId, AccessLevel level)
    {
        var prize = _repository.GetById(prizeId);
        var campaign = _access.GetCampaignOf(prize?.CampaignId, userId, level, () => new NotFoundException(PRIZE_NOT_FOUND));
        return (prize, campaign);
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
