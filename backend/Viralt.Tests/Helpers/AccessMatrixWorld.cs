using FluentValidation;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Billing;
using Viralt.DTO.Campaign;
using Viralt.DTO.Storage;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Helpers;

/// <summary>
/// Feature 016 (contracts/access-matrix.md) — one account with a team, wired with the real
/// <see cref="AccessService"/> over in-memory repositories (Moq):
/// <list type="bullet">
/// <item><see cref="Owner"/> owns <see cref="BrandA"/> (<see cref="CampaignA"/>) and <see cref="BrandB"/> (<see cref="CampaignB"/>);</item>
/// <item><see cref="Writer"/> is a member with write permission on <see cref="BrandA"/> only;</item>
/// <item><see cref="Reader"/> is a member without permission;</item>
/// <item><see cref="Stranger"/> is outside the team;</item>
/// <item><see cref="OtherOwner"/> owns <see cref="ForeignBrand"/>; <see cref="Writer"/> also writes on it (other team).</item>
/// </list>
/// Children of a campaign have ids derived from it (<c>campaignId * 10 + n</c>), so every row of the
/// matrix can run against <see cref="CampaignA"/> or <see cref="CampaignB"/>. <see cref="Memberships"/> and
/// <see cref="Grants"/> are read on every check (permissions are never cached), so changing them has
/// immediate effect on the next call.
/// </summary>
public sealed class AccessMatrixWorld
{
    public const long Owner = 1;
    public const long Writer = 2;
    public const long Reader = 3;
    public const long Stranger = 4;
    public const long OtherOwner = 5;

    public const long BrandA = 10;
    public const long BrandB = 11;
    public const long ForeignBrand = 20;

    public const long CampaignA = 100;
    public const long CampaignB = 101;
    public const long ForeignCampaign = 200;

    // Child ids: campaignId * 10 + offset.
    public const int ENTRY = 1, PRIZE = 2, FIELD = 3, CLIENT = 4, CLIENT_ENTRY = 5, SUBMISSION = 6, WINNER = 7;

    public static long ChildId(long campaignId, int offset) => campaignId * 10 + offset;

    public List<(long Owner, long Member)> Memberships { get; } = new()
    {
        (Owner, Writer), (Owner, Reader), (OtherOwner, Writer)
    };

    public List<(long BrandId, long Member)> Grants { get; } = new()
    {
        (BrandA, Writer), (ForeignBrand, Writer)
    };

    public Dictionary<long, (long Owner, string Name)> BrandData { get; } = new()
    {
        [BrandA] = (Owner, "Marca A"),
        [BrandB] = (Owner, "Marca B"),
        [ForeignBrand] = (OtherOwner, "Marca alheia")
    };

    public Dictionary<long, (long Owner, long? BrandId, bool Published)> CampaignData { get; } = new()
    {
        [CampaignA] = (Owner, BrandA, false),
        [CampaignB] = (Owner, BrandB, false),
        [ForeignCampaign] = (OtherOwner, ForeignBrand, false)
    };

    /// <summary>
    /// Feature 017 — effective plan per user (missing → <see cref="DefaultPlan"/>, Business: team, MCP and
    /// unlimited campaigns, so the feature 016 matrix keeps its intent).
    /// </summary>
    public Dictionary<long, PlanDefinition> Plans { get; } = new();
    public PlanDefinition DefaultPlan { get; set; } = PlanCatalog.Business;
    public PlanDefinition PlanOf(long userId) => Plans.TryGetValue(userId, out var plan) ? plan : DefaultPlan;
    public IPlanService PlanService() => TestPlans.ServiceMock(PlanOf).Object;
    public IPlanLimitService PlanLimits() =>
        new PlanLimitService(PlanService(), CampaignRepository.Object, BrandRepository.Object, MemberRepository.Object);

    /// <summary>Creator recorded on the stored campaigns (audit, never changed by an update).</summary>
    public long? StoredCreatedBy { get; set; } = Owner;

