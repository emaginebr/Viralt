using System;
using System.Linq;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;

namespace Viralt.API.Controllers;

/// <summary>Organizer moderation of UGC submissions (used by SubmissionModerationPage).</summary>
[Route("api/[controller]")]
[ApiController]
[Authorize]
public class SubmissionController : ViraltControllerBase
{
    private readonly ISubmissionService _submissionService;

    public SubmissionController(ISubmissionService submissionService)
    {
        _submissionService = submissionService;
    }

    [HttpGet("listbycampaign/{campaignId}")]
    public IActionResult ListByCampaign(long campaignId)
    {
        try
        {
            var submissions = _submissionService.ListByCampaign(campaignId, CurrentUserId).ToList();
            return Ok(new SubmissionListResult { Sucesso = true, Submissions = submissions });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("moderate")]
    public IActionResult Moderate([FromBody] ModerateSubmissionRequest request)
    {
        try
        {
            if (request == null)
                return BadRequest(Fail("Request body is empty"));

            SubmissionInfo result = request.Status switch
            {
                SubmissionService.STATUS_APPROVED => _submissionService.Approve(request.SubmissionId, CurrentUserId),
                SubmissionService.STATUS_REJECTED => _submissionService.Reject(request.SubmissionId, CurrentUserId),
                _ => null
            };
            if (result == null)
                return BadRequest(Fail("Status inválido: use 1 (aprovado) ou 2 (rejeitado)"));

            return Ok(new SubmissionListResult { Sucesso = true, Submissions = new[] { result } });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}

public class ModerateSubmissionRequest
{
    [JsonPropertyName("submissionId")]
    public long SubmissionId { get; set; }

    [JsonPropertyName("status")]
    public int Status { get; set; }
}
