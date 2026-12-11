using Viralt.Domain.Exceptions;
using Viralt.DTO.Access;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.Tests.Helpers;
using static Viralt.Tests.Helpers.AccessMatrixWorld;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T026 / T032 (feature 016, contracts/access-matrix.md — source of truth) — every row of the matrix run
/// against the real services with the real <see cref="Viralt.Domain.Services.AccessService"/>:
/// <list type="bullet">
/// <item>reader (member without permission): R allowed; W/P → 403 <c>ACCESS_WRITE_REQUIRED</c>; O → 403 <c>ACCESS_OWNER_REQUIRED</c>;</item>
/// <item>user outside the team: 404 on every row;</item>
/// <item>owner: every row allowed;</item>
/// <item>writer on brand A: every R/W/P row of brand A allowed, O → 403 <c>ACCESS_OWNER_REQUIRED</c> (T032);</item>
/// <item>the same writer on brand B (no permission there): behaves as a reader (T032).</item>
/// </list>
/// </summary>
public class AccessMatrixTests
{
    private const char R = 'R', W = 'W', P = 'P', O = 'O';

    /// <summary>One matrix row: level and the action (world, user, campaign of the row).</summary>
    private sealed record Row(char Level, Func<AccessMatrixWorld, long, long, Task> Act);

    private static Task Run(Action action) { action(); return Task.CompletedTask; }

    private static CampaignInfo CampaignDto(long campaignId, bool publish = false) => new()
    {
        CampaignId = campaignId, BrandId = BrandOf(campaignId), Title = "Editada", Slug = $"campanha-{campaignId}",
        IsPublished = publish
    };

    private static CampaignEntryDefinitionInfo EntryDto(long campaignId, long entryId = 0) => new()
    {
        EntryId = entryId, CampaignId = campaignId, EntryType = (int)EntryActionType.SecretCode, Title = "Código",
        Entries = 2, EntryValue = "SEGREDO"
    };

    private static readonly Dictionary<string, Row> Rows = new()
    {
        // ---------- Marca ----------
        ["Brand.Get"] = new(R, (w, u, c) => Run(() => w.BrandService().Get(BrandOf(c), u))),
        ["Brand.Update"] = new(W, (w, u, c) => Run(() => w.BrandService().Update(new BrandSaveInfo { BrandId = BrandOf(c), Name = "Nova" }, u))),
        ["Brand.Delete"] = new(O, (w, u, c) => Run(() => w.BrandService().Delete(BrandOf(c), u))),

        // ---------- Campanha ----------
        ["Campaign.GetById"] = new(R, (w, u, c) => Run(() => w.CampaignService().GetById(c, u))),
        // The controller turns null into 404 (CampaignController.Performance).
        ["Campaign.Performance"] = new(R, (w, u, c) => Run(() =>
        {
            if (w.CampaignPerformanceService().Get(c, u) == null)
                throw new NotFoundException("performance null → 404");
        })),
        ["Campaign.Insert"] = new(W, (w, u, c) => Run(() =>
            w.CampaignService().Insert(new CampaignInfo { BrandId = BrandOf(c), Title = "Nova" }, u))),
        ["Campaign.Update"] = new(W, (w, u, c) => Run(() => w.CampaignService().Update(CampaignDto(c), u))),
        ["Campaign.Publish"] = new(W, (w, u, c) => Run(() => w.CampaignService().Update(CampaignDto(c, publish: true), u))),
        ["Campaign.Duplicate"] = new(W, (w, u, c) => Run(() => w.CampaignService().Duplicate(c, u))),
        ["Campaign.Delete"] = new(W, (w, u, c) => Run(() => w.CampaignService().Delete(c, u))),

        // ---------- Tarefas ----------
        ["Entry.ListByCampaign"] = new(W, (w, u, c) => Run(() => w.CampaignEntryService().ListByCampaign(c, u))),
        ["Entry.Insert"] = new(W, (w, u, c) => Run(() => w.CampaignEntryService().Insert(EntryDto(c), u))),
        ["Entry.Update"] = new(W, (w, u, c) => Run(() => w.CampaignEntryService().Update(EntryDto(c, ChildId(c, ENTRY)), u))),
        ["Entry.Delete"] = new(W, (w, u, c) => Run(() => w.CampaignEntryService().Delete(ChildId(c, ENTRY), u))),
        ["Entry.Reorder"] = new(W, (w, u, c) => Run(() => w.CampaignEntryService().Reorder(
            new[] { new CampaignEntryReorderInfo { EntryId = ChildId(c, ENTRY), SortOrder = 2 } }, u))),

        // ---------- Prêmios ----------
        ["Prize.GetById"] = new(R, (w, u, c) => Run(() => w.PrizeService().GetById(ChildId(c, PRIZE), u))),
        ["Prize.ListByCampaign"] = new(R, (w, u, c) => Run(() => w.PrizeService().ListByCampaign(c, u))),
        ["Prize.Insert"] = new(W, (w, u, c) => Run(() => w.PrizeService().Insert(new PrizeInsertInfo { CampaignId = c, Title = "Vale" }, u))),
        ["Prize.Update"] = new(W, (w, u, c) => Run(() => w.PrizeService().Update(
            new PrizeUpdateInfo { PrizeId = ChildId(c, PRIZE), CampaignId = c, Title = "Vale" }, u))),
        ["Prize.Delete"] = new(W, (w, u, c) => Run(() => w.PrizeService().Delete(ChildId(c, PRIZE), u))),

        // ---------- Campos de cadastro ----------
        ["Field.Insert"] = new(W, (w, u, c) => Run(() => w.CampaignFieldService().Insert(new CampaignFieldInfo { CampaignId = c, Title = "UF" }, u))),
        ["Field.Update"] = new(W, (w, u, c) => Run(() => w.CampaignFieldService().Update(
            new CampaignFieldInfo { FieldId = ChildId(c, FIELD), CampaignId = c, Title = "UF" }, u))),
        ["Field.Delete"] = new(W, (w, u, c) => Run(() => w.CampaignFieldService().Delete(ChildId(c, FIELD), u))),

        // ---------- Participantes ----------
        ["Client.Export"] = new(P, (w, u, c) => Run(() => w.ClientService().ListByCampaign(c, u))),
        ["Client.Disqualify"] = new(P, (w, u, c) => Run(() => w.ClientService().Disqualify(ChildId(c, CLIENT), u))),
        ["Client.Delete"] = new(P, (w, u, c) => Run(() => w.ClientService().Delete(ChildId(c, CLIENT), u))),

        // ---------- Respostas / newsletter ----------
        // The controller turns null into 404 (ClientController.Answers).
        ["Answers.Get"] = new(P, async (w, u, c) =>
        {
            if (await w.EntryAnswerService().GetAnswersAsync(c, u) == null)
                throw new NotFoundException("answers null → 404");
        }),
        ["Newsletter.Export"] = new(P, (w, u, c) => w.NewsletterExportService().ExportCsvAsync(c, u)),

        // ---------- Envios moderados ----------
        ["EntrySubmission.List"] = new(P, (w, u, c) => w.EntrySubmissionService().ListAsync(c, u, null)),
        ["EntrySubmission.File"] = new(P, (w, u, c) => w.EntrySubmissionService().OpenFileAsync(ChildId(c, CLIENT_ENTRY), u)),
        ["EntrySubmission.Approve"] = new(P, (w, u, c) => Run(() => w.EntrySubmissionService().Approve(ChildId(c, CLIENT_ENTRY), u))),
        ["EntrySubmission.Reject"] = new(P, (w, u, c) => Run(() => w.EntrySubmissionService().Reject(ChildId(c, CLIENT_ENTRY), u, "foto ilegível"))),

        // ---------- Galeria ----------
        ["Gallery.List"] = new(P, (w, u, c) => Run(() => w.SubmissionService().ListByCampaign(c, u))),
        ["Gallery.Approve"] = new(P, (w, u, c) => Run(() => w.SubmissionService().Approve(ChildId(c, SUBMISSION), u))),
        ["Gallery.Reject"] = new(P, (w, u, c) => Run(() => w.SubmissionService().Reject(ChildId(c, SUBMISSION), u))),

        // ---------- Ganhadores ----------
        ["Winner.List"] = new(R, (w, u, c) => Run(() => w.WinnerService().ListByCampaign(c, u))),
        ["Winner.Draw"] = new(P, (w, u, c) => Run(() => w.WinnerService().DrawWinners(c, 1, 2, u))),
        ["Winner.Notify"] = new(P, (w, u, c) => w.WinnerService().NotifyWinnerAsync(ChildId(c, WINNER), u)),
        ["Winner.NotifyAll"] = new(P, (w, u, c) => w.WinnerService().NotifyAllAsync(c, u)),
    };

