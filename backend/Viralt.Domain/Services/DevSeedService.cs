using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Auth;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.DTO.Client;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Development seed (T040): demo organizer, the brand "Demo" (website and Instagram, feature 014), a
/// published campaign (slug <c>demo</c>) of that brand with 2 prizes
/// and 3 "Visitar página" entry methods (T1 mandatory, T2 daily, T3 unlocked after 4 points),
/// 3 participants, 1 pending submission and 1 winner. Each part is created only when missing, so
/// the seed is idempotent; entry methods of older seeds are replaced by the current ones. Only <c>Program --seed</c> calls it, and only in
/// Development; the credentials below are fictitious and local-only.
/// </summary>
public class DevSeedService : IDevSeedService
{
    public const string DEMO_EMAIL = "demo@viralt.local";
    public const string DEMO_PASSWORD = "Demo1234!";
    public const string DEMO_NAME = "Organizador Demo";
    public const string DEMO_SLUG = "demo";
    public const string DEMO_BRAND_NAME = "Demo";
    public const string DEMO_BRAND_WEBSITE = "https://example.com";
    public const string DEMO_BRAND_INSTAGRAM = "https://www.instagram.com/viralt/";

    private static readonly (string Title, string Description, int Quantity)[] PRIZES =
    {
        ("Fone de ouvido sem fio", "Fone bluetooth com cancelamento de ruído.", 1),
        ("Vale-presente de R$ 100", "Vale-presente para usar na loja parceira.", 3)
    };

