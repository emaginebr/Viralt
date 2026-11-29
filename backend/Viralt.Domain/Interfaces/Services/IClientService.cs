using Viralt.DTO.Client;

namespace Viralt.Domain.Interfaces.Services;

public interface IClientService
{
    // Participant (public) flows: identified by the secret token or by the campaign.
    ClientInfo Insert(ClientInfo client);
    ClientInfo Update(ClientInfo client);
    ClientInfo GetById(long clientId);
    ClientInfo GetByToken(string token);
    ClientInfo GetByReferralToken(long campaignId, string referralToken);
    ClientInfo GetByEmail(long campaignId, string email);

    // Organizer flows: scoped to the campaigns of userId (claim sub), "not found" otherwise.
    List<ClientInfo> ListByCampaign(long campaignId, long userId);
    ClientInfo Disqualify(long clientId, long userId);
    void Delete(long clientId, long userId);
}
