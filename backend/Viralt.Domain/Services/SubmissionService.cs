using Viralt.Domain.Utils;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Access;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class SubmissionService : ISubmissionService
{
    public const string SUBMISSION_NOT_FOUND = "Envio não encontrado";
    public const int STATUS_PENDING = 0;
    public const int STATUS_APPROVED = 1;
    public const int STATUS_REJECTED = 2;

    private readonly ISubmissionRepository<Submission> _repository;
    private readonly IVoteRepository<Vote> _voteRepository;
    private readonly IAccessService _access;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public SubmissionService(
        ISubmissionRepository<Submission> repository,
        IVoteRepository<Vote> voteRepository,
        ICampaignRepository<Campaign> campaignRepository,
        IAccessService access = null)
    {
        _repository = repository;
        _voteRepository = voteRepository;
        _access = access ?? AccessService.OwnerOnly(campaignRepository);
    }

    public SubmissionInfo Submit(SubmissionInsertInfo dto)
    {
        var model = MapToModel(dto);
        model.Status = 0; // Pending
        model.SubmittedAt = DbClock.UtcNow();
        model.VoteCount = 0;
        var saved = _repository.Insert(model);
        return MapToDto(saved);
    }

    public SubmissionInfo Approve(long submissionId, long userId)
    {
        return SetStatus(submissionId, STATUS_APPROVED, userId);
    }

    public SubmissionInfo Reject(long submissionId, long userId)
    {
        return SetStatus(submissionId, STATUS_REJECTED, userId);
    }

    private SubmissionInfo SetStatus(long submissionId, int status, long userId)
    {
        var model = _repository.GetById(submissionId);
        // Gallery moderation: personal-data level (feature 016).
        _access.GetCampaignOf(model?.CampaignId, userId, AccessLevel.PersonalData, () => new NotFoundException(SUBMISSION_NOT_FOUND));

        model.Status = status;
        var updated = _repository.Update(model);
        return MapToDto(updated);
    }

    public SubmissionInfo Vote(long submissionId, string ipAddress)
    {
        if (_voteRepository.ExistsBySubmissionAndIp(submissionId, ipAddress))
            return null;

        var submission = _repository.GetById(submissionId);
        if (submission == null) return null;

        var vote = new Vote
        {
            SubmissionId = submissionId,
            IpAddress = ipAddress,
            VotedAt = DbClock.UtcNow()
        };
        _voteRepository.Insert(vote);

        submission.VoteCount += 1;
        var updated = _repository.Update(submission);
        return MapToDto(updated);
    }

    public IEnumerable<SubmissionInfo> ListByCampaign(long campaignId, long userId)
    {
        _access.GetCampaign(campaignId, userId, AccessLevel.PersonalData);
        return _repository.ListByCampaign(campaignId).Select(MapToDto).ToList();
    }

    public IEnumerable<SubmissionInfo> ListApproved(long campaignId)
    {
        return _repository.ListByCampaign(campaignId)
            .Where(s => s.Status == 1)
            .Select(MapToDto);
    }

    private static SubmissionInfo MapToDto(Submission model)
    {
        if (model == null) return null;
        return new SubmissionInfo
        {
            SubmissionId = model.SubmissionId,
            CampaignId = model.CampaignId,
            ClientId = model.ClientId,
            FileUrl = model.FileUrl,
            FileType = model.FileType,
            Caption = model.Caption,
            Status = model.Status,
            VoteCount = model.VoteCount,
            JudgeScore = model.JudgeScore,
            SubmittedAt = model.SubmittedAt
        };
    }

    private static Submission MapToModel(SubmissionInsertInfo dto) => new()
    {
        CampaignId = dto.CampaignId,
        ClientId = dto.ClientId,
        FileUrl = dto.FileUrl,
        FileType = dto.FileType,
        Caption = dto.Caption
    };
}
