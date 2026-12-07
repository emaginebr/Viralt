using System.Text;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T037 (feature 009, research R9, contracts/api.md §5) — <see cref="NewsletterExportService"/>: UTF-8
/// CSV with BOM, header <c>Nome,E-mail,Data,Consentimento</c>, quotes escaped, formulas neutralized
/// with <c>'</c>, only approved newsletter (type 4) consents of an owned campaign, one line per
/// participant; another owner → 404. Mocked repositories.
/// </summary>
public class NewsletterExportServiceTests
{
    private const long Owner = 1;
    private const long OtherOwner = 2;
    private const long CampaignId = 100;
    private static readonly byte[] Bom = { 0xEF, 0xBB, 0xBF };

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IClientEntryRepository<ClientEntry>> _clientEntryRepo = new();
    private readonly NewsletterExportService _sut;
    private long _rowId;

    public NewsletterExportServiceTests()
    {
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha" });
        _sut = new NewsletterExportService(_campaignRepo.Object, _clientEntryRepo.Object);
    }

    private static CampaignEntry Entry(EntryActionType type = EntryActionType.NewsletterSubscription, long campaignId = CampaignId) =>
        new() { EntryId = (long)type, CampaignId = campaignId, EntryType = (int)type, Title = "Newsletter" };

    private ClientEntry Consent(long clientId, string name, string email, string text, DateTime at,
        CampaignEntry entry = null, int status = ClientEntryStatus.APPROVED) => new()
    {
        ClientEntryId = ++_rowId,
        ClientId = clientId,
        Client = new Client { ClientId = clientId, Name = name, Email = email },
        Entry = entry ?? Entry(),
        EntryId = (entry ?? Entry()).EntryId,
        EntryValue = text,
        Status = status,
        CompletedAt = at
    };

    private void GivenRows(params ClientEntry[] rows) =>
        _clientEntryRepo
            .Setup(r => r.ListByCampaignAndTypesAsync(CampaignId, It.IsAny<IReadOnlyCollection<int>>()))
            .ReturnsAsync(rows);

