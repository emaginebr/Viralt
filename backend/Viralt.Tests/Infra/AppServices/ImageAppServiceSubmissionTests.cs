using System.Text;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.DTO.Settings;
using Viralt.DTO.Storage;
using Viralt.Infra.AppServices;

namespace Viralt.Tests.Infra.AppServices;

/// <summary>
/// T022 (feature 009, research R3/R4) — participant files of the moderated entries:
/// <see cref="ImageAppService.UploadSubmissionAsync"/> (JPG/PNG/WEBP/GIF/PDF by signature, ≤ 10 MB,
/// <see cref="S3CannedACL.Private"/>, key <c>submissions/{campaignId}/{guid}.{ext}</c>) and
/// <see cref="ImageAppService.OpenReadAsync"/>. The S3 client is mocked.
/// </summary>
public class ImageAppServiceSubmissionTests
{
    private const string Folder = "submissions/42";

    private readonly Mock<IAmazonS3> _s3Mock = new();
    private readonly List<PutObjectRequest> _putRequests = new();
    private readonly S3Setting _setting = new()
    {
        BucketName = "emagine",
        Prefix = "viralt/",
        Region = "sa-east-1",
        ServiceUrl = string.Empty,
        PublicBaseUrl = string.Empty,
        AccessKey = string.Empty,
        SecretKey = string.Empty
    };