    public Mock<IBrandRepository<Brand>> BrandRepository { get; } = new();
    public Mock<IBrandProfileRepository<BrandProfile>> BrandProfileRepository { get; } = new();
    public Mock<ICampaignRepository<Campaign>> CampaignRepository { get; } = new();
    public Mock<ITeamMemberRepository<TeamMember>> MemberRepository { get; } = new();
    public Mock<IBrandWritePermissionRepository<BrandWritePermission>> PermissionRepository { get; } = new();
    public Mock<IUserRepository<User>> UserRepository { get; } = new();
    public Mock<ICampaignEntryRepository<CampaignEntry>> EntryRepository { get; } = new();
    public Mock<IPrizeRepository<Prize>> PrizeRepository { get; } = new();
    public Mock<ICampaignFieldRepository<CampaignField>> FieldRepository { get; } = new();
    public Mock<IClientRepository<Client>> ClientRepository { get; } = new();
    public Mock<IClientEntryRepository<ClientEntry>> ClientEntryRepository { get; } = new();
    public Mock<ISubmissionRepository<Submission>> SubmissionRepository { get; } = new();
    public Mock<IVoteRepository<Vote>> VoteRepository { get; } = new();
    public Mock<IWinnerRepository<Winner>> WinnerRepository { get; } = new();
    public Mock<IImageAppService> Images { get; } = new();
    public Mock<ICampaignImageCleanupService> ImageCleanup { get; } = new();
    public Mock<IEmailNotificationService> Notifications { get; } = new();