    private async Task<string[]> ExportLines()
    {
        var bytes = await _sut.ExportCsvAsync(CampaignId, Owner);
        Assert.Equal(Bom, bytes.Take(3));
        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.EndsWith("\r\n", text);
        return text[..^2].Split("\r\n");
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldWriteBomHeaderAndOneQuotedLinePerConsent()
    {
        GivenRows(
            Consent(7, "Ana", "ana@x.com", "Quero receber novidades da Loja X", new DateTime(2026, 12, 6, 18, 0, 0)),
            Consent(8, "Bruno", "bruno@x.com", "Quero receber novidades da Loja X", new DateTime(2026, 12, 6, 19, 30, 5)));

        var lines = await ExportLines();

        Assert.Equal(new[]
        {
            "Nome,E-mail,Data,Consentimento",
            "\"Ana\",\"ana@x.com\",\"2026-12-06 18:00:00\",\"Quero receber novidades da Loja X\"",
            "\"Bruno\",\"bruno@x.com\",\"2026-12-06 19:30:05\",\"Quero receber novidades da Loja X\""
        }, lines);
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldWriteOnlyHeader_WhenThereAreNoConsents()
    {
        GivenRows();

        Assert.Equal(new[] { NewsletterExportService.HEADER }, await ExportLines());
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldEscapeQuotesAndKeepCommasInsideField()
    {
        GivenRows(Consent(7, "Ana \"Aninha\" Silva", "ana@x.com", "Sim, quero \"tudo\"", new DateTime(2026, 12, 6)));

        var lines = await ExportLines();

        Assert.Equal("\"Ana \"\"Aninha\"\" Silva\",\"ana@x.com\",\"2026-12-06 00:00:00\",\"Sim, quero \"\"tudo\"\"\"", lines[1]);
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldNeutralizeFormulas_InNameEmailAndConsent()
    {
        GivenRows(Consent(7, "=HYPERLINK(\"http://evil\")", "@evil.com", "+1+1", new DateTime(2026, 12, 6)));

        var lines = await ExportLines();

        Assert.Equal("\"'=HYPERLINK(\"\"http://evil\"\")\",\"'@evil.com\",\"2026-12-06 00:00:00\",\"'+1+1\"", lines[1]);
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldOnlyIncludeApprovedNewsletterConsentsOfTheCampaign()
    {
        GivenRows(
            Consent(7, "Ana", "ana@x.com", "ok", new DateTime(2026, 12, 6, 10, 0, 0)),
            Consent(8, "Bruno", "bruno@x.com", "resposta", new DateTime(2026, 12, 6, 11, 0, 0), Entry(EntryActionType.BonusFormField)),
            Consent(9, "Carla", "carla@x.com", "ok", new DateTime(2026, 12, 6, 12, 0, 0), Entry(campaignId: 200)),
            Consent(10, "Davi", "davi@x.com", "ok", new DateTime(2026, 12, 6, 13, 0, 0), status: ClientEntryStatus.PENDING),
            Consent(11, "Eva", "eva@x.com", "ok", new DateTime(2026, 12, 6, 14, 0, 0), status: ClientEntryStatus.REJECTED),
            new ClientEntry { ClientEntryId = 999, ClientId = 12, Entry = null, EntryValue = "sem tarefa", Status = 1 });

        var lines = await ExportLines();

        Assert.Equal(2, lines.Length);
        Assert.StartsWith("\"Ana\"", lines[1]);
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldAskRepositoryForNewsletterTypeOnly()
    {
        GivenRows();

        await _sut.ExportCsvAsync(CampaignId, Owner);

        _clientEntryRepo.Verify(r => r.ListByCampaignAndTypesAsync(CampaignId,
            It.Is<IReadOnlyCollection<int>>(types => types.SequenceEqual(new[] { (int)EntryActionType.NewsletterSubscription }))), Times.Once);
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldWriteOneLinePerParticipant_WithFirstConsent()
    {
        GivenRows(
            Consent(7, "Ana", "ana@x.com", "texto novo", new DateTime(2026, 12, 7)),
            Consent(7, "Ana", "ana@x.com", "texto antigo", new DateTime(2026, 12, 5)));

        var lines = await ExportLines();

        Assert.Equal(2, lines.Length);
        Assert.EndsWith("\"texto antigo\"", lines[1]);
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldThrowNotFound_WhenCampaignBelongsToAnotherOwner()
    {
        GivenRows(Consent(7, "Ana", "ana@x.com", "ok", new DateTime(2026, 12, 6)));

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ExportCsvAsync(CampaignId, OtherOwner));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ExportCsvAsync(999, Owner));
        _clientEntryRepo.Verify(r => r.ListByCampaignAndTypesAsync(It.IsAny<long>(), It.IsAny<IReadOnlyCollection<int>>()), Times.Never);
    }

    [Theory]
    [InlineData("Ana", "\"Ana\"")]
    [InlineData(null, "\"\"")]
    [InlineData("", "\"\"")]
    [InlineData("=1+1", "\"'=1+1\"")]
    [InlineData("+55 11 9999", "\"'+55 11 9999\"")]
    [InlineData("-10", "\"'-10\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("\t=1", "\"'\t=1\"")]
    [InlineData("\r=1", "\"'\r=1\"")]
    [InlineData("a=1", "\"a=1\"")]
    [InlineData("Diz \"oi\"", "\"Diz \"\"oi\"\"\"")]
    [InlineData("=\"x\"", "\"'=\"\"x\"\"\"")]
    public void CsvField_ShouldQuoteEscapeAndNeutralizeFormulas(string value, string expected)
    {
        Assert.Equal(expected, NewsletterExportService.CsvField(value));
    }
}
