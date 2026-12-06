using System;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Domain;

namespace Viralt.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class ClientController : ViraltControllerBase
{
    private readonly IClientService _clientService;
    private readonly IEntryAnswerService _entryAnswerService;

    public ClientController(IClientService clientService, IEntryAnswerService entryAnswerService)
    {
        _clientService = clientService;
        _entryAnswerService = entryAnswerService;
    }

    /// <summary>
    /// Participants' answers to the bonus question, secret code and crypto wallet entries of an
    /// owned campaign (feature 008, US3): <c>[{ clientId, entryId, entryType, entryTitle, value,
    /// completedAt }]</c>. A campaign of another organizer (or missing) answers 404.
    /// </summary>
    [HttpGet("answers/{campaignId}")]
    public async Task<IActionResult> Answers(long campaignId)
    {
        try
        {
            var answers = await _entryAnswerService.GetAnswersAsync(campaignId, CurrentUserId);
            if (answers == null)
                return NotFound(Fail(CampaignOwnership.CAMPAIGN_NOT_FOUND));

            return Ok(answers);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("disqualify/{id}")]
    public IActionResult Disqualify(long id)
    {
        try
        {
            _clientService.Disqualify(id, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = "Participante desqualificado" });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpDelete("delete/{id}")]
    public IActionResult Delete(long id)
    {
        try
        {
            _clientService.Delete(id, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = "Participante excluído" });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpGet("export/{campaignId}")]
    public IActionResult Export(long campaignId, [FromQuery] string format = "csv")
    {
        try
        {
            var clients = _clientService.ListByCampaign(campaignId, CurrentUserId);

            if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(clients);
            }

            var csv = new StringBuilder();
            csv.AppendLine("ClientId,Name,Email,Phone,Birthday,CreatedAt,TotalEntries,EmailVerified,IsWinner,IsDisqualified,ReferralToken,ReferredByClientId,IpAddress,CountryCode");

            foreach (var c in clients)
            {
                csv.AppendLine($"{c.ClientId},\"{c.Name}\",\"{c.Email}\",\"{c.Phone}\",{c.Birthday?.ToString("yyyy-MM-dd") ?? ""},\"{c.CreatedAt:yyyy-MM-dd HH:mm:ss}\",{c.TotalEntries},{c.EmailVerified},{c.IsWinner},{c.IsDisqualified},\"{c.ReferralToken}\",{c.ReferredByClientId?.ToString() ?? ""},\"{c.IpAddress}\",\"{c.CountryCode}\"");
            }

            var bytes = Encoding.UTF8.GetBytes(csv.ToString());
            return File(bytes, "text/csv", $"participants-campaign-{campaignId}.csv");
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
