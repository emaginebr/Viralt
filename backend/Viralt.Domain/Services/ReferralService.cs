using Viralt.Domain.Utils;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class ReferralService : IReferralService
{
    private readonly IReferralRepository<Referral> _repository;
    private readonly IClientRepository<Client> _clientRepository;

    public ReferralService(IReferralRepository<Referral> repository, IClientRepository<Client> clientRepository)
    {
        _repository = repository;
        _clientRepository = clientRepository;
    }

    /// <summary>
    /// Records who referred whom (feature 009, research R6). No points here: the referrer is
    /// credited only through the refer-a-friend entry (<see cref="IEntryCompletionService.CreditReferral"/>),
    /// which then fills <c>entry_id</c> and <c>bonus_entries_awarded</c>.
    /// </summary>
    public ReferralInfo CreateReferral(long campaignId, long referrerClientId, long referredClientId)
    {
        var model = new Referral
        {
            CampaignId = campaignId,
            ReferrerClientId = referrerClientId,
            ReferredClientId = referredClientId,
            CreatedAt = DbClock.UtcNow(),
            BonusEntriesAwarded = 0
        };

        return MapToDto(_repository.Insert(model));
    }

    public List<ReferralInfo> ListByCampaign(long campaignId)
    {
        return _repository.ListByCampaign(campaignId).Select(MapToDto).ToList();
    }

    public List<ReferralInfo> ListByReferrer(long clientId)
    {
        return _repository.ListByReferrer(clientId).Select(MapToDto).ToList();
    }

    private static ReferralInfo MapToDto(Referral model)
    {
        if (model == null) return null;
        return new ReferralInfo
        {
            ReferralId = model.ReferralId,
            CampaignId = model.CampaignId,
            ReferrerClientId = model.ReferrerClientId,
            ReferredClientId = model.ReferredClientId,
            CreatedAt = model.CreatedAt,
            BonusEntriesAwarded = model.BonusEntriesAwarded,
            ReferrerName = model.ReferrerClient?.Name,
            ReferredName = model.ReferredClient?.Name
        };
    }
}
