using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class CampaignEntryService : ICampaignEntryService
{
    public const string ENTRY_NOT_FOUND = "Ação não encontrada";

    private readonly ICampaignEntryRepository<CampaignEntry> _repository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;

    public CampaignEntryService(
        ICampaignEntryRepository<CampaignEntry> repository,
        ICampaignRepository<Campaign> campaignRepository)
    {
        _repository = repository;
        _campaignRepository = campaignRepository;
    }

    public CampaignEntryDefinitionInfo Insert(CampaignEntryDefinitionInfo dto, long userId)
    {
        _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        var model = MapToModel(dto);
        model.EntryId = 0;
        return MapToDto(_repository.Insert(model));
    }

    public CampaignEntryDefinitionInfo Update(CampaignEntryDefinitionInfo dto, long userId)
    {
        GetOwnedEntry(dto.EntryId, userId);
        // The target campaign must be owned as well (an entry cannot be moved to another organizer).
        _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        return MapToDto(_repository.Update(MapToModel(dto)));
    }

    public void Reorder(IEnumerable<CampaignEntryReorderInfo> items, long userId)
    {
        // Check every item before changing anything: one foreign entry aborts the whole request.
        var pending = (items ?? Enumerable.Empty<CampaignEntryReorderInfo>())
            .Select(item => (Entry: GetOwnedEntry(item.EntryId, userId), item.SortOrder))
            .ToList();

        foreach (var (entry, sortOrder) in pending)
        {
            entry.SortOrder = sortOrder;
            _repository.Update(entry);
        }
    }

    public void Delete(long entryId, long userId)
    {
        GetOwnedEntry(entryId, userId);
        _repository.Delete(entryId);
    }

    private CampaignEntry GetOwnedEntry(long entryId, long userId)
    {
        var entry = _repository.GetById(entryId);
        if (entry == null || !_campaignRepository.IsOwnedBy(entry.CampaignId, userId))
            throw new NotFoundException(ENTRY_NOT_FOUND);
        return entry;
    }

    private static CampaignEntryDefinitionInfo MapToDto(CampaignEntry model)
    {
        if (model == null) return null;
        return new CampaignEntryDefinitionInfo
        {
            EntryId = model.EntryId,
            CampaignId = model.CampaignId,
            EntryType = model.EntryType,
            Title = model.Title,
            Entries = model.Entries,
            Daily = model.Daily,
            Mandatory = model.Mandatory,
            EntryLabel = model.EntryLabel,
            EntryValue = model.EntryValue,
            SortOrder = model.SortOrder,
            Icon = model.Icon,
            Instructions = model.Instructions,
            RequireVerification = model.RequireVerification,
            TargetUrl = model.TargetUrl,
            ExternalProvider = model.ExternalProvider,
            ExternalEntryId = model.ExternalEntryId
        };
    }

    private static CampaignEntry MapToModel(CampaignEntryDefinitionInfo dto) => new()
    {
        EntryId = dto.EntryId,
        CampaignId = dto.CampaignId,
        EntryType = dto.EntryType,
        Title = dto.Title,
        Entries = dto.Entries,
        Daily = dto.Daily,
        Mandatory = dto.Mandatory,
        EntryLabel = dto.EntryLabel,
        EntryValue = dto.EntryValue,
        SortOrder = dto.SortOrder,
        Icon = dto.Icon,
        Instructions = dto.Instructions,
        RequireVerification = dto.RequireVerification,
        TargetUrl = dto.TargetUrl,
        ExternalProvider = dto.ExternalProvider,
        ExternalEntryId = dto.ExternalEntryId
    };
}
