using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

public interface ISubmissionService
{
    // Participant (public) flows.
    SubmissionInfo Submit(SubmissionInsertInfo dto);
    SubmissionInfo Vote(long submissionId, string ipAddress);
    IEnumerable<SubmissionInfo> ListApproved(long campaignId);

    // Organizer flows: scoped to the campaigns of userId (claim sub), "not found" otherwise.
    IEnumerable<SubmissionInfo> ListByCampaign(long campaignId, long userId);
    SubmissionInfo Approve(long submissionId, long userId);
    SubmissionInfo Reject(long submissionId, long userId);
}
