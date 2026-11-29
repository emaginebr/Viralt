using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Auth;
using Viralt.DTO.Campaign;
using Viralt.DTO.Client;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Development seed (T040): demo organizer, a published campaign (slug <c>demo</c>) with 2 prizes
/// and 3 entries, 3 participants, 1 pending submission and 1 winner. Each part is created only
/// when missing, so the seed is idempotent. Only <c>Program --seed</c> calls it, and only in
/// Development; the credentials below are fictitious and local-only.
/// </summary>
public class DevSeedService : IDevSeedService
{
    public const string DEMO_EMAIL = "demo@viralt.local";
    public const string DEMO_PASSWORD = "Demo1234!";
    public const string DEMO_NAME = "Organizador Demo";
    public const string DEMO_SLUG = "demo";

    private static readonly (string Title, string Description, int Quantity)[] PRIZES =
    {
        ("Fone de ouvido sem fio", "Fone bluetooth com cancelamento de ruído.", 1),
        ("Vale-presente de R$ 100", "Vale-presente para usar na loja parceira.", 3)
    };

    private static readonly (string Title, int EntryType, int Entries, string Url)[] ENTRIES =
    {
        ("Visite nosso site", 1, 1, "https://example.com"),
        ("Siga no Instagram", 2, 2, "https://instagram.com/example"),
        ("Indique um amigo", 3, 3, null)
    };

    private static readonly (string Name, string Email, int TotalEntries)[] PARTICIPANTS =
    {
        ("Ana Souza", "ana@demo.viralt.local", 6),
        ("Bruno Lima", "bruno@demo.viralt.local", 3),
        ("Carla Dias", "carla@demo.viralt.local", 1)
    };

    private readonly IAuthService _authService;
    private readonly IUserRepository<User> _userRepository;
    private readonly ICampaignService _campaignService;
    private readonly IPrizeService _prizeService;
    private readonly ICampaignEntryRepository<CampaignEntry> _campaignEntryRepository;
    private readonly ICampaignEntryService _campaignEntryService;
    private readonly IClientService _clientService;
    private readonly ISubmissionService _submissionService;
    private readonly IWinnerService _winnerService;

    public DevSeedService(
        IAuthService authService,
        IUserRepository<User> userRepository,
        ICampaignService campaignService,
        IPrizeService prizeService,
        ICampaignEntryRepository<CampaignEntry> campaignEntryRepository,
        ICampaignEntryService campaignEntryService,
        IClientService clientService,
        ISubmissionService submissionService,
        IWinnerService winnerService)
    {
        _authService = authService;
        _userRepository = userRepository;
        _campaignService = campaignService;
        _prizeService = prizeService;
        _campaignEntryRepository = campaignEntryRepository;
        _campaignEntryService = campaignEntryService;
        _clientService = clientService;
        _submissionService = submissionService;
        _winnerService = winnerService;
    }

    public async Task<DevSeedResult> SeedAsync()
    {
        var userId = await EnsureUserAsync();
        var campaign = EnsureCampaign(userId);
        var campaignId = campaign.CampaignId;

        var prizes = _prizeService.ListByCampaign(campaignId, userId).ToList();
        foreach (var prize in PRIZES.Skip(prizes.Count))
        {
            _prizeService.Insert(new PrizeInsertInfo
            {
                CampaignId = campaignId,
                Title = prize.Title,
                Description = prize.Description,
                Quantity = prize.Quantity,
                PrizeType = "1",
                SortOrder = Array.IndexOf(PRIZES, prize)
            }, userId);
        }

        var entries = _campaignEntryRepository.ListEntries(campaignId).ToList();
        foreach (var entry in ENTRIES.Skip(entries.Count))
        {
            _campaignEntryService.Insert(new CampaignEntryDefinitionInfo
            {
                CampaignId = campaignId,
                Title = entry.Title,
                EntryType = entry.EntryType,
                Entries = entry.Entries,
                TargetUrl = entry.Url,
                SortOrder = Array.IndexOf(ENTRIES, entry)
            }, userId);
        }

        foreach (var participant in PARTICIPANTS)
        {
            if (_clientService.GetByEmail(campaignId, participant.Email) != null)
                continue;
            var created = _clientService.Insert(new ClientInfo
            {
                CampaignId = campaignId,
                Token = Guid.NewGuid().ToString("N"),
                Name = participant.Name,
                Email = participant.Email,
                Status = 1,
                EmailVerified = true
            });
            created.TotalEntries = participant.TotalEntries;
            _clientService.Update(created);
        }

        var clients = _clientService.ListByCampaign(campaignId, userId);

        if (!_submissionService.ListByCampaign(campaignId, userId).Any())
        {
            var author = clients.First(c => c.Email == PARTICIPANTS[1].Email);
            _submissionService.Submit(new SubmissionInsertInfo
            {
                CampaignId = campaignId,
                ClientId = author.ClientId,
                FileUrl = "https://placehold.co/600x400.png",
                FileType = 1,
                Caption = "Minha foto para o concurso"
            });
        }

        if (!_winnerService.ListByCampaign(campaignId, userId).Any())
            // Leaderboard method: deterministic, picks the participant with most entries (Ana).
            _winnerService.DrawWinners(campaignId, 1, 2, userId);

        clients = _clientService.ListByCampaign(campaignId, userId);
        campaign = _campaignService.GetById(campaignId, userId);
        campaign.TotalParticipants = clients.Count;
        campaign.TotalEntries = clients.Sum(c => c.TotalEntries);
        _campaignService.Update(campaign, userId);

        return new DevSeedResult
        {
            UserId = userId,
            CampaignId = campaignId,
            CampaignSlug = campaign.Slug,
            Prizes = _prizeService.ListByCampaign(campaignId, userId).Count(),
            Entries = _campaignEntryRepository.ListEntries(campaignId).Count(),
            Participants = clients.Count,
            Submissions = _submissionService.ListByCampaign(campaignId, userId).Count(),
            Winners = _winnerService.ListByCampaign(campaignId, userId).Count()
        };
    }

    private async Task<long> EnsureUserAsync()
    {
        var existing = await _userRepository.GetByEmailAsync(User.NormalizeEmail(DEMO_EMAIL));
        if (existing != null)
            return existing.UserId;

        var result = await _authService.RegisterAsync(new RegisterInfo
        {
            Name = DEMO_NAME,
            Email = DEMO_EMAIL,
            Password = DEMO_PASSWORD
        });
        return result.User.UserId;
    }

    private CampaignInfo EnsureCampaign(long userId)
    {
        var existing = _campaignService.GetBySlug(DEMO_SLUG);
        if (existing != null)
        {
            if (existing.UserId != userId)
                throw new ConflictException(
                    $"Já existe uma campanha com o slug '{DEMO_SLUG}' de outro organizador; remova-a antes de rodar o seed.");
            return existing;
        }

        var now = DbClock.UtcNow();
        return _campaignService.Insert(new CampaignInfo
        {
            Title = "Sorteio Demo do Viralt",
            Description = "Campanha de demonstração criada pelo seed de desenvolvimento.",
            Slug = DEMO_SLUG,
            Status = 2,
            IsPublished = true,
            StartTime = now.AddDays(-1),
            EndTime = now.AddDays(30),
            NameRequired = true,
            EmailRequired = true,
            WinnerCount = 1,
            EntryType = "1",
            Language = "pt"
        }, userId);
    }
}
