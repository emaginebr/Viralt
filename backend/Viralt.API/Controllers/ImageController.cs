using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Viralt.Domain.Services;
using Viralt.DTO.Domain;
using Viralt.DTO.Storage;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class ImageController : ViraltControllerBase
{
    public const long MAX_IMAGE_BYTES = 5 * 1024 * 1024;
    public const string NO_FILE = "Nenhum arquivo enviado";
    public const string FILE_TOO_LARGE = "A imagem deve ter no máximo 5 MB";

    private readonly IImageAppService _imageAppService;

    public ImageController(IImageAppService imageAppService)
    {
        _imageAppService = imageAppService;
    }

    /// <summary>
    /// Uploads an image of the organizer to S3 (bucket <c>emagine</c>, prefix <c>viralt/</c>, key
    /// <c>users/{userId}/{guid}.{ext}</c>) and returns its public URL in <c>value</c>. The type is
    /// detected by the file signature (JPG, PNG, GIF or WEBP); SVG and anything else are refused.
    /// </summary>
    /// <response code="200">Image stored; <c>value</c> holds the public URL.</response>
    /// <response code="400">No file, larger than 5 MB or unsupported format.</response>
    /// <response code="401">Not authenticated.</response>
    /// <response code="502">Storage failure (generic message).</response>
    [HttpPost("uploadImageUser")]
    [RequestSizeLimit(MAX_IMAGE_BYTES + 64 * 1024)]
    [ProducesResponseType(typeof(StringResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> UploadImageUser(IFormFile file, CancellationToken cancellationToken)
    {
        try
        {
            // Requires an authenticated organizer (claim sub).
            var userId = CurrentUserId;

            if (file == null || file.Length == 0)
                return BadRequest(Fail(NO_FILE));
            if (file.Length > MAX_IMAGE_BYTES)
                return BadRequest(Fail(FILE_TOO_LARGE));

            await using var stream = file.OpenReadStream();
            var upload = await _imageAppService.UploadAsync(stream, $"users/{userId}", cancellationToken);
            return Ok(new StringResult
            {
                Sucesso = true,
                Value = _imageAppService.GetImageUrl(upload.Key)
            });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Uploads a campaign image (logo, cover, background or prize) of the authenticated organizer to
    /// <c>campaigns/{userId}/{guid}.{ext}</c> under the S3 prefix. The type is detected by the file
    /// signature (JPG, PNG, GIF or WEBP; SVG and anything else are refused). The client stores
    /// <c>key</c> in the campaign/prize and displays <c>url</c>.
    /// </summary>
    /// <param name="file">Image (<c>multipart/form-data</c> field <c>file</c>), up to 5 MB.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200"><c>{ sucesso: true, key, url }</c>.</response>
    /// <response code="400">"Nenhum arquivo enviado", "A imagem deve ter no máximo 5 MB" or
    /// "Formato de imagem não suportado (use JPG, PNG, GIF ou WEBP)".</response>
    /// <response code="401">Not authenticated.</response>
    /// <response code="502">Storage failure (generic message, no key or bucket).</response>
    [HttpPost("campaign")]
    [RequestSizeLimit(MAX_IMAGE_BYTES + 64 * 1024)]
    [ProducesResponseType(typeof(ImageUploadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Campaign(IFormFile file, CancellationToken cancellationToken)
    {
        try
        {
            var userId = CurrentUserId;

            if (file == null || file.Length == 0)
                return BadRequest(Fail(NO_FILE));
            if (file.Length > MAX_IMAGE_BYTES)
                return BadRequest(Fail(FILE_TOO_LARGE));

            await using var stream = file.OpenReadStream();
            var upload = await _imageAppService.UploadAsync(stream, CampaignImageRules.FolderFor(userId), cancellationToken);
            return Ok(new ImageUploadResponse
            {
                Sucesso = true,
                Key = upload.Key,
                Url = _imageAppService.GetImageUrl(upload.Key)
            });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
