using Viralt.Domain.Utils;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Access;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class WinnerService : IWinnerService
{
    private readonly IWinnerRepository<Winner> _winnerRepository;
    private readonly IClientRepository<Client> _clientRepository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IPrizeRepository<Prize> _prizeRepository;
    private readonly IEmailNotificationService _notificationService;
    private readonly IAccessService _access;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public WinnerService(
        IWinnerRepository<Winner> winnerRepository,
        IClientRepository<Client> clientRepository,
        ICampaignRepository<Campaign> campaignRepository,
        IPrizeRepository<Prize> prizeRepository,
        IEmailNotificationService notificationService,
        IAccessService access = null)
    {
        _winnerRepository = winnerRepository;
        _clientRepository = clientRepository;
        _campaignRepository = campaignRepository;
        _prizeRepository = prizeRepository;
        _notificationService = notificationService;
        _access = access ?? AccessService.OwnerOnly(campaignRepository);
    }

    public const string WINNER_NOT_FOUND = "Ganhador não encontrado";

    public IEnumerable<WinnerInfo> DrawWinners(long campaignId, int winnerCount, int selectionMethod, long userId)
    {
        _access.GetCampaign(campaignId, userId, AccessLevel.PersonalData);

        var clients = _clientRepository.ListClients(campaignId)
            .Where(c => !c.IsDisqualified && !c.IsWinner)
            .ToList();

        if (clients.Count == 0)
            return Enumerable.Empty<WinnerInfo>();

        List<Client> selectedClients;

        switch (selectionMethod)
        {
            case 1: // Random weighted
                selectedClients = DrawWeightedRandom(clients, winnerCount);
                break;
            case 2: // Leaderboard
                selectedClients = clients
                    .OrderByDescending(c => c.TotalEntries)
                    .ThenBy(c => c.CreatedAt)
                    .Take(winnerCount)
                    .ToList();
                break;
            case 3: // Manual
                return Enumerable.Empty<WinnerInfo>();
            default:
                throw new ArgumentException($"Invalid selection method: {selectionMethod}");
        }

        var winners = new List<WinnerInfo>();

        foreach (var client in selectedClients)
        {
            var winner = new Winner
            {
                CampaignId = campaignId,
                ClientId = client.ClientId,
                SelectedAt = DbClock.UtcNow(),
                SelectionMethod = selectionMethod,
                Notified = false,
                Claimed = false
            };

            var saved = _winnerRepository.Insert(winner);

            client.IsWinner = true;
            _clientRepository.Update(client);

            winners.Add(MapToDto(saved));
        }

        return winners;
    }

    public IEnumerable<WinnerInfo> ListByCampaign(long campaignId, long userId)
    {
        _access.GetCampaign(campaignId, userId, AccessLevel.Read);
        return _winnerRepository.ListByCampaign(campaignId).Select(MapToDto).ToList();
    }

    public async Task NotifyWinnerAsync(long winnerId, long userId)
    {
        var winner = _winnerRepository.GetById(winnerId);
        _access.GetCampaignOf(winner?.CampaignId, userId, AccessLevel.PersonalData, () => new NotFoundException(WINNER_NOT_FOUND));

        var client = _clientRepository.GetById(winner.ClientId)
            ?? throw new KeyNotFoundException($"Client {winner.ClientId} not found.");

        await SendWinnerMailAsync(winner, client);
    }

    public async Task<NotifyAllResult> NotifyAllAsync(long campaignId, long userId)
    {
        _access.GetCampaign(campaignId, userId, AccessLevel.PersonalData);

        var pending = _winnerRepository.ListByCampaign(campaignId)
            .Where(w => !w.Notified)
            .ToList();

        var failures = new List<NotifyFailureInfo>();
        var notified = 0;

        foreach (var winner in pending)
        {
            Client client = null;
            try
            {
                client = _clientRepository.GetById(winner.ClientId)
                    ?? throw new KeyNotFoundException($"Client {winner.ClientId} not found.");

                if (string.IsNullOrWhiteSpace(client.Email))
                {
                    failures.Add(BuildFailure(winner, client, NoEmailReason));
                    continue;
                }

                await SendWinnerMailAsync(winner, client);
                notified++;
            }
            catch (Exception ex)
            {
                failures.Add(BuildFailure(winner, client, ex.Message));
            }
        }

        return new NotifyAllResult
        {
            Sucesso = failures.Count == 0,
            Mensagem = $"{notified} de {pending.Count} vencedores notificados",
            Erros = failures
                .Select(f => $"{f.ClientName ?? "Sem nome"} <{f.Email ?? "sem e-mail"}>: {f.Motivo}")
                .ToList(),
            Total = pending.Count,
            Notificados = notified,
            Falhas = failures
        };
    }

    private const string NoEmailReason = "Participante sem e-mail";

    /// <summary>
    /// Sends the winner e-mail (template <c>winner-notification</c>, feature 010) and marks the winner
    /// as notified only after the provider accepted it (FR-003). Any exception from the provider
    /// propagates and the winner is left untouched.
    /// </summary>
    private async Task SendWinnerMailAsync(Winner winner, Client client)
    {
        if (string.IsNullOrWhiteSpace(client.Email))
            throw new InvalidOperationException($"Client {client.ClientId} has no email address.");

        var campaign = _campaignRepository.GetById(winner.CampaignId)
            ?? throw new KeyNotFoundException($"Campaign {winner.CampaignId} not found.");
        var prize = winner.PrizeId.HasValue ? _prizeRepository.GetById(winner.PrizeId.Value) : null;

        await _notificationService.SendWinnerNotificationAsync(client, campaign, prize);

        winner.Notified = true;
        _winnerRepository.Update(winner);
    }

    private static NotifyFailureInfo BuildFailure(Winner winner, Client client, string reason) => new NotifyFailureInfo
    {
        WinnerId = winner.WinnerId,
        ClientName = client?.Name,
        Email = string.IsNullOrWhiteSpace(client?.Email) ? null : client.Email,
        Motivo = reason
    };

    private static List<Client> DrawWeightedRandom(List<Client> clients, int count)
    {
        var random = new Random();
        var selected = new List<Client>();
        var remaining = new List<Client>(clients);

        var actualCount = Math.Min(count, remaining.Count);

        for (int i = 0; i < actualCount; i++)
        {
            var totalWeight = remaining.Sum(c => Math.Max(c.TotalEntries, 1));
            var roll = random.Next(0, totalWeight);
            var cumulative = 0;

            for (int j = 0; j < remaining.Count; j++)
            {
                cumulative += Math.Max(remaining[j].TotalEntries, 1);
                if (roll < cumulative)
                {
                    selected.Add(remaining[j]);
                    remaining.RemoveAt(j);
                    break;
                }
            }
        }

        return selected;
    }

    private static WinnerInfo MapToDto(Winner model)
    {
        if (model == null) return null;
        return new WinnerInfo
        {
            WinnerId = model.WinnerId,
            CampaignId = model.CampaignId,
            ClientId = model.ClientId,
            PrizeId = model.PrizeId,
            SelectedAt = model.SelectedAt,
            SelectionMethod = model.SelectionMethod.ToString(),
            Notified = model.Notified,
            Claimed = model.Claimed,
            ClaimData = model.ClaimData
        };
    }
}
