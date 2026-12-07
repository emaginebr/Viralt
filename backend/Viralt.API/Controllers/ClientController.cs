using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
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

    /// <summary>
    /// File submissions (upload file / manual purchase) of an owned campaign, most recent first
    /// (feature 009, contracts/api.md §4). <paramref name="status"/> filters by 1 approved,
    /// 2 pending or 3 rejected. The storage key is never returned. Other owner → 404.
    /// </summary>
    [HttpGet("submissions/{campaignId}")]
    [ProducesResponseType(typeof(List<EntrySubmissionInfo>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Submissions(long campaignId, [FromQuery] int? status,
        [FromServices] IEntrySubmissionService entrySubmissionService)
    {
        try
        {
            return Ok(await entrySubmissionService.ListAsync(campaignId, CurrentUserId, status));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Content of a submitted file, read from the private storage (authenticated proxy). Served
    /// inline with the type detected on upload, <c>X-Content-Type-Options: nosniff</c> and
    /// <c>Cache-Control: private, no-store</c>. Other owner → 404; storage failure → 502.
    /// </summary>
    [HttpGet("submission-file/{clientEntryId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> SubmissionFile(long clientEntryId,
        [FromServices] IEntrySubmissionService entrySubmissionService, CancellationToken cancellationToken)
    {
        try
        {
            var file = await entrySubmissionService.OpenFileAsync(clientEntryId, CurrentUserId, cancellationToken);
            var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;

            Response.Headers["Content-Disposition"] = "inline";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "private, no-store";
            return File(file.Content, contentType);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Pending → approved: credits the current points of the entry to the participant. Answers the
    /// updated <see cref="EntrySubmissionInfo"/>. Already decided or entry deleted → 409 with
    /// <c>code</c> (<c>SUBMISSION_ALREADY_REVIEWED</c> / <c>SUBMISSION_ENTRY_DELETED</c>); other owner → 404.
    /// </summary>
    [HttpPost("submissions/{clientEntryId}/approve")]
    [ProducesResponseType(typeof(EntrySubmissionInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status409Conflict)]
    public IActionResult ApproveSubmission(long clientEntryId, [FromServices] IEntrySubmissionService entrySubmissionService)
    {
        try
        {
            return Ok(entrySubmissionService.Approve(clientEntryId, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Pending → rejected, with an optional reason (<c>{ "reason": "…" }</c>, up to 300 characters;
    /// longer → 400). The participant sees the reason and can send again. Same 404/409 as approve.
    /// </summary>
    [HttpPost("submissions/{clientEntryId}/reject")]
    [ProducesResponseType(typeof(EntrySubmissionInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status409Conflict)]
    public IActionResult RejectSubmission(long clientEntryId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RejectSubmissionRequest request,
        [FromServices] IEntrySubmissionService entrySubmissionService)
    {
        try
        {
            return Ok(entrySubmissionService.Reject(clientEntryId, CurrentUserId, request?.Reason));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Newsletter consents (entry type 4) of an owned campaign as CSV (UTF-8 with BOM):
    /// <c>Nome,E-mail,Data,Consentimento</c>. Other owner → 404.
    /// </summary>
    [HttpGet("newsletter/{campaignId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Newsletter(long campaignId, [FromServices] INewsletterExportService newsletterExportService)
    {
        try
        {
            var bytes = await newsletterExportService.ExportCsvAsync(campaignId, CurrentUserId);
            return File(bytes, "text/csv; charset=utf-8", $"newsletter-{campaignId}.csv");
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
