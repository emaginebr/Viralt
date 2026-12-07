using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;
using Viralt.DTO.Storage;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T022/T037 (feature 009, contracts/api.md §4–§5) — moderation and newsletter endpoints of
/// <see cref="ClientController"/>: 404 for another owner, 409 with <c>code</c>, 400 for a long reason,
/// the file proxy headers (<c>nosniff</c>, <c>private, no-store</c>, inline) and the CSV download.
/// The services are mocked; the user always comes from the <c>sub</c> claim.
/// </summary>
public class ClientControllerSubmissionsTests
{
    private const long UserId = 42;
    private const long CampaignId = 100;
    private const long ClientEntryId = 900;

    private readonly Mock<IEntrySubmissionService> _submissions = new();
    private readonly Mock<INewsletterExportService> _newsletter = new();

    private static ClientController CreateSut(long? userId = UserId)
    {
        var identity = userId.HasValue
            ? new ClaimsIdentity(new[] { new Claim("sub", userId.Value.ToString()) }, "Test")
            : new ClaimsIdentity();
        return new ClientController(new Mock<IClientService>().Object, new Mock<IEntryAnswerService>().Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static T StatusBody<T>(IActionResult result, int statusCode) where T : StatusResult
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(statusCode, objectResult.StatusCode);
        var body = Assert.IsType<T>(objectResult.Value);
        Assert.False(body.Sucesso);
        return body;
    }

    // ---------- list ----------

    [Fact]
    public async Task Submissions_ShouldReturnOk_WithOwnersSubmissionsAndStatusFilter()
    {
        var expected = new List<EntrySubmissionInfo> { new() { ClientEntryId = ClientEntryId, Status = ClientEntryStatus.PENDING } };
        _submissions.Setup(s => s.ListAsync(CampaignId, UserId, 2)).ReturnsAsync(expected);

        var result = await CreateSut().Submissions(CampaignId, 2, _submissions.Object);

        Assert.Same(expected, Assert.IsType<OkObjectResult>(result).Value);
    }

    [Fact]
    public async Task Submissions_ShouldReturnNotFound_WhenCampaignBelongsToAnotherOwner()
    {
        _submissions.Setup(s => s.ListAsync(CampaignId, UserId, null))
            .ThrowsAsync(new NotFoundException(CampaignOwnership.CAMPAIGN_NOT_FOUND));

        var result = await CreateSut().Submissions(CampaignId, null, _submissions.Object);

        Assert.Equal(CampaignOwnership.CAMPAIGN_NOT_FOUND, StatusBody<StatusResult>(result, StatusCodes.Status404NotFound).Mensagem);
    }

    [Fact]
    public async Task Submissions_ShouldReturnUnauthorized_WhenSubClaimIsMissing()
    {
        var result = await CreateSut(userId: null).Submissions(CampaignId, null, _submissions.Object);

        Assert.Equal(StatusCodes.Status401Unauthorized, Assert.IsAssignableFrom<ObjectResult>(result).StatusCode);
        _submissions.Verify(s => s.ListAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int?>()), Times.Never);
    }

    // ---------- file proxy ----------

    [Fact]
    public async Task SubmissionFile_ShouldStreamInlineWithNosniffAndNoStore()
    {
        var content = new MemoryStream(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D });
        _submissions.Setup(s => s.OpenFileAsync(ClientEntryId, UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoredFileResult { Content = content, ContentType = "application/pdf", Length = 5 });
        var sut = CreateSut();

        var result = await sut.SubmissionFile(ClientEntryId, _submissions.Object, CancellationToken.None);

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Same(content, file.FileStream);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.True(string.IsNullOrEmpty(file.FileDownloadName)); // never an attachment name
        var headers = sut.Response.Headers;
        Assert.Equal("nosniff", headers["X-Content-Type-Options"].ToString());
        Assert.Equal("private, no-store", headers["Cache-Control"].ToString());
        Assert.Equal("inline", headers["Content-Disposition"].ToString());
    }

