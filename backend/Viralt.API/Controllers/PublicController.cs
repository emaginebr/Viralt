using Viralt.Domain.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Client;
using Viralt.DTO.Domain;
using Viralt.Infra.Interfaces.Repository;
using AppStartup = Viralt.Application.Startup;

namespace Viralt.API.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PublicController : ControllerBase
{
    private readonly IClientService _clientService;
    private readonly ICampaignService _campaignService;
    private readonly IReferralService _referralService;
    private readonly IEntryCompletionService _entryCompletionService;
    private readonly ICampaignViewRepository<CampaignView> _campaignViewRepository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly ISubmissionService _submissionService;

    public PublicController(
        IClientService clientService,
        ICampaignService campaignService,
        IReferralService referralService,
        IEntryCompletionService entryCompletionService,
        ICampaignViewRepository<CampaignView> campaignViewRepository,
        ICampaignRepository<Campaign> campaignRepository,
        ISubmissionService submissionService)
    {
        _clientService = clientService;
        _campaignService = campaignService;
        _referralService = referralService;
        _entryCompletionService = entryCompletionService;
        _campaignViewRepository = campaignViewRepository;
        _campaignRepository = campaignRepository;
        _submissionService = submissionService;
    }

    [HttpPost("register")]
    public IActionResult Register([FromBody] RegisterRequest request)
    {
        try
        {
            if (request == null)
                return Ok(new { sucesso = false, mensagem = "Request body is empty" });

            var campaign = _campaignService.GetBySlug(request.CampaignSlug);
            if (campaign == null)
                return Ok(new { sucesso = false, mensagem = "Campaign not found" });

            if (campaign.Status != 2)
                return Ok(new { sucesso = false, mensagem = "Campaign is not active" });

            // One registration per e-mail per campaign, regardless of case or surrounding spaces.
            var email = Client.NormalizeEmail(request.Email);
            var existing = string.IsNullOrEmpty(email) ? null : _clientService.GetByEmail(campaign.CampaignId, email);
            if (existing != null)
                return Ok(new { sucesso = false, mensagem = "Email already registered for this campaign" });

            // Resolve referral by the public code, within the same campaign only. The secret
            // Token is never accepted here; an unknown code is ignored (no error, no credit).
            long? referredByClientId = null;
            if (!string.IsNullOrWhiteSpace(request.ReferralToken))
            {
                var referrer = _clientService.GetByReferralToken(campaign.CampaignId, request.ReferralToken);
                if (referrer != null &&
                    Client.NormalizeEmail(referrer.Email) != email)
                    referredByClientId = referrer.ClientId;
            }

            var token = Guid.NewGuid().ToString("N");

            var clientDto = new Viralt.DTO.Client.ClientInfo
            {
                CampaignId = campaign.CampaignId,
                Token = token,
                Name = request.Name,
                Email = string.IsNullOrEmpty(email) ? null : email,
                Phone = request.Phone,
                Birthday = request.Birthday,
                Status = 1,
                ReferredByClientId = referredByClientId
            };

            var created = _clientService.Insert(clientDto);

            // Process referral: award bonus entries to referrer
            if (referredByClientId.HasValue)
            {
                var referrer = _clientService.GetById(referredByClientId.Value);
                if (referrer != null && referrer.CampaignId == campaign.CampaignId)
                {
                    const int bonusEntries = 1;
                    _referralService.CreateReferral(campaign.CampaignId, referrer.ClientId, created.ClientId, bonusEntries);
                }
            }

            return Ok(new
            {
                sucesso = true,
                token = created.Token,
                referralLink = created.ReferralToken,
                totalEntries = 0
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ex.Message);
        }
    }

    /// <summary>
    /// Completes an entry method for the participant of the secret <c>token</c>. Refusals answer
    /// 200 with <c>sucesso: false</c> and a <c>code</c> (contracts/entry-methods-api.md §4); the
    /// rules live in <see cref="IEntryCompletionService"/>. A secret code refused for too many
    /// attempts also carries <c>retryAfterSeconds</c>; above 30 requests/min per IP the answer is 429.
    /// </summary>
    [HttpPost("complete-entry")]
    [EnableRateLimiting(AppStartup.ENTRY_RATE_LIMIT_POLICY)]
    public IActionResult CompleteEntry([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CompleteEntryRequest request)
    {
        try
        {
            if (request == null)
                return Ok(EntryCompletionService.InvalidRequest());

            return Ok(_entryCompletionService.Complete(request.Token, request.EntryId, request.EntryValue));
        }
        catch (Exception ex)
        {
            return StatusCode(500, ex.Message);
        }
    }

    [HttpPost("track-view")]
    public IActionResult TrackView([FromBody] TrackViewRequest request)
    {
        try
        {
            if (request == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "Request body is empty" });

            var campaign = _campaignService.GetBySlug(request.CampaignSlug);
            if (campaign == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "Campaign not found" });

            var view = new CampaignView
            {
                CampaignId = campaign.CampaignId,
                ViewedAt = DbClock.UtcNow(),
                Referrer = request.Referrer
            };

            _campaignViewRepository.Insert(view);

            // Increment campaign view count
            _campaignService.IncrementViewCount(campaign.CampaignId);

            return Ok(new StatusResult { Sucesso = true, Mensagem = "View tracked" });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ex.Message);
        }
    }

    [HttpPost("submit")]
    public IActionResult Submit([FromBody] SubmitRequest request)
    {
        try
        {
            if (request == null)
                return Ok(new { sucesso = false, mensagem = "Request body is empty" });

            var client = _clientService.GetByToken(request.Token);
            if (client == null)
                return Ok(new { sucesso = false, mensagem = "Client not found" });

            var dto = new Viralt.DTO.Campaign.SubmissionInsertInfo
            {
                CampaignId = client.CampaignId,
                ClientId = client.ClientId,
                FileUrl = request.FileUrl,
                FileType = request.FileType,
                Caption = request.Caption
            };

            var result = _submissionService.Submit(dto);
            return Ok(new { sucesso = true, submission = result });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ex.Message);
        }
    }

    [HttpPost("vote/{submissionId}")]
    public IActionResult Vote(long submissionId)
    {
        try
        {
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var result = _submissionService.Vote(submissionId, ipAddress);
            if (result == null)
                return Ok(new { sucesso = false, mensagem = "Already voted or submission not found" });

            return Ok(new { sucesso = true, voteCount = result.VoteCount });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ex.Message);
        }
    }
}

public class SubmitRequest
{
    public string Token { get; set; }
    public string FileUrl { get; set; }
    public int FileType { get; set; }
    public string Caption { get; set; }
}

public class RegisterRequest
{
    public string CampaignSlug { get; set; }
    public string Name { get; set; }
    public string Email { get; set; }
    public string Phone { get; set; }
    public DateTime? Birthday { get; set; }
    public string ReferralToken { get; set; }
    public Dictionary<string, string> CustomFields { get; set; }
}

public class CompleteEntryRequest
{
    public string Token { get; set; }
    public long EntryId { get; set; }
    public string EntryValue { get; set; }
}

public class TrackViewRequest
{
    public string CampaignSlug { get; set; }
    public string Referrer { get; set; }
}
