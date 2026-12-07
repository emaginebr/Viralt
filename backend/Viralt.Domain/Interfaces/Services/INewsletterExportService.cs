namespace Viralt.Domain.Interfaces.Services;

/// <summary>Newsletter consents (entry type 4) of an owned campaign, exported as CSV (feature 009, research R9).</summary>
public interface INewsletterExportService
{
    /// <summary>
    /// UTF-8 CSV with BOM: <c>Nome,E-mail,Data,Consentimento</c>, one line per participant who
    /// consented, values quoted with <c>""</c> escaping and formula neutralization.
    /// </summary>
    /// <exception cref="Exceptions.NotFoundException">Missing campaign or campaign of another owner.</exception>
    Task<byte[]> ExportCsvAsync(long campaignId, long userId);
}
