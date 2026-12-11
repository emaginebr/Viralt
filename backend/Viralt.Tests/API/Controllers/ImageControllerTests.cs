using System.Net;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Viralt.API.Controllers;
using Viralt.DTO.Domain;
using Viralt.DTO.Storage;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T023 — <c>POST /api/image/campaign</c> (contracts/image-api.md): 200 with <c>{ sucesso, key, url }</c>,
/// the three 400 messages, 502 with a generic message when the storage fails, and 401 through the
/// <see cref="AuthorizeAttribute"/> / missing <c>sub</c> claim.
/// </summary>
public class ImageControllerTests
{
    private const long UserId = 42;
    private const string StoredKey = "campaigns/42/3f2a9c00000000000000000000000c1a.webp";
    private const string StoredUrl = "https://cdn.example.com/viralt/campaigns/42/3f2a9c00000000000000000000000c1a.webp";

    private readonly Mock<IImageAppService> _imageAppService = new();

    private ImageController CreateSut(long? userId = UserId)
    {
        var identity = userId.HasValue
            ? new ClaimsIdentity(new[] { new Claim("sub", userId.Value.ToString()) }, "Test")
            : new ClaimsIdentity();
        return new ImageController(_imageAppService.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static IFormFile File(byte[] content) =>
        new FormFile(new MemoryStream(content), 0, content.Length, "file", "imagem.png");

    // Declares a length without allocating it: the controller must refuse it before reading.
    private static IFormFile FileWithLength(long length) =>
        new FormFile(new MemoryStream(new byte[] { 0x89, 0x50 }), 0, length, "file", "grande.png");

    private static readonly byte[] PngBytes = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private static string Message(IActionResult result, int expectedStatus)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(expectedStatus, objectResult.StatusCode);
        var status = Assert.IsAssignableFrom<StatusResult>(objectResult.Value);
        Assert.False(status.Sucesso);
        return status.Mensagem;
    }

    // ---------- 200 ----------

    [Fact]
    public async Task Campaign_ShouldReturnKeyAndUrl_WhenImageIsValid()
    {
        // Arrange
        _imageAppService
            .Setup(s => s.UploadAsync(It.IsAny<Stream>(), "campaigns/42", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ImageUploadResult { Key = StoredKey, ContentType = "image/webp", Size = PngBytes.Length });
        _imageAppService.Setup(s => s.GetImageUrl(StoredKey)).Returns(StoredUrl);

        // Act
        var result = await CreateSut().Campaign(File(PngBytes), null, CancellationToken.None);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result);
        var body = Assert.IsType<ImageUploadResponse>(ok.Value);
        Assert.True(body.Sucesso);
        Assert.Equal(StoredKey, body.Key);
        Assert.Equal(StoredUrl, body.Url);
    }

    [Fact]
    public async Task Campaign_ShouldUploadToFolderOfCurrentUser_WhenImageIsValid()
    {
        // Arrange
        byte[] uploaded = null;
        _imageAppService
            .Setup(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<Stream, string, CancellationToken>((stream, _, _) =>
            {
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                uploaded = copy.ToArray();
            })
            .ReturnsAsync(new ImageUploadResult { Key = StoredKey });

        // Act
        await CreateSut().Campaign(File(PngBytes), null, CancellationToken.None);

        // Assert: folder campaigns/{userId} from the claim, content passed through untouched
        _imageAppService.Verify(s => s.UploadAsync(It.IsAny<Stream>(), "campaigns/42", It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(PngBytes, uploaded);
    }

    // ---------- 400 ----------

    [Fact]
    public async Task Campaign_ShouldReturnBadRequest_WhenNoFileIsSent()
    {
        var result = await CreateSut().Campaign(null, null, CancellationToken.None);

        Assert.Equal("Nenhum arquivo enviado", Message(result, StatusCodes.Status400BadRequest));
        _imageAppService.Verify(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Campaign_ShouldReturnBadRequest_WhenFileIsEmpty()
    {
        var result = await CreateSut().Campaign(File(Array.Empty<byte>()), null, CancellationToken.None);

        Assert.Equal("Nenhum arquivo enviado", Message(result, StatusCodes.Status400BadRequest));
        _imageAppService.Verify(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Campaign_ShouldReturnBadRequest_WhenFileIsLargerThan5Mb()
    {
        var result = await CreateSut().Campaign(FileWithLength(5 * 1024 * 1024 + 1), null, CancellationToken.None);

        Assert.Equal("A imagem deve ter no máximo 5 MB", Message(result, StatusCodes.Status400BadRequest));
        _imageAppService.Verify(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Campaign_ShouldAcceptFile_WhenFileHasExactly5Mb()
    {
        // Arrange
        var content = new byte[5 * 1024 * 1024];
        _imageAppService
            .Setup(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ImageUploadResult { Key = StoredKey });

        // Act
        var result = await CreateSut().Campaign(File(content), null, CancellationToken.None);

        // Assert
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task Campaign_ShouldReturnBadRequest_WhenFormatIsNotSupported()
    {
        // Arrange: the service detects the type by signature (SVG, PDF, fake .png...)
        _imageAppService
            .Setup(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidImageException());

        // Act
        var result = await CreateSut().Campaign(File(System.Text.Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"/>")), null, CancellationToken.None);

        // Assert
        Assert.Equal("Formato de imagem não suportado (use JPG, PNG, GIF ou WEBP)", Message(result, StatusCodes.Status400BadRequest));
    }

    // ---------- 502 ----------

    [Fact]
    public async Task Campaign_ShouldReturnBadGatewayWithGenericMessage_WhenStorageFails()
    {
        // Arrange: the provider message carries the bucket and the key, which must not leak
        _imageAppService
            .Setup(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new S3StorageException("PutObject failed on bucket emagine key viralt/campaigns/42/abc.png",
                HttpStatusCode.ServiceUnavailable, "SlowDown"));

        // Act
        var result = await CreateSut().Campaign(File(PngBytes), null, CancellationToken.None);

        // Assert
        var message = Message(result, StatusCodes.Status502BadGateway);
        Assert.Equal("Não foi possível salvar a imagem agora. Tente novamente em instantes.", message);
        Assert.Equal(ViraltControllerBase.STORAGE_UNAVAILABLE, message);
        Assert.DoesNotContain("emagine", message);
        Assert.DoesNotContain("campaigns/", message);
    }

    // ---------- 401 ----------

    [Fact]
    public void Campaign_ShouldRequireAuthentication()
    {
        var onController = typeof(ImageController).GetCustomAttribute<AuthorizeAttribute>();
        var method = typeof(ImageController).GetMethod(nameof(ImageController.Campaign))!;

        Assert.NotNull(onController);
        Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public async Task Campaign_ShouldReturnUnauthorized_WhenUserClaimIsMissing()
    {
        var result = await CreateSut(userId: null).Campaign(File(PngBytes), null, CancellationToken.None);

        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, objectResult.StatusCode);
        _imageAppService.Verify(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Campaign_ShouldBeMappedToPostCampaign()
    {
        var method = typeof(ImageController).GetMethod(nameof(ImageController.Campaign))!;

        var post = Assert.Single(method.GetCustomAttributes<HttpPostAttribute>());
        Assert.Equal("campaign", post.Template);
        Assert.Equal("api/[controller]", typeof(ImageController).GetCustomAttribute<RouteAttribute>()!.Template);
    }
}
