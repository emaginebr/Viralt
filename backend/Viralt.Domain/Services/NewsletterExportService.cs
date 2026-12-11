using System.Text;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Access;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Newsletter export (feature 009, research R9): one line per participant who consented in the
/// newsletter entries (type 4) of an owned campaign, with the name, e-mail, date (UTC) and the
/// consent text accepted at the time. The CSV is UTF-8 with BOM, every value is quoted with
/// <c>""</c> escaping, and values starting with <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c> (or tab/CR)
/// get a leading <c>'</c> so spreadsheets never evaluate them as formulas.
/// </summary>
public class NewsletterExportService : INewsletterExportService
{
    public const string HEADER = "Nome,E-mail,Data,Consentimento";
    public const string DATE_FORMAT = "yyyy-MM-dd HH:mm:ss";

    private static readonly IReadOnlyCollection<int> NEWSLETTER_TYPES = new[] { (int)EntryActionType.NewsletterSubscription };
    private static readonly char[] FORMULA_PREFIXES = { '=', '+', '-', '@', '\t', '\r' };

    private readonly IClientEntryRepository<ClientEntry> _clientEntryRepository;
    private readonly IAccessService _access;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public NewsletterExportService(
        ICampaignRepository<Campaign> campaignRepository,
        IClientEntryRepository<ClientEntry> clientEntryRepository,
        IAccessService access = null)
    {
        _clientEntryRepository = clientEntryRepository;
        _access = access ?? AccessService.OwnerOnly(campaignRepository);
    }

    public async Task<byte[]> ExportCsvAsync(long campaignId, long userId)
    {
        // Personal data (feature 016): owner or member with write permission.
        _access.GetCampaign(campaignId, userId, AccessLevel.PersonalData);

        var rows = await _clientEntryRepository.ListByCampaignAndTypesAsync(campaignId, NEWSLETTER_TYPES);
        var consents = rows
            .Where(r => r.Entry != null
                        && r.Entry.CampaignId == campaignId
                        && r.Entry.EntryType == (int)EntryActionType.NewsletterSubscription
                        && r.Status == ClientEntryStatus.APPROVED
                        && r.Client != null)
            .OrderBy(r => r.CompletedAt)
            .ThenBy(r => r.ClientEntryId)
            // One line per participant (the first consent).
            .GroupBy(r => r.ClientId)
            .Select(g => g.First());

        var csv = new StringBuilder();
        csv.Append(HEADER).Append("\r\n");
        foreach (var row in consents)
        {
            csv.Append(CsvField(row.Client.Name)).Append(',')
                .Append(CsvField(row.Client.Email)).Append(',')
                .Append(CsvField(row.CompletedAt.ToString(DATE_FORMAT, System.Globalization.CultureInfo.InvariantCulture))).Append(',')
                .Append(CsvField(row.EntryValue))
                .Append("\r\n");
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(csv.ToString());
        var bytes = new byte[preamble.Length + body.Length];
        preamble.CopyTo(bytes, 0);
        body.CopyTo(bytes, preamble.Length);
        return bytes;
    }

    /// <summary>
    /// Quoted CSV value: formula prefixes neutralized with <c>'</c>, inner quotes doubled.
    /// Null becomes <c>""</c>.
    /// </summary>
    public static string CsvField(string value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && FORMULA_PREFIXES.Contains(text[0]))
            text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
