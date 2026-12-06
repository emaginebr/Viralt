using FluentValidation;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class CampaignEntryService : ICampaignEntryService
{
    public const string ENTRY_NOT_FOUND = "Ação não encontrada";
    public const string INVALID_ENTRY = "Método de pontuar inválido";

    private readonly ICampaignEntryRepository<CampaignEntry> _repository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IValidator<CampaignEntryDefinitionInfo> _validator;

    public CampaignEntryService(
        ICampaignEntryRepository<CampaignEntry> repository,
        ICampaignRepository<Campaign> campaignRepository,
        IValidator<CampaignEntryDefinitionInfo> validator)
    {
        _repository = repository;
        _campaignRepository = campaignRepository;
        _validator = validator;
    }

    public CampaignEntryDefinitionInfo Insert(CampaignEntryDefinitionInfo dto, long userId)
    {
        // Ownership first: a foreign campaign answers 404 before any validation detail leaks.
        var campaign = _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        Validate(dto, campaign);

        var model = WithDefaultIcon(MapToModel(dto));
        model.EntryId = 0;
        return MapToDto(_repository.Insert(model));
    }

    public CampaignEntryDefinitionInfo Update(CampaignEntryDefinitionInfo dto, long userId)
    {
        GetOwnedEntry(dto.EntryId, userId);
        // The target campaign must be owned as well (an entry cannot be moved to another organizer).
        var campaign = _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        Validate(dto, campaign);
        return MapToDto(_repository.Update(WithDefaultIcon(MapToModel(dto))));
    }

    private static CampaignEntry WithDefaultIcon(CampaignEntry model)
    {
        if (string.IsNullOrWhiteSpace(model.Icon) && model.EntryType == (int)EntryActionType.VisitPage)
            model.Icon = EntryActionTypes.VISIT_PAGE_ICON;
        return model;
    }

    /// <summary>
    /// Trims the free-text fields and applies <see cref="CampaignEntryValidator"/> plus the rules
    /// that need the campaign (AddToCalendar end). HTTP 400 on failure. <c>entryValue</c> is not
    /// trimmed: a secret code with surrounding spaces is refused by the validator.
    /// </summary>
    private void Validate(CampaignEntryDefinitionInfo dto, Campaign campaign)
    {
        dto.Title = dto.Title?.Trim();
        dto.TargetUrl = NullIfBlank(dto.TargetUrl);
        dto.EntryLabel = NullIfBlank(dto.EntryLabel);
        dto.Instructions = NullIfBlank(dto.Instructions);

        var errors = _validator.Validate(dto).Errors.Select(e => e.ErrorMessage).ToList();
        if (!CampaignEntryValidator.HasCalendarEnd(dto.EntryType, dto.EventEndAt, campaign?.EndTime))
            errors.Add(CampaignEntryValidator.EVENT_END_REQUIRED);

        if (errors.Count > 0)
            throw new DomainValidationException(INVALID_ENTRY, errors.Distinct());
    }

    private static string NullIfBlank(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Entry definitions of an owned campaign, ordered by <c>sortOrder</c>, with the private
    /// <c>entryValue</c> (secret code) that the builder needs to edit and that GraphQL never exposes.
    /// </summary>
    public List<CampaignEntryDefinitionInfo> ListByCampaign(long campaignId, long userId)
    {
        _campaignRepository.GetOwnedCampaign(campaignId, userId);
        return _repository.ListEntries(campaignId)
            .OrderBy(e => e.SortOrder)
            .ThenBy(e => e.EntryId)
            .Select(MapToDto)
            .ToList();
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
            UnlockAfterPoints = model.UnlockAfterPoints,
            EntryLabel = model.EntryLabel,
            EntryValue = model.EntryValue,
            SortOrder = model.SortOrder,
            Icon = model.Icon,
            Instructions = model.Instructions,
            RequireVerification = model.RequireVerification,
            TargetUrl = model.TargetUrl,
            ExternalProvider = model.ExternalProvider,
            ExternalEntryId = model.ExternalEntryId,
            EventStartAt = model.EventStartAt,
            EventEndAt = model.EventEndAt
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
        UnlockAfterPoints = dto.UnlockAfterPoints,
        EntryLabel = dto.EntryLabel,
        EntryValue = dto.EntryValue,
        SortOrder = dto.SortOrder,
        Icon = dto.Icon,
        Instructions = dto.Instructions,
        RequireVerification = dto.RequireVerification,
        TargetUrl = dto.TargetUrl,
        ExternalProvider = dto.ExternalProvider,
        ExternalEntryId = dto.ExternalEntryId,
        EventStartAt = dto.EventStartAt.HasValue ? DbClock.ToDb(dto.EventStartAt.Value) : null,
        EventEndAt = dto.EventEndAt.HasValue ? DbClock.ToDb(dto.EventEndAt.Value) : null
    };
}