    public static IEnumerable<object[]> AllRows() => Rows.Keys.Select(k => new object[] { k });

    private static async Task<Exception> Act(string row, long userId, long campaignId)
    {
        var world = new AccessMatrixWorld();
        return await Record.ExceptionAsync(() => Rows[row].Act(world, userId, campaignId));
    }

    private static async Task AssertReaderOutcome(string row, long userId, long campaignId)
    {
        var ex = await Act(row, userId, campaignId);
        switch (Rows[row].Level)
        {
            case R:
                Assert.Null(ex);
                break;
            case W:
            case P:
                Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, Assert.IsType<ForbiddenException>(ex).Code);
                break;
            case O:
                Assert.Equal(AccessCodes.ACCESS_OWNER_REQUIRED, Assert.IsType<ForbiddenException>(ex).Code);
                break;
        }
    }

    [Fact]
    public void Matrix_ShouldCoverEveryLevel()
    {
        Assert.Equal(new[] { O, P, R, W }, Rows.Values.Select(r => r.Level).Distinct().OrderBy(l => l));
    }

    [Theory]
    [MemberData(nameof(AllRows))]
    public async Task Reader_ShouldReadAndBeRefusedOnWritePersonalDataAndOwnerRows(string row)
    {
        await AssertReaderOutcome(row, Reader, CampaignA);
    }

    [Theory]
    [MemberData(nameof(AllRows))]
    public async Task Stranger_ShouldGetNotFound_OnEveryRow(string row)
    {
        var ex = await Act(row, Stranger, CampaignA);

        Assert.IsType<NotFoundException>(ex);
    }

    [Theory]
    [MemberData(nameof(AllRows))]
    public async Task Owner_ShouldBeAllowed_OnEveryRow(string row)
    {
        var ex = await Act(row, AccessMatrixWorld.Owner, CampaignA);

        Assert.Null(ex);
    }

    [Theory]
    [MemberData(nameof(AllRows))]
    public async Task Writer_ShouldRunReadWriteAndPersonalDataRows_OnTheBrandWithPermission(string row)
    {
        var ex = await Act(row, Writer, CampaignA);

        if (Rows[row].Level == O)
            Assert.Equal(AccessCodes.ACCESS_OWNER_REQUIRED, Assert.IsType<ForbiddenException>(ex).Code);
        else
            Assert.Null(ex);
    }

    [Theory]
    [MemberData(nameof(AllRows))]
    public async Task Writer_ShouldBeOnlyAReader_OnABrandWithoutPermission(string row)
    {
        await AssertReaderOutcome(row, Writer, CampaignB);
    }
}