    [Fact]
    public async Task SubmissionFile_ShouldFallBackToOctetStream_WhenContentTypeIsEmpty()
    {
        _submissions.Setup(s => s.OpenFileAsync(ClientEntryId, UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoredFileResult { Content = new MemoryStream(new byte[] { 1 }), ContentType = "" });

        var result = await CreateSut().SubmissionFile(ClientEntryId, _submissions.Object, CancellationToken.None);

        Assert.Equal("application/octet-stream", Assert.IsType<FileStreamResult>(result).ContentType);
    }

    [Fact]
    public async Task SubmissionFile_ShouldReturnNotFound_WhenSubmissionBelongsToAnotherOwner()
    {
        _submissions.Setup(s => s.OpenFileAsync(ClientEntryId, UserId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NotFoundException(EntrySubmissionService.SUBMISSION_NOT_FOUND));

        var result = await CreateSut().SubmissionFile(ClientEntryId, _submissions.Object, CancellationToken.None);

        Assert.Equal(EntrySubmissionService.SUBMISSION_NOT_FOUND, StatusBody<StatusResult>(result, StatusCodes.Status404NotFound).Mensagem);
    }

    [Fact]
    public async Task SubmissionFile_ShouldReturn502WithGenericMessage_WhenStorageFails()
    {
        _submissions.Setup(s => s.OpenFileAsync(ClientEntryId, UserId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new S3StorageException("NoSuchKey viralt/submissions/100/abc.pdf"));

        var result = await CreateSut().SubmissionFile(ClientEntryId, _submissions.Object, CancellationToken.None);

        var body = StatusBody<StatusResult>(result, StatusCodes.Status502BadGateway);
        Assert.DoesNotContain("submissions/", body.Mensagem);
    }

    // ---------- approve / reject ----------

    [Fact]
    public void ApproveSubmission_ShouldReturnOkWithUpdatedSubmission()
    {
        var info = new EntrySubmissionInfo { ClientEntryId = ClientEntryId, Status = ClientEntryStatus.APPROVED };
        _submissions.Setup(s => s.Approve(ClientEntryId, UserId)).Returns(info);

        Assert.Same(info, Assert.IsType<OkObjectResult>(CreateSut().ApproveSubmission(ClientEntryId, _submissions.Object)).Value);
    }

    [Theory]
    [InlineData(EntryCompletionCodes.SUBMISSION_ALREADY_REVIEWED, EntrySubmissionService.MSG_ALREADY_REVIEWED)]
    [InlineData(EntryCompletionCodes.SUBMISSION_ENTRY_DELETED, EntrySubmissionService.MSG_ENTRY_DELETED)]
    public void ApproveSubmission_ShouldReturn409WithCode_WhenSubmissionCannotBeDecided(string code, string message)
    {
        _submissions.Setup(s => s.Approve(ClientEntryId, UserId)).Throws(new ConflictException(message, code));

        var body = StatusBody<CodedStatusResult>(CreateSut().ApproveSubmission(ClientEntryId, _submissions.Object), StatusCodes.Status409Conflict);

        Assert.Equal(code, body.Code);
        Assert.Equal(message, body.Mensagem);
    }

    [Fact]
    public void ApproveSubmission_ShouldReturnNotFound_WhenSubmissionBelongsToAnotherOwner()
    {
        _submissions.Setup(s => s.Approve(ClientEntryId, UserId)).Throws(new NotFoundException(EntrySubmissionService.SUBMISSION_NOT_FOUND));

        StatusBody<StatusResult>(CreateSut().ApproveSubmission(ClientEntryId, _submissions.Object), StatusCodes.Status404NotFound);
    }

    [Fact]
    public void RejectSubmission_ShouldPassReasonAndReturnOk()
    {
        var info = new EntrySubmissionInfo { ClientEntryId = ClientEntryId, Status = ClientEntryStatus.REJECTED, RejectionReason = "Foto ilegível" };
        _submissions.Setup(s => s.Reject(ClientEntryId, UserId, "Foto ilegível")).Returns(info);

        var result = CreateSut().RejectSubmission(ClientEntryId, new RejectSubmissionRequest { Reason = "Foto ilegível" }, _submissions.Object);

        Assert.Same(info, Assert.IsType<OkObjectResult>(result).Value);
    }

    [Fact]
    public void RejectSubmission_ShouldAcceptEmptyBody()
    {
        _submissions.Setup(s => s.Reject(ClientEntryId, UserId, null)).Returns(new EntrySubmissionInfo());

        Assert.IsType<OkObjectResult>(CreateSut().RejectSubmission(ClientEntryId, null, _submissions.Object));
        _submissions.Verify(s => s.Reject(ClientEntryId, UserId, null), Times.Once);
    }

    [Fact]
    public void RejectSubmission_ShouldReturn400_WhenReasonIsTooLong()
    {
        var reason = new string('r', 301);
        _submissions.Setup(s => s.Reject(ClientEntryId, UserId, reason))
            .Throws(new DomainValidationException(EntrySubmissionService.INVALID_REJECTION, new[] { EntrySubmissionService.REASON_TOO_LONG }));

        var result = CreateSut().RejectSubmission(ClientEntryId, new RejectSubmissionRequest { Reason = reason }, _submissions.Object);

        var body = StatusBody<StatusResult>(result, StatusCodes.Status400BadRequest);
        Assert.Equal(new[] { EntrySubmissionService.REASON_TOO_LONG }, body.Erros);
    }

    [Fact]
    public void RejectSubmission_ShouldReturn409WithCode_WhenAlreadyReviewed()
    {
        _submissions.Setup(s => s.Reject(ClientEntryId, UserId, It.IsAny<string>()))
            .Throws(new ConflictException(EntrySubmissionService.MSG_ALREADY_REVIEWED, EntryCompletionCodes.SUBMISSION_ALREADY_REVIEWED));

        var body = StatusBody<CodedStatusResult>(
            CreateSut().RejectSubmission(ClientEntryId, new RejectSubmissionRequest(), _submissions.Object), StatusCodes.Status409Conflict);

        Assert.Equal(EntryCompletionCodes.SUBMISSION_ALREADY_REVIEWED, body.Code);
    }

    [Fact]
    public void RejectSubmission_ShouldReturnNotFound_WhenSubmissionBelongsToAnotherOwner()
    {
        _submissions.Setup(s => s.Reject(ClientEntryId, UserId, It.IsAny<string>()))
            .Throws(new NotFoundException(EntrySubmissionService.SUBMISSION_NOT_FOUND));

        StatusBody<StatusResult>(CreateSut().RejectSubmission(ClientEntryId, null, _submissions.Object), StatusCodes.Status404NotFound);
    }

    // ---------- newsletter ----------

    [Fact]
    public async Task Newsletter_ShouldReturnCsvFile()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF, (byte)'N' };
        _newsletter.Setup(s => s.ExportCsvAsync(CampaignId, UserId)).ReturnsAsync(bytes);

        var result = await CreateSut().Newsletter(CampaignId, _newsletter.Object);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Same(bytes, file.FileContents);
        Assert.Equal("text/csv; charset=utf-8", file.ContentType);
        Assert.Equal($"newsletter-{CampaignId}.csv", file.FileDownloadName);
    }

    [Fact]
    public async Task Newsletter_ShouldReturnNotFound_WhenCampaignBelongsToAnotherOwner()
    {
        _newsletter.Setup(s => s.ExportCsvAsync(CampaignId, UserId)).ThrowsAsync(new NotFoundException(CampaignOwnership.CAMPAIGN_NOT_FOUND));

        StatusBody<StatusResult>(await CreateSut().Newsletter(CampaignId, _newsletter.Object), StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task Endpoints_ShouldUseUserFromClaim()
    {
        _submissions.Setup(s => s.ListAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int?>())).ReturnsAsync(new List<EntrySubmissionInfo>());
        _newsletter.Setup(s => s.ExportCsvAsync(It.IsAny<long>(), It.IsAny<long>())).ReturnsAsync(Array.Empty<byte>());

        await CreateSut(userId: 77).Submissions(CampaignId, null, _submissions.Object);
        await CreateSut(userId: 77).Newsletter(CampaignId, _newsletter.Object);
        CreateSut(userId: 77).ApproveSubmission(ClientEntryId, _submissions.Object);

        _submissions.Verify(s => s.ListAsync(CampaignId, 77, null), Times.Once);
        _newsletter.Verify(s => s.ExportCsvAsync(CampaignId, 77), Times.Once);
        _submissions.Verify(s => s.Approve(ClientEntryId, 77), Times.Once);
    }
}