    public ImageAppServiceSubmissionTests()
    {
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PutObjectRequest, CancellationToken>((req, _) => _putRequests.Add(req))
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = System.Net.HttpStatusCode.OK });
    }

    private ImageAppService CreateSut() => new(_s3Mock.Object, Options.Create(_setting));

    private static byte[] Pad(byte[] head, int length = 64)
    {
        var bytes = new byte[Math.Max(length, head.Length)];
        head.CopyTo(bytes, 0);
        return bytes;
    }

    private static byte[] Ascii(string value) => Encoding.ASCII.GetBytes(value);

    private static byte[] JpegBytes() => Pad(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46 });
    private static byte[] PngBytes() => Pad(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D });
    private static byte[] GifBytes() => Pad(Ascii("GIF89a"));
    private static byte[] WebpBytes() => Pad(new byte[] { 0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50, 0x38, 0x20 });
    private static byte[] PdfBytes() => Pad(Ascii("%PDF-1.7\n%âãÏÓ\n1 0 obj"));

    public static IEnumerable<object[]> AcceptedFiles() => new[]
    {
        new object[] { JpegBytes(), "jpg", "image/jpeg" },
        new object[] { PngBytes(), "png", "image/png" },
        new object[] { WebpBytes(), "webp", "image/webp" },
        new object[] { GifBytes(), "gif", "image/gif" },
        new object[] { PdfBytes(), "pdf", "application/pdf" }
    };

    public static IEnumerable<object[]> RefusedFiles() => new[]
    {
        // Windows executable renamed to .jpg/.pdf: the name is never trusted, only the signature.
        new object[] { Pad(new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00 }) },
        // ELF binary.
        new object[] { Pad(new byte[] { 0x7F, 0x45, 0x4C, 0x46, 0x02, 0x01, 0x01 }) },
        new object[] { Ascii("<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>") },
        new object[] { Ascii("<html><script>alert(1)</script></html>") },
        new object[] { Pad(Ascii("PK\u0003\u0004")) }, // zip / docx
        new object[] { Ascii("%PDF") },                // truncated PDF signature
        new object[] { Ascii("not a file") }
    };

    [Theory]
    [MemberData(nameof(AcceptedFiles))]
    public async Task UploadSubmissionAsync_ShouldStorePrivatelyWithDetectedType_WhenSignatureIsAccepted(byte[] content, string extension, string contentType)
    {
        var result = await CreateSut().UploadSubmissionAsync(new MemoryStream(content), Folder);

        var request = Assert.Single(_putRequests);
        Assert.Equal(S3CannedACL.Private, request.CannedACL);
        Assert.Equal("emagine", request.BucketName);
        Assert.Equal(contentType, request.ContentType);
        Assert.Equal(contentType, result.ContentType);
        Assert.Matches($"^submissions/42/[0-9a-f]{{32}}\\.{extension}$", result.Key);
        Assert.Equal("viralt/" + result.Key, request.Key);
        Assert.Equal(content.Length, result.Size);
    }

    [Theory]
    [MemberData(nameof(RefusedFiles))]
    public async Task UploadSubmissionAsync_ShouldThrowInvalidType_WhenSignatureIsNotAccepted(byte[] content)
    {
        var ex = await Assert.ThrowsAsync<InvalidSubmissionFileException>(
            () => CreateSut().UploadSubmissionAsync(new MemoryStream(content), Folder));

        Assert.False(ex.TooLarge);
        Assert.Equal(InvalidSubmissionFileException.INVALID_TYPE_MESSAGE, ex.Message);
        Assert.Empty(_putRequests);
    }

    [Fact]
    public async Task UploadSubmissionAsync_ShouldThrowInvalidType_WhenFileIsEmpty()
    {
        var ex = await Assert.ThrowsAsync<InvalidSubmissionFileException>(
            () => CreateSut().UploadSubmissionAsync(new MemoryStream(), Folder));

        Assert.False(ex.TooLarge);
        Assert.Empty(_putRequests);
    }

    [Fact]
    public async Task UploadSubmissionAsync_ShouldThrowTooLarge_WhenFileHasMoreThan10MB()
    {
        var content = Pad(PdfBytes(), (int)SubmissionFileRules.MAX_BYTES + 1);

        var ex = await Assert.ThrowsAsync<InvalidSubmissionFileException>(
            () => CreateSut().UploadSubmissionAsync(new MemoryStream(content), Folder));

        Assert.True(ex.TooLarge);
        Assert.Equal(InvalidSubmissionFileException.TOO_LARGE_MESSAGE, ex.Message);
        Assert.Empty(_putRequests);
    }

    [Fact]
    public async Task UploadSubmissionAsync_ShouldAccept_WhenFileHasExactly10MB()
    {
        var content = Pad(JpegBytes(), (int)SubmissionFileRules.MAX_BYTES);

        var result = await CreateSut().UploadSubmissionAsync(new MemoryStream(content), Folder);

        Assert.Equal(SubmissionFileRules.MAX_BYTES, result.Size);
        Assert.Single(_putRequests);
    }

    [Fact]
    public async Task UploadSubmissionAsync_ShouldThrowTooLarge_WhenNonSeekableStreamHasMoreThan10MB()
    {
        var content = new NonSeekableStream(Pad(PngBytes(), (int)SubmissionFileRules.MAX_BYTES + 10));

        var ex = await Assert.ThrowsAsync<InvalidSubmissionFileException>(
            () => CreateSut().UploadSubmissionAsync(content, Folder));

        Assert.True(ex.TooLarge);
        Assert.Empty(_putRequests);
    }

    [Fact]
    public async Task UploadSubmissionAsync_ShouldDetectPdf_WhenStreamIsNotSeekable()
    {
        var result = await CreateSut().UploadSubmissionAsync(new NonSeekableStream(PdfBytes()), Folder);

        Assert.Equal("application/pdf", result.ContentType);
        Assert.Equal(S3CannedACL.Private, Assert.Single(_putRequests).CannedACL);
    }

    [Fact]
    public async Task UploadSubmissionAsync_ShouldUseFolderOfCampaign_FromSubmissionFileRules()
    {
        var result = await CreateSut().UploadSubmissionAsync(new MemoryStream(PngBytes()), SubmissionFileRules.FolderFor(7));

        Assert.StartsWith("submissions/7/", result.Key);
    }

    [Theory]
    [InlineData("../submissions/42")]
    [InlineData("submissions/../campaigns/1")]
    [InlineData("/submissions/42")]
    public async Task UploadSubmissionAsync_ShouldThrowArgumentException_WhenFolderEscapesPrefix(string folder)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => CreateSut().UploadSubmissionAsync(new MemoryStream(PngBytes()), folder));
        Assert.Empty(_putRequests);
    }

    [Fact]
    public async Task UploadSubmissionAsync_ShouldThrowS3StorageException_WhenProviderFails()
    {
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("denied") { ErrorCode = "AccessDenied", StatusCode = System.Net.HttpStatusCode.Forbidden });

        var ex = await Assert.ThrowsAsync<S3StorageException>(() => CreateSut().UploadSubmissionAsync(new MemoryStream(PdfBytes()), Folder));

        Assert.Equal("AccessDenied", ex.ErrorCode);
    }

    [Fact]
    public async Task UploadAsync_ShouldSetPublicReadAcl_ForCampaignImages()
    {
        await CreateSut().UploadAsync(new MemoryStream(PngBytes()), "campaigns/1");

        Assert.Equal(S3CannedACL.PublicRead, Assert.Single(_putRequests).CannedACL);
    }

    [Fact]
    public async Task UploadSubmissionAsync_ShouldKeepPrivateAcl_WhenCampaignImagesArePublic()
    {
        var sut = CreateSut();

        await sut.UploadAsync(new MemoryStream(PngBytes()), "campaigns/1");
        await sut.UploadSubmissionAsync(new MemoryStream(PngBytes()), Folder);

        Assert.Equal(2, _putRequests.Count);
        Assert.Equal(S3CannedACL.PublicRead, _putRequests[0].CannedACL);
        Assert.Equal(S3CannedACL.Private, _putRequests[1].CannedACL);
    }

    // ---------- OpenReadAsync ----------

    [Fact]
    public async Task OpenReadAsync_ShouldReadPrefixedKeyIntoMemoryWithContentType()
    {
        GetObjectRequest captured = null;
        var response = new GetObjectResponse { ResponseStream = new MemoryStream(PdfBytes()) };
        response.Headers.ContentType = "application/pdf";
        _s3Mock
            .Setup(s => s.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<GetObjectRequest, CancellationToken>((req, _) => captured = req)
            .ReturnsAsync(response);

        var file = await CreateSut().OpenReadAsync("submissions/42/0123456789abcdef0123456789abcdef.pdf");

        Assert.Equal("emagine", captured.BucketName);
        Assert.Equal("viralt/submissions/42/0123456789abcdef0123456789abcdef.pdf", captured.Key);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal(PdfBytes().Length, file.Length);
        Assert.Equal(0, file.Content.Position);
        using var copy = new MemoryStream();
        await file.Content.CopyToAsync(copy);
        Assert.Equal(PdfBytes(), copy.ToArray());
    }

    [Fact]
    public async Task OpenReadAsync_ShouldThrowS3StorageException_WhenKeyDoesNotExist()
    {
        _s3Mock
            .Setup(s => s.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("missing") { ErrorCode = "NoSuchKey", StatusCode = System.Net.HttpStatusCode.NotFound });

        await Assert.ThrowsAsync<S3StorageException>(() => CreateSut().OpenReadAsync("submissions/42/x.pdf"));
    }

    [Theory]
    [InlineData("../secret.pdf")]
    [InlineData("submissions/../../x")]
    [InlineData("https://evil.com/x.pdf")]
    public async Task OpenReadAsync_ShouldThrowArgumentException_WhenKeyEscapesPrefix(string key)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => CreateSut().OpenReadAsync(key));
        _s3Mock.Verify(s => s.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class NonSeekableStream : MemoryStream
    {
        public NonSeekableStream(byte[] buffer) : base(buffer) { }
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();
    }
}