    public List<Campaign> InsertedCampaigns { get; } = new();
    public List<Campaign> UpdatedCampaigns { get; } = new();
    public List<Brand> InsertedBrands { get; } = new();

    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    public AccessMatrixWorld()
    {
        BrandRepository.Setup(r => r.GetById(It.IsAny<long>())).Returns((long id) => NewBrand(id));
        BrandRepository.Setup(r => r.ListByUser(It.IsAny<long>()))
            .Returns((long owner) => BrandData.Where(b => b.Value.Owner == owner).Select(b => NewBrand(b.Key)).ToList());
        BrandRepository.Setup(r => r.CountCampaignsByUser(It.IsAny<long>())).Returns(new Dictionary<long, int>());
        BrandRepository.Setup(r => r.ListEntryTargets(It.IsAny<long>()))
            .Returns(Array.Empty<(long, string, int, bool, string)>());
        BrandRepository.Setup(r => r.Update(It.IsAny<Brand>())).Returns<Brand>(b => b);
        BrandRepository.Setup(r => r.Insert(It.IsAny<Brand>())).Returns<Brand>(b => { InsertedBrands.Add(b); return b; });
        BrandProfileRepository.Setup(r => r.ReplaceForBrand(It.IsAny<long>(), It.IsAny<IEnumerable<BrandProfile>>()))
            .Returns(new List<BrandProfile>());

        CampaignRepository.Setup(r => r.GetById(It.IsAny<long>())).Returns((long id) => NewCampaign(id));
        CampaignRepository.Setup(r => r.Insert(It.IsAny<Campaign>()))
            .Returns<Campaign>(c => { c.CampaignId = 999; InsertedCampaigns.Add(c); return c; });
        CampaignRepository.Setup(r => r.Update(It.IsAny<Campaign>()))
            .Returns<Campaign>(c => { UpdatedCampaigns.Add(c); return c; });
        CampaignRepository.Setup(r => r.ListIdsWithParticipants(It.IsAny<long>())).Returns(new HashSet<long>());

        MemberRepository.Setup(r => r.Exists(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long owner, long member) => Memberships.Contains((owner, member)));
        MemberRepository.Setup(r => r.ListOwnerIdsByMember(It.IsAny<long>()))
            .Returns((long member) => Memberships.Where(m => m.Member == member).Select(m => m.Owner).ToList());
        PermissionRepository.Setup(r => r.Exists(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long brandId, long member) => Grants.Contains((brandId, member)));

        UserRepository.Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync((long id) => new User
            {
                UserId = id, Name = $"Usuário {id}", Email = $"u{id}@viralt.test", EmailConfirmedAt = new DateTime(2026, 1, 1)
            });

        // A published campaign needs at least one entry method (secret code: no URL, no calendar end).
        EntryRepository.Setup(r => r.ListEntries(It.IsAny<long>()))
            .Returns((long campaignId) => new List<CampaignEntry>
            {
                new() { EntryId = ChildId(campaignId, ENTRY), CampaignId = campaignId, EntryType = (int)EntryActionType.SecretCode, Title = "Código", Entries = 1 }
            });
        EntryRepository.Setup(r => r.GetById(It.IsAny<long>()))
            .Returns((long id) => ChildOf(id, ENTRY) is long c
                ? new CampaignEntry { EntryId = id, CampaignId = c, EntryType = (int)EntryActionType.SecretCode, Title = "Código", Entries = 3 }
                : null);
        EntryRepository.Setup(r => r.Insert(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        EntryRepository.Setup(r => r.Update(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        EntryRepository.Setup(r => r.CountCompletionsByStatus(It.IsAny<long>()))
            .Returns(Array.Empty<(long, int, int)>());
        EntryRepository.Setup(r => r.SummarizeApprovedCompletions(It.IsAny<long>()))
            .Returns(Array.Empty<(long, int, long, int)>());

        PrizeRepository.Setup(r => r.GetById(It.IsAny<long>()))
            .Returns((long id) => ChildOf(id, PRIZE) is long c ? new Prize { PrizeId = id, CampaignId = c, Title = "Prêmio" } : null);
        PrizeRepository.Setup(r => r.Insert(It.IsAny<Prize>())).Returns<Prize>(p => p);
        PrizeRepository.Setup(r => r.Update(It.IsAny<Prize>())).Returns<Prize>(p => p);

        FieldRepository.Setup(r => r.GetById(It.IsAny<long>()))
            .Returns((long id) => ChildOf(id, FIELD) is long c ? new CampaignField { FieldId = id, CampaignId = c, Title = "Cidade" } : null);
        FieldRepository.Setup(r => r.Insert(It.IsAny<CampaignField>())).Returns<CampaignField>(f => f);
        FieldRepository.Setup(r => r.Update(It.IsAny<CampaignField>())).Returns<CampaignField>(f => f);

        ClientRepository.Setup(r => r.GetById(It.IsAny<long>()))
            .Returns((long id) => ChildOf(id, CLIENT) is long c
                ? new Client { ClientId = id, CampaignId = c, Name = "Ana", Email = "ana@example.com", TotalEntries = 2 }
                : null);
        ClientRepository.Setup(r => r.ListClients(It.IsAny<long>()))
            .Returns((long c) => new List<Client> { new() { ClientId = ChildId(c, CLIENT), CampaignId = c, Name = "Ana", Email = "ana@example.com", TotalEntries = 2 } });
        ClientRepository.Setup(r => r.Update(It.IsAny<Client>())).Returns<Client>(c => c);
        ClientRepository.Setup(r => r.ListCreatedAtByCampaign(It.IsAny<long>())).Returns(new List<DateTime>());

        ClientEntryRepository.Setup(r => r.GetById(It.IsAny<long>()))
            .Returns((long id) => ChildOf(id, CLIENT_ENTRY) is long c
                ? new ClientEntry
                {
                    ClientEntryId = id, ClientId = ChildId(c, CLIENT), EntryId = ChildId(c, ENTRY),
                    FileKey = $"submissions/{c}/arquivo.png", FileContentType = "image/png", Status = ClientEntryStatus.PENDING
                }
                : null);
        ClientEntryRepository.Setup(r => r.UpdateAndCredit(It.IsAny<ClientEntry>(), It.IsAny<int>())).Returns<ClientEntry, int>((e, _) => e);
        ClientEntryRepository.Setup(r => r.Update(It.IsAny<ClientEntry>())).Returns<ClientEntry>(e => e);
        ClientEntryRepository.Setup(r => r.ListAnswersByCampaignAsync(It.IsAny<long>(), It.IsAny<IReadOnlyCollection<int>>()))
            .ReturnsAsync(new List<ClientEntry>());
        ClientEntryRepository.Setup(r => r.ListByCampaignAndTypesAsync(It.IsAny<long>(), It.IsAny<IReadOnlyCollection<int>>()))
            .ReturnsAsync(new List<ClientEntry>());

        SubmissionRepository.Setup(r => r.GetById(It.IsAny<long>()))
            .Returns((long id) => ChildOf(id, SUBMISSION) is long c ? new Submission { SubmissionId = id, CampaignId = c } : null);
        SubmissionRepository.Setup(r => r.Update(It.IsAny<Submission>())).Returns<Submission>(s => s);

        WinnerRepository.Setup(r => r.GetById(It.IsAny<long>()))
            .Returns((long id) => ChildOf(id, WINNER) is long c ? new Winner { WinnerId = id, CampaignId = c, ClientId = ChildId(c, CLIENT) } : null);
        WinnerRepository.Setup(r => r.ListByCampaign(It.IsAny<long>()))
            .Returns((long c) => new List<Winner> { new() { WinnerId = ChildId(c, WINNER), CampaignId = c, ClientId = ChildId(c, CLIENT) } });
        WinnerRepository.Setup(r => r.Insert(It.IsAny<Winner>())).Returns<Winner>(w => w);
        WinnerRepository.Setup(r => r.Update(It.IsAny<Winner>())).Returns<Winner>(w => w);

        Images.Setup(i => i.GetImageUrl(It.IsAny<string>()))
            .Returns<string>(key => string.IsNullOrEmpty(key) ? null : "https://cdn.viralt.test/" + key);
        Images.Setup(i => i.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new StoredFileResult { Content = new MemoryStream(new byte[] { 1 }), ContentType = "application/octet-stream" });
    }

    /// <summary>Campaign of a child id (<c>campaignId * 10 + offset</c>) when that campaign exists.</summary>
    private long? ChildOf(long id, int offset) =>
        id % 10 == offset && CampaignData.ContainsKey(id / 10) ? id / 10 : null;

    private Brand NewBrand(long id) => BrandData.TryGetValue(id, out var b)
        ? new Brand { BrandId = id, UserId = b.Owner, Name = b.Name, Slug = b.Name.ToLowerInvariant().Replace(' ', '-'), Profiles = new List<BrandProfile>() }
        : null;

    private Campaign NewCampaign(long id) => CampaignData.TryGetValue(id, out var c)
        ? new Campaign
        {
            CampaignId = id, UserId = c.Owner, BrandId = c.BrandId, Title = $"Campanha {id}", Slug = $"campanha-{id}",
            IsPublished = c.Published, CreatedByUserId = StoredCreatedBy
        }
        : null;

    public static long BrandOf(long campaignId) => campaignId switch
    {
        CampaignA => BrandA,
        CampaignB => BrandB,
        ForeignCampaign => ForeignBrand,
        _ => 0
    };

    // ---------- services (a new AccessService per call = per request) ----------

    public AccessService Access() => new(BrandRepository.Object, CampaignRepository.Object, MemberRepository.Object,
        PermissionRepository.Object, UserRepository.Object, _cache, PlanService());

    public CampaignService CampaignService() => new(CampaignRepository.Object, BrandRepository.Object, EntryRepository.Object,
        UserRepository.Object, Images.Object, ImageCleanup.Object, new CampaignValidator(), PlanLimits(), Access());

    public CampaignEntryService CampaignEntryService() => new(EntryRepository.Object, CampaignRepository.Object,
        new InlineValidator<CampaignEntryDefinitionInfo>(), PlanLimits(), BrandRepository.Object, Access());

    public PrizeService PrizeService() => new(PrizeRepository.Object, CampaignRepository.Object, Images.Object, ImageCleanup.Object, Access());

    public CampaignFieldService CampaignFieldService() => new(FieldRepository.Object, CampaignRepository.Object, Access());

    public ClientService ClientService() => new(ClientRepository.Object, CampaignRepository.Object, Access());

    public EntryAnswerService EntryAnswerService() => new(CampaignRepository.Object, ClientEntryRepository.Object, Access());

    public NewsletterExportService NewsletterExportService() => new(CampaignRepository.Object, ClientEntryRepository.Object, Access());

    public EntrySubmissionService EntrySubmissionService() => new(Mock.Of<IEntryCompletionService>(), ClientEntryRepository.Object,
        ClientRepository.Object, EntryRepository.Object, CampaignRepository.Object, Images.Object, null, Access());

    public SubmissionService SubmissionService() => new(SubmissionRepository.Object, VoteRepository.Object, CampaignRepository.Object, Access());

    public WinnerService WinnerService() => new(WinnerRepository.Object, ClientRepository.Object, CampaignRepository.Object,
        PrizeRepository.Object, Notifications.Object, Access());

    public CampaignPerformanceService CampaignPerformanceService() => new(CampaignRepository.Object, ClientRepository.Object,
        EntryRepository.Object, null, Access());

    public BrandService BrandService() => new(BrandRepository.Object, BrandProfileRepository.Object, UserRepository.Object,
        Images.Object, ImageCleanup.Object, new BrandValidator(), PlanLimits(), null, Access(), PermissionRepository.Object);
}