    /// <summary>Url null = the entry uses the brand website (<c>useBrandProfile</c>, feature 014).</summary>
    private static readonly (string Title, int Entries, bool Mandatory, bool Daily, int UnlockAfterPoints, string Url)[] ENTRIES =
    {
        ("Visite nosso site", 2, true, false, 0, null),
        ("Confira a novidade do dia", 1, false, true, 0, "https://example.com/novidades"),
        ("Conheça nossa loja", 5, false, false, 4, "https://example.com/loja")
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
    private readonly IBrandService _brandService;

    public DevSeedService(
        IAuthService authService,
        IUserRepository<User> userRepository,
        ICampaignService campaignService,
        IPrizeService prizeService,
        ICampaignEntryRepository<CampaignEntry> campaignEntryRepository,
        ICampaignEntryService campaignEntryService,
        IClientService clientService,
        ISubmissionService submissionService,
        IWinnerService winnerService,
        IBrandService brandService)
    {
        _brandService = brandService;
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
        var brandId = EnsureBrand(userId);
        var campaign = EnsureCampaign(userId, brandId);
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

        EnsureEntries(campaignId, userId);

        // Created as a draft: publishing requires at least one entry method.
        if (!campaign.IsPublished)
        {
            campaign = _campaignService.GetById(campaignId, userId);
            campaign.IsPublished = true;
            campaign = _campaignService.Update(campaign, userId);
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
        {
            // Demo accounts of older seeds may be unconfirmed: creating campaigns requires a confirmed e-mail.
            if (!existing.EmailConfirmed)
            {
                existing.EmailConfirmedAt = existing.CreatedAt;
                await _userRepository.UpdateAsync(existing);
            }
            return existing.UserId;
        }

        var result = await _authService.RegisterAsync(new RegisterInfo
        {
            Name = DEMO_NAME,
            Email = DEMO_EMAIL,
            Password = DEMO_PASSWORD
        });

        // Feature 010: the demo account starts with a confirmed e-mail (no panel notice); creating
        // campaigns requires it.
        var created = await _userRepository.GetByIdAsync(result.User.UserId);
        if (created != null && !created.EmailConfirmed)
        {
            created.EmailConfirmedAt = created.CreatedAt;
            await _userRepository.UpdateAsync(created);
        }
        return result.User.UserId;
    }

    /// <summary>
    /// Leaves the demo campaign with exactly the <see cref="ENTRIES"/> (VisitPage). Entries of
    /// older seeds (Instagram, referral...) are deleted; their completions are kept (entry_id NULL).
    /// </summary>
    private void EnsureEntries(long campaignId, long userId)
    {
        var existing = _campaignEntryRepository.ListEntries(campaignId).ToList();
        var visitPage = (int)EntryActionType.VisitPage;

        foreach (var stale in existing.Where(e => e.EntryType != visitPage || !ENTRIES.Any(d => d.Title == e.Title)))
            _campaignEntryService.Delete(stale.EntryId, userId);

        for (var i = 0; i < ENTRIES.Length; i++)
        {
            var definition = ENTRIES[i];
            var current = existing.FirstOrDefault(e => e.EntryType == visitPage && e.Title == definition.Title);
            var dto = new CampaignEntryDefinitionInfo
            {
                EntryId = current?.EntryId ?? 0,
                CampaignId = campaignId,
                EntryType = visitPage,
                Title = definition.Title,
                Entries = definition.Entries,
                Mandatory = definition.Mandatory,
                Daily = definition.Daily,
                UnlockAfterPoints = definition.UnlockAfterPoints,
                TargetUrl = definition.Url,
                UseBrandProfile = definition.Url == null,
                SortOrder = i
            };

            if (current == null)
                _campaignEntryService.Insert(dto, userId);
            else
                _campaignEntryService.Update(dto, userId);
        }
    }

    /// <summary>
    /// Brand of the demo campaign: the brand it already has (e.g. created by the Brands migration) or
    /// the brand "Demo", created when missing. Either way it ends with the website and the Instagram
    /// profile used by the demo entries.
    /// </summary>
    private long EnsureBrand(long userId)
    {
        var campaign = _campaignService.GetBySlug(DEMO_SLUG);
        var brands = _brandService.List(userId).Brands;
        var brand = campaign?.UserId == userId && campaign.BrandId.HasValue
            ? brands.FirstOrDefault(b => b.BrandId == campaign.BrandId.Value)
            : brands.FirstOrDefault(b => b.Name == DEMO_BRAND_NAME);

        if (brand == null)
        {
            return _brandService.Insert(new BrandSaveInfo
            {
                Name = DEMO_BRAND_NAME,
                WebsiteUrl = DEMO_BRAND_WEBSITE,
                Profiles = new List<BrandProfileInfo>
                {
                    new() { Network = (int)BrandNetwork.Instagram, Url = DEMO_BRAND_INSTAGRAM }
                }
            }, userId).BrandId;
        }

        var hasInstagram = brand.Profiles.Any(p => p.Network == (int)BrandNetwork.Instagram);
        if (!string.IsNullOrWhiteSpace(brand.WebsiteUrl) && hasInstagram)
            return brand.BrandId;

        var profiles = brand.Profiles.ToList();
        if (!hasInstagram)
            profiles.Add(new BrandProfileInfo { Network = (int)BrandNetwork.Instagram, Url = DEMO_BRAND_INSTAGRAM });
        return _brandService.Update(new BrandSaveInfo
        {
            BrandId = brand.BrandId,
            Name = brand.Name,
            LogoImage = brand.LogoImage,
            WebsiteUrl = string.IsNullOrWhiteSpace(brand.WebsiteUrl) ? DEMO_BRAND_WEBSITE : brand.WebsiteUrl,
            ContactEmail = brand.ContactEmail,
            ShowContactEmail = brand.ShowContactEmail,
            Profiles = profiles
        }, userId).BrandId;
    }

    private CampaignInfo EnsureCampaign(long userId, long brandId)
    {
        var existing = _campaignService.GetBySlug(DEMO_SLUG);
        if (existing != null)
        {
            if (existing.UserId != userId)
                throw new ConflictException(
                    $"Já existe uma campanha com o slug '{DEMO_SLUG}' de outro organizador; remova-a antes de rodar o seed.");
            // Campaigns of older seeds may have no brand: a legacy campaign can get one at any time.
            if (existing.BrandId == null)
            {
                var current = _campaignService.GetById(existing.CampaignId, userId);
                current.BrandId = brandId;
                existing = _campaignService.Update(current, userId);
            }
            return existing;
        }

        var now = DbClock.UtcNow();
        return _campaignService.Insert(new CampaignInfo
        {
            Title = "Sorteio Demo do Viralt",
            Description = "Campanha de demonstração criada pelo seed de desenvolvimento.",
            Slug = DEMO_SLUG,
            Status = 2,
            IsPublished = false,
            StartTime = now.AddDays(-1),
            EndTime = now.AddDays(30),
            NameRequired = true,
            EmailRequired = true,
            WinnerCount = 1,
            EntryType = "1",
            Language = "pt",
            BrandId = brandId
        }, userId);
    }
}
