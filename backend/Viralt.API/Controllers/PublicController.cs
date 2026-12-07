using Viralt.Domain.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Client;
using Viralt.DTO.Domain;
using Viralt.DTO.Storage;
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

            // Referral (feature 009, research R6): always recorded; the referrer earns points only
            // through the campaign's refer-a-friend entry, if any and available to the referrer
            // now (limit, mandatory first, unlock). No fixed bonus, no retroactive credit.
            if (referredByClientId.HasValue)
            {
                var referrer = _clientService.GetById(referredByClientId.Value);
                if (referrer != null && referrer.CampaignId == campaign.CampaignId)
                {
                    var referral = _referralService.CreateReferral(campaign.CampaignId, referrer.ClientId, created.ClientId);
                    _entryCompletionService.CreditReferral(referrer.ClientId, campaign.CampaignId, referral.ReferralId);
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

            return Ok(_entryCompletionService.CompleteWithInput(request.Token, request.EntryId, new EntryCompletionInput
            {
                EntryValue = request.EntryValue,
                Consent = request.Consent,
                SurveyAnswers = request.SurveyAnswers
            }));
        }
        catch (Exception ex)
        {
            return StatusCode(500, ex.Message);
        }
    }

    /// <summary>
    /// Sends the file of an upload-file (5) or manual-purchase (16) entry for moderation (feature 009,
    /// contracts/api.md §3). <c>multipart/form-data</c>: <c>token</c>, <c>entryId</c>, <c>file</c>
    /// (JPG, PNG, WEBP, GIF or PDF detected by the signature, up to 10 MB) and <c>orderNumber</c>
    /// (optional, up to 100, manual purchase only). The file is stored privately; the row is pending
    /// and earns 0 points until the organizer approves it. Refusals answer 200 with
    /// <c>sucesso: false</c> and a <c>code</c>; above 5 requests/min per IP the answer is 429.
    /// </summary>
    /// <response code="200"><c>{ sucesso: true, status: 2, entriesEarned: 0, totalEntries, completedAt }</c> or a refusal.</response>
    /// <response code="413">Request larger than 11 MB.</response>
    /// <response code="429">Too many submissions from the same IP.</response>
    /// <response code="502">Storage failure (generic message).</response>
    [HttpPost("submit-entry")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SubmissionFileRules.MAX_REQUEST_BYTES)]
    [RequestFormLimits(MultipartBodyLengthLimit = SubmissionFileRules.MAX_REQUEST_BYTES)]
    [EnableRateLimiting(AppStartup.ENTRY_UPLOAD_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(EntryCompletionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> SubmitEntry(
        [FromForm] SubmitEntryRequest request,
        [FromServices] IEntrySubmissionService entrySubmissionService,
        CancellationToken cancellationToken)
    {
        try
        {
            if (request == null)
                return Ok(EntryCompletionService.InvalidRequest());

            var file = request.File;
            await using var stream = file != null && file.Length > 0 ? file.OpenReadStream() : null;
            var result = await entrySubmissionService.SubmitAsync(
                request.Token, request.EntryId, stream, file?.Length ?? 0, request.OrderNumber, cancellationToken);
            return Ok(result);
        }
        catch (S3StorageException)
        {
            // The cause is logged by the storage service; never expose key, bucket or credentials.
            return StatusCode(StatusCodes.Status502BadGateway, new StatusResult
            {
                Sucesso = false,
                Mensagem = STORAGE_UNAVAILABLE,
                Erros = Array.Empty<string>()
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ex.Message);
        }
    }

    /// <summary>Generic 502 message of <c>submit-entry</c>.</summary>
    public const string STORAGE_UNAVAILABLE = "Não foi possível enviar o arquivo agora. Tente novamente em instantes.";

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
    /// <summary>Newsletter (4): explicit consent (must be <c>true</c>).</summary>
    public bool? Consent { get; set; }
    /// <summary>Survey (46): <c>[{ questionId, text?, optionIds? }]</c>.</summary>
    public List<EntrySurveyAnswerInput> SurveyAnswers { get; set; }
}

/// <summary><c>multipart/form-data</c> of <c>POST api/Public/submit-entry</c>.</summary>
public class SubmitEntryRequest
{
    [FromForm(Name = "token")]
    public string Token { get; set; }

    [FromForm(Name = "entryId")]
    public long EntryId { get; set; }

    [FromForm(Name = "file")]
    public IFormFile File { get; set; }

    [FromForm(Name = "orderNumber")]
    public string OrderNumber { get; set; }
}

public class TrackViewRequest
{
    public string CampaignSlug { get; set; }
    public string Referrer { get; set; }
}
