using System.Net;
using ModelContextProtocol.Protocol;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T037 — moderation tools: submissions list (status filter, paging), private file as embedded content
/// (image → <see cref="ImageContentBlock"/>, PDF → <see cref="EmbeddedResourceBlock"/>, &gt; 10 MB →
/// <c>FILE_TOO_LARGE</c>), approve/reject and the gallery.
/// </summary>
public class SubmissionToolsTests
{
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 9, 9 };
    private static readonly byte[] Pdf = "%PDF-1.7\n1 0 obj\n"u8.ToArray();

    private readonly McpHarness _h = new();
    private readonly SubmissionTools _sut;

    public SubmissionToolsTests()
    {
        _sut = _h.Tool<SubmissionTools>();
    }

    [Fact]
    public async Task EntrySubmissionsList_ShouldFilterByStatus_AndPage()
    {
        _h.Api.OnJson("GET", "api/Client/submissions/5?status=2", """[{"clientEntryId":1},{"clientEntryId":2}]""");

        var page = McpHarness.Structured(await _sut.EntrySubmissionsList(5, status: 2, take: 1));

        page["items"]!.AsArray().Should().ContainSingle();
        page["nextSkip"]!.GetValue<int>().Should().Be(1);
    }

    [Fact]
    public async Task EntrySubmissionsList_ShouldRefuseAnUnknownStatus()
    {
        McpHarness.ErrorCode(await _sut.EntrySubmissionsList(5, status: 4)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task EntrySubmissionsList_ShouldReturnNotFound_ForACampaignOfAnotherOwner()
    {
        _h.Api.On("GET", "api/Client/submissions/99", HttpStatusCode.NotFound, null);

        McpHarness.ErrorCode(await _sut.EntrySubmissionsList(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task GetFile_ShouldReturnAnImageAsImageContent()
    {
        _h.Api.On("GET", "api/Client/submission-file/31", _ => FakeViraltApi.Bytes(Png, "image/png"));

        var result = await _sut.EntrySubmissionGetFile(31);

        McpHarness.ShouldSucceed(result);
        var image = result.Content.OfType<ImageContentBlock>().Should().ContainSingle().Subject;
        image.MimeType.Should().Be("image/png");
        image.DecodedData.ToArray().Should().Equal(Png);
        result.Content.OfType<EmbeddedResourceBlock>().Should().BeEmpty();
        var structured = McpHarness.Structured(result);
        structured["sizeBytes"]!.GetValue<int>().Should().Be(Png.Length);
        structured.ToJsonString().Should().NotContain("http");
    }

    [Fact]
    public async Task GetFile_ShouldReturnAPdfAsEmbeddedResource()
    {
        _h.Api.On("GET", "api/Client/submission-file/32", _ => FakeViraltApi.Bytes(Pdf, "application/pdf"));

        var result = await _sut.EntrySubmissionGetFile(32);

        var block = result.Content.OfType<EmbeddedResourceBlock>().Should().ContainSingle().Subject;
        var blob = block.Resource.Should().BeOfType<BlobResourceContents>().Subject;
        blob.MimeType.Should().Be("application/pdf");
        blob.Uri.Should().Be("viralt://submission-file/32");
        blob.DecodedData.ToArray().Should().Equal(Pdf);
        result.Content.OfType<ImageContentBlock>().Should().BeEmpty();
    }

    [Fact]
    public async Task GetFile_ShouldRefuseFilesAbove10MB()
    {
        _h.Api.On("GET", "api/Client/submission-file/33", _ => FakeViraltApi.Bytes(new byte[SubmissionTools.MAX_FILE_BYTES + 1], "application/pdf"));

        McpHarness.ErrorCode(await _sut.EntrySubmissionGetFile(33)).Should().Be(ApiErrorCodes.FILE_TOO_LARGE);
    }

    [Fact]
    public async Task GetFile_ShouldRefuseFilesAbove10MB_EvenWithoutContentLength()
    {
        _h.Api.On("GET", "api/Client/submission-file/34", _ =>
        {
            var content = new StreamContent(new NonSeekableStream(new byte[SubmissionTools.MAX_FILE_BYTES + 10]));
            content.Headers.ContentType = new("application/pdf");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });

        McpHarness.ErrorCode(await _sut.EntrySubmissionGetFile(34)).Should().Be(ApiErrorCodes.FILE_TOO_LARGE);
    }

    [Fact]
    public async Task GetFile_ShouldReturnNotFound_ForASubmissionOfAnotherOwner()
    {
        _h.Api.On("GET", "api/Client/submission-file/99", HttpStatusCode.NotFound, null);

        McpHarness.ErrorCode(await _sut.EntrySubmissionGetFile(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task Approve_ShouldPostApprove()
    {
        _h.Api.OnJson("POST", "api/Client/submissions/31/approve", """{"clientEntryId":31,"status":1}""");

        McpHarness.ShouldSucceed(await _sut.EntrySubmissionApprove(31));
    }

    [Fact]
    public async Task Approve_ShouldForwardTheConflictCode()
    {
        _h.Api.On("POST", "api/Client/submissions/31/approve", HttpStatusCode.Conflict,
            """{"sucesso":false,"code":"SUBMISSION_ALREADY_REVIEWED","mensagem":"Envio já revisado."}""");

        McpHarness.ErrorCode(await _sut.EntrySubmissionApprove(31)).Should().Be("SUBMISSION_ALREADY_REVIEWED");
    }

    [Fact]
    public async Task Reject_ShouldPostTheTrimmedReason()
    {
        _h.Api.OnJson("POST", "api/Client/submissions/31/reject", """{"clientEntryId":31,"status":3}""");

        await _sut.EntrySubmissionReject(31, "  Comprovante ilegível ");

        _h.Api.Requests.Single().BodyObject["reason"]!.GetValue<string>().Should().Be("Comprovante ilegível");
    }

    [Fact]
    public async Task GallerySubmissionsList_ShouldPageTheSubmissions()
    {
        _h.Api.OnJson("GET", "api/Submission/listbycampaign/5", """{"sucesso":true,"submissions":[{"submissionId":1},{"submissionId":2}]}""");

        var page = McpHarness.Structured(await _sut.GallerySubmissionsList(5));

        page["totalCount"]!.GetValue<int>().Should().Be(2);
    }

    [Fact]
    public async Task GallerySubmissionModerate_ShouldPostSubmissionIdAndStatus()
    {
        _h.Api.OnJson("POST", "api/Submission/moderate", """{"sucesso":true,"submissions":[{"submissionId":8,"status":1}]}""");

        var result = await _sut.GallerySubmissionModerate(8, 1);

        var body = _h.Api.Requests.Single().BodyObject;
        body["submissionId"]!.GetValue<long>().Should().Be(8);
        body["status"]!.GetValue<int>().Should().Be(1);
        McpHarness.Structured(result)["submissionId"]!.GetValue<int>().Should().Be(8);
    }

    [Fact]
    public async Task GallerySubmissionModerate_ShouldRefuseAnUnknownStatus()
    {
        McpHarness.ErrorCode(await _sut.GallerySubmissionModerate(8, 3)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    private sealed class NonSeekableStream : MemoryStream
    {
        public NonSeekableStream(byte[] buffer) : base(buffer)
        {
        }

        public override bool CanSeek => false;
    }
}
