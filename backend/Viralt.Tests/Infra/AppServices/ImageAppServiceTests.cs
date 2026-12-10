using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.DTO.Settings;
using Viralt.DTO.Storage;
using Viralt.Infra.AppServices;

namespace Viralt.Tests.Infra.AppServices;

public class ImageAppServiceTests
{
    private const string Region = "sa-east-1";

    private readonly Mock<IAmazonS3> _s3Mock;
    private readonly List<PutObjectRequest> _putRequests;
    private readonly S3Setting _setting;

    public ImageAppServiceTests()
    {
        _putRequests = new List<PutObjectRequest>();
        _s3Mock = new Mock<IAmazonS3>();
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PutObjectRequest, CancellationToken>((req, _) => _putRequests.Add(req))
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = System.Net.HttpStatusCode.OK });

        _setting = new S3Setting
        {
            BucketName = "emagine",
            Prefix = "viralt/",
            Region = Region,
            ServiceUrl = string.Empty,
            PublicBaseUrl = string.Empty,
            AccessKey = string.Empty,
            SecretKey = string.Empty
        };
    }

    private ImageAppService CreateSut() => new ImageAppService(_s3Mock.Object, Options.Create(_setting));

    // Full 8-byte PNG signature: the type is detected by the signature (feature 007).
    private static Stream CreateStream() => new MemoryStream(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

    private PutObjectRequest UploadAndCapture(string fileName, out string returned)
    {
        var sut = CreateSut();
        returned = sut.UploadFile(CreateStream(), fileName);
        return Assert.Single(_putRequests);
    }

    [Fact]
    public void UploadFile_ShouldUseEmagineBucket_WhenUploading()
    {
        // Act
        var request = UploadAndCapture("foto.PNG", out _);

        // Assert
        Assert.Equal("emagine", request.BucketName);
    }

    [Fact]
    public void UploadFile_ShouldPrefixKeyWithViraltAndLowercaseExtension_WhenUploading()
    {
        // Act
        var request = UploadAndCapture("foto.PNG", out _);

        // Assert
        Assert.StartsWith("viralt/", request.Key);
        Assert.EndsWith(".png", request.Key);
    }

    [Fact]
    public void UploadFile_ShouldGenerateDifferentKeys_WhenUploadingSameFileNameTwice()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        sut.UploadFile(CreateStream(), "foto.PNG");
        sut.UploadFile(CreateStream(), "foto.PNG");

        // Assert
        Assert.Equal(2, _putRequests.Count);
        Assert.NotEqual(_putRequests[0].Key, _putRequests[1].Key);
    }

    [Fact]
    public void UploadFile_ShouldInferContentType_WhenExtensionIsPng()
    {
        // Act
        var request = UploadAndCapture("foto.PNG", out _);

        // Assert
        Assert.Equal("image/png", request.ContentType);
    }

    [Fact]
    public void UploadFile_ShouldSetPublicReadAcl_WhenUploading()
    {
        // Act
        var request = UploadAndCapture("foto.PNG", out _);

        // Assert
        Assert.Equal(S3CannedACL.PublicRead, request.CannedACL);
    }

    [Fact]
    public void UploadFile_ShouldReturnNameWithoutPrefix_WhenUploadSucceeds()
    {
        // Act
        var request = UploadAndCapture("foto.PNG", out var returned);

        // Assert
        Assert.False(string.IsNullOrEmpty(returned));
        Assert.DoesNotContain("/", returned);
        Assert.Equal("viralt/" + returned, request.Key);
    }

    [Fact]
    public void UploadFile_ShouldNormalizePrefix_WhenPrefixStartsWithSlashAndLacksTrailingSlash()
    {
        // Arrange
        _setting.Prefix = "/viralt";

        // Act
        var request = UploadAndCapture("foto.PNG", out var returned);

        // Assert
        Assert.StartsWith("viralt/", request.Key);
        Assert.Equal("viralt/" + returned, request.Key);
    }

    [Fact]
    public void UploadFile_ShouldThrowS3StorageExceptionWithErrorCode_WhenS3ReturnsAccessDenied()
    {
        // Arrange
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("Access Denied") { ErrorCode = "AccessDenied" });
        var sut = CreateSut();

        // Act
        var ex = Assert.Throws<S3StorageException>(() => sut.UploadFile(CreateStream(), "foto.png"));

        // Assert
        Assert.Equal("AccessDenied", ex.ErrorCode);
    }

    [Fact]
    public void UploadFile_ShouldThrowMentioningRegion_WhenServiceUrlAndRegionAreEmpty()
    {
        // Arrange
        _setting.ServiceUrl = string.Empty;
        _setting.Region = string.Empty;
        var sut = CreateSut();

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => sut.UploadFile(CreateStream(), "foto.png"));

        // Assert
        Assert.Contains("S3__Region", ex.Message);
        _s3Mock.Verify(
            s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void GetImageUrl_ShouldReturnEmpty_WhenFileNameIsEmpty(string fileName)
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl(fileName);

        // Assert
        Assert.Equal(string.Empty, url);
    }

    [Fact]
    public void GetImageUrl_ShouldBuildAwsUrlFromSettingRegion_WhenPublicBaseUrlIsEmpty()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl("a.png");

        // Assert
        Assert.Equal($"https://emagine.s3.{Region}.amazonaws.com/viralt/a.png", url);
    }

    [Fact]
    public void GetImageUrl_ShouldUsePublicBaseUrl_WhenConfigured()
    {
        // Arrange
        _setting.PublicBaseUrl = "https://cdn.x.com/";
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl("a.png");

        // Assert
        Assert.Equal("https://cdn.x.com/viralt/a.png", url);
    }

    [Fact]
    public void GetImageUrl_ShouldUseNormalizedPrefix_WhenPrefixStartsWithSlash()
    {
        // Arrange
        _setting.Prefix = "/viralt";
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl("a.png");

        // Assert
        Assert.Equal($"https://emagine.s3.{Region}.amazonaws.com/viralt/a.png", url);
    }

    // Reading an invalid stored value must not break a page: GetImageUrl returns "" (and logs).
    [Theory]
    [InlineData("../x.png")]
    [InlineData("sub\\x.png")]
    [InlineData("/x.png")]
    [InlineData("campaigns/42/../43/x.png")]
    public void GetImageUrl_ShouldReturnEmpty_WhenStoredValueEscapesPrefix(string value)
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl(value);

        // Assert
        Assert.Equal(string.Empty, url);
    }

    // ---------- T013 (feature 007): signature detection, keys, URLs, traversal, delete, errors ----------

    private const string CampaignFolder = "campaigns/42";
    private const string StoredKey = "campaigns/42/0123456789abcdef0123456789abcdef.webp";

    private static byte[] Pad(byte[] head, int length = 64)
    {
        var bytes = new byte[Math.Max(length, head.Length)];
        head.CopyTo(bytes, 0);
        return bytes;
    }

    private static byte[] Ascii(string value) => System.Text.Encoding.ASCII.GetBytes(value);

    private static byte[] JpegBytes() => Pad(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46 });
    private static byte[] PngBytes() => Pad(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D });
    private static byte[] Gif87Bytes() => Pad(Ascii("GIF87a"));
    private static byte[] Gif89Bytes() => Pad(Ascii("GIF89a"));
    private static byte[] WebpBytes() => Pad(new byte[] { 0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50, 0x38, 0x20 });

    public static IEnumerable<object[]> AcceptedFormats() => new[]
    {
        new object[] { JpegBytes(), "jpg", "image/jpeg" },
        new object[] { PngBytes(), "png", "image/png" },
        new object[] { Gif87Bytes(), "gif", "image/gif" },
        new object[] { Gif89Bytes(), "gif", "image/gif" },
        new object[] { WebpBytes(), "webp", "image/webp" }
    };

    public static IEnumerable<object[]> RefusedContents() => new[]
    {
        new object[] { Ascii("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"></svg>") },
        new object[] { Ascii("<?xml version=\"1.0\"?><svg xmlns=\"http://www.w3.org/2000/svg\"></svg>") },
        new object[] { Ascii("%PDF-1.7\n%\u00e2\u00e3\u00cf\u00d3\n1 0 obj") },
        new object[] { Array.Empty<byte>() },
        new object[] { Ascii("not really a png, just text") },
        // Truncated signatures are not images either.
        new object[] { new byte[] { 0x89, 0x50, 0x4E, 0x47 } },
        new object[] { Ascii("GIF88a") },
        new object[] { Pad(Ascii("RIFF\0\0\0\0WAVE")) }
    };

    [Theory]
    [MemberData(nameof(AcceptedFormats))]
    public async Task UploadAsync_ShouldUseDetectedExtensionAndContentType_WhenFormatIsSupported(byte[] content, string extension, string contentType)
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var result = await sut.UploadAsync(new MemoryStream(content), CampaignFolder);

        // Assert
        var request = Assert.Single(_putRequests);
        Assert.EndsWith("." + extension, result.Key);
        Assert.Equal(contentType, result.ContentType);
        Assert.Equal(contentType, request.ContentType);
        Assert.Equal(content.Length, result.Size);
    }

    [Fact]
    public void UploadFile_ShouldUseJpegExtensionAndContentType_WhenPngNamedFileContainsJpeg()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var key = sut.UploadFile(new MemoryStream(JpegBytes()), "foto.png");

        // Assert
        var request = Assert.Single(_putRequests);
        Assert.EndsWith(".jpg", key);
        Assert.Equal("image/jpeg", request.ContentType);
    }

    [Theory]
    [MemberData(nameof(RefusedContents))]
    public async Task UploadAsync_ShouldThrowInvalidImageException_WhenContentIsNotSupportedImage(byte[] content)
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var ex = await Assert.ThrowsAsync<InvalidImageException>(() => sut.UploadAsync(new MemoryStream(content), CampaignFolder));

        // Assert
        Assert.Equal(InvalidImageException.DEFAULT_MESSAGE, ex.Message);
        _s3Mock.Verify(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void UploadFile_ShouldThrowInvalidImageException_WhenPngNamedFileIsNotAnImage()
    {
        // Arrange
        var sut = CreateSut();

        // Act & Assert
        Assert.Throws<InvalidImageException>(() => sut.UploadFile(new MemoryStream(Ascii("<svg></svg>")), "fake.png"));
        _s3Mock.Verify(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UploadAsync_ShouldBuildKeyInSubFolderWithGuidHex_WhenUploading()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var result = await sut.UploadAsync(new MemoryStream(WebpBytes()), CampaignFolder);

        // Assert
        Assert.Matches(@"^campaigns/42/[0-9a-f]{32}\.webp$", result.Key);
    }

    [Fact]
    public async Task UploadAsync_ShouldPutObjectInBucketWithPrefixedKey_WhenUploading()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var result = await sut.UploadAsync(new MemoryStream(PngBytes()), CampaignFolder);

        // Assert
        var request = Assert.Single(_putRequests);
        Assert.Equal("emagine", request.BucketName);
        Assert.Equal("viralt/" + result.Key, request.Key);
        Assert.Equal(S3CannedACL.PublicRead, request.CannedACL);
    }

    [Fact]
    public async Task UploadAsync_ShouldStoreAtPrefixRoot_WhenSubFolderIsEmpty()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var result = await sut.UploadAsync(new MemoryStream(PngBytes()), string.Empty);

        // Assert
        Assert.Matches(@"^[0-9a-f]{32}\.png$", result.Key);
        Assert.Equal("viralt/" + result.Key, Assert.Single(_putRequests).Key);
    }

    [Fact]
    public async Task UploadAsync_ShouldDetectTypeAndSize_WhenStreamIsNotSeekable()
    {
        // Arrange
        var sut = CreateSut();
        var content = new NonSeekableStream(Gif89Bytes());

        // Act
        var result = await sut.UploadAsync(content, CampaignFolder);

        // Assert
        Assert.Equal("image/gif", result.ContentType);
        Assert.Equal(Gif89Bytes().Length, result.Size);
        Assert.Single(_putRequests);
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../other")]
    [InlineData("campaigns/../other")]
    [InlineData("campaigns/./42")]
    [InlineData("campaigns\\42")]
    [InlineData("/campaigns/42")]
    [InlineData("campaigns//42")]
    [InlineData("https://evil.com/x")]
    public async Task UploadAsync_ShouldThrowArgumentException_WhenSubFolderEscapesPrefix(string subFolder)
    {
        // Arrange
        var sut = CreateSut();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => sut.UploadAsync(new MemoryStream(PngBytes()), subFolder));
        _s3Mock.Verify(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UploadAsync_ShouldThrowS3StorageException_WhenSdkReportsNoSuchBucket()
    {
        // Arrange
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("missing") { ErrorCode = "NoSuchBucket", StatusCode = System.Net.HttpStatusCode.NotFound });
        var sut = CreateSut();

        // Act
        var ex = await Assert.ThrowsAsync<S3StorageException>(() => sut.UploadAsync(new MemoryStream(PngBytes()), CampaignFolder));

        // Assert
        Assert.Equal("NoSuchBucket", ex.ErrorCode);
    }

    [Fact]
    public async Task UploadAsync_ShouldThrowS3StorageException_WhenNetworkFails()
    {
        // Arrange
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("connection refused"));
        var sut = CreateSut();

        // Act
        var ex = await Assert.ThrowsAsync<S3StorageException>(() => sut.UploadAsync(new MemoryStream(PngBytes()), CampaignFolder));

        // Assert
        Assert.True(ex.IsTransient);
    }

    [Fact]
    public async Task UploadAsync_ShouldThrowS3StorageException_WhenSdkClientFails()
    {
        // Arrange
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonClientException("client failure"));
        var sut = CreateSut();

        // Act & Assert
        await Assert.ThrowsAsync<S3StorageException>(() => sut.UploadAsync(new MemoryStream(PngBytes()), CampaignFolder));
    }

    [Fact]
    public async Task DeleteAsync_ShouldDeletePrefixedKeyInBucket_WhenKeyIsValid()
    {
        // Arrange
        _s3Mock
            .Setup(s => s.DeleteObjectAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectResponse());
        var sut = CreateSut();

        // Act
        await sut.DeleteAsync(StoredKey);

        // Assert
        _s3Mock.Verify(s => s.DeleteObjectAsync("emagine", "viralt/" + StoredKey, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task DeleteAsync_ShouldDoNothing_WhenKeyIsEmpty(string key)
    {
        // Arrange
        var sut = CreateSut();

        // Act
        await sut.DeleteAsync(key);

        // Assert
        _s3Mock.Verify(s => s.DeleteObjectAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_ShouldNotThrow_WhenProviderAnswersNotFound()
    {
        // Arrange
        _s3Mock
            .Setup(s => s.DeleteObjectAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("not found") { ErrorCode = "NoSuchKey", StatusCode = System.Net.HttpStatusCode.NotFound });
        var sut = CreateSut();

        // Act
        var ex = await Record.ExceptionAsync(() => sut.DeleteAsync(StoredKey));

        // Assert
        Assert.Null(ex);
    }

    [Fact]
    public async Task DeleteAsync_ShouldThrowS3StorageException_WhenProviderDeniesAccess()
    {
        // Arrange
        _s3Mock
            .Setup(s => s.DeleteObjectAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("denied") { ErrorCode = "AccessDenied", StatusCode = System.Net.HttpStatusCode.Forbidden });
        var sut = CreateSut();

        // Act
        var ex = await Assert.ThrowsAsync<S3StorageException>(() => sut.DeleteAsync(StoredKey));

        // Assert
        Assert.Equal("AccessDenied", ex.ErrorCode);
    }

    [Theory]
    [InlineData("../x.png")]
    [InlineData("campaigns/42/../../x.png")]
    [InlineData("campaigns\\42\\x.png")]
    [InlineData("/campaigns/42/x.png")]
    [InlineData("https://cdn.x.com/viralt/x.png")]
    public async Task DeleteAsync_ShouldThrowArgumentException_WhenKeyEscapesPrefix(string key)
    {
        // Arrange
        var sut = CreateSut();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => sut.DeleteAsync(key));
        _s3Mock.Verify(s => s.DeleteObjectAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void GetImageUrl_ShouldUsePublicBaseUrlAndPrefix_WhenKeyHasSubFolder()
    {
        // Arrange
        _setting.PublicBaseUrl = "https://cdn.x.com/";
        _setting.ServiceUrl = "http://localhost:9000";
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl(StoredKey);

        // Assert
        Assert.Equal("https://cdn.x.com/viralt/" + StoredKey, url);
    }

    [Fact]
    public void GetImageUrl_ShouldUsePathStyleServiceUrl_WhenPublicBaseUrlIsEmptyAndServiceUrlIsSet()
    {
        // Arrange
        _setting.ServiceUrl = "http://localhost:9000/";
        _setting.Region = string.Empty;
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl(StoredKey);

        // Assert
        Assert.Equal("http://localhost:9000/emagine/viralt/" + StoredKey, url);
    }

    [Fact]
    public void GetImageUrl_ShouldUseAwsVirtualHostedUrl_WhenOnlyRegionIsSet()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl(StoredKey);

        // Assert
        Assert.Equal($"https://emagine.s3.{Region}.amazonaws.com/viralt/{StoredKey}", url);
    }

    [Theory]
    [InlineData("http://old.example.com/img/logo.png")]
    [InlineData("https://old.example.com/img/logo.png?v=2")]
    [InlineData("HTTPS://OLD.EXAMPLE.COM/A.PNG")]
    public void GetImageUrl_ShouldReturnLegacyUrlUnchanged_WhenValueIsHttpLink(string legacy)
    {
        // Arrange
        _setting.PublicBaseUrl = "https://cdn.x.com";
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl(legacy);

        // Assert
        Assert.Equal(legacy, url);
    }

    [Fact]
    public void GetImageUrl_ShouldReturnEmpty_WhenValueIsWhitespace()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var url = sut.GetImageUrl("   ");

        // Assert
        Assert.Equal(string.Empty, url);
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

    [S3IntegrationFact]
    [Trait("Category", "S3Integration")]
    public async Task UploadFile_ShouldBePubliclyReadable_WhenUsingRealBucket()
    {
        // Arrange
        var setting = new S3Setting
        {
            BucketName = Env("S3__BucketName") ?? "emagine",
            Prefix = Env("S3__Prefix") ?? "viralt/",
            Region = Env("S3__Region") ?? string.Empty,
            ServiceUrl = Env("S3__ServiceUrl") ?? string.Empty,
            PublicBaseUrl = Env("S3__PublicBaseUrl") ?? string.Empty,
            AccessKey = Env("S3__AccessKey") ?? string.Empty,
            SecretKey = Env("S3__SecretKey") ?? string.Empty
        };

        var credentials = new BasicAWSCredentials(setting.AccessKey, setting.SecretKey);
        using IAmazonS3 client = string.IsNullOrWhiteSpace(setting.ServiceUrl)
            ? new AmazonS3Client(credentials, RegionEndpoint.GetBySystemName(setting.Region))
            : new AmazonS3Client(credentials, new AmazonS3Config { ServiceURL = setting.ServiceUrl, ForcePathStyle = true });

        var sut = new ImageAppService(client, Options.Create(setting));
        var content = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        // Act
        var name = sut.UploadFile(new MemoryStream(content), "integration-test.png");
        var url = sut.GetImageUrl(name);

        try
        {
            using var http = new HttpClient();
            using var response = await http.GetAsync(url);

            // Assert
            Assert.True(response.IsSuccessStatusCode, $"GET {url} returned {(int)response.StatusCode}");
            Assert.Equal(content, await response.Content.ReadAsByteArrayAsync());
        }
        finally
        {
            var prefix = setting.Prefix.Trim('/') + "/";
            await client.DeleteObjectAsync(setting.BucketName, prefix + name);
        }
    }

    private static string Env(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public sealed class S3IntegrationFactAttribute : FactAttribute
    {
        public S3IntegrationFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("S3__AccessKey")))
                Skip = "S3__AccessKey not set; skipping S3 integration test.";
        }
    }
}
