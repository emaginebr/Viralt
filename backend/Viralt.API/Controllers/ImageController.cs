using System;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Viralt.DTO.Domain;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class ImageController : ViraltControllerBase
{
    public const long MAX_IMAGE_BYTES = 5 * 1024 * 1024;
    private static readonly string[] ALLOWED_EXTENSIONS = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

    private readonly IImageAppService _imageAppService;

    public ImageController(IImageAppService imageAppService)
    {
        _imageAppService = imageAppService;
    }

    /// <summary>
    /// Uploads an image of the organizer to S3 (bucket <c>emagine</c>, prefix <c>viralt/</c>, unique
    /// name) and returns its public URL in <c>value</c>.
    /// </summary>
    [HttpPost("uploadImageUser")]
    [RequestSizeLimit(MAX_IMAGE_BYTES + 64 * 1024)]
    [ProducesResponseType(typeof(StringResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status400BadRequest)]
    public IActionResult UploadImageUser(IFormFile file)
    {
        try
        {
            // Requires an authenticated organizer (claim sub).
            _ = CurrentUserId;

            if (file == null || file.Length == 0)
                return BadRequest(Fail("Nenhum arquivo enviado"));
            if (file.Length > MAX_IMAGE_BYTES)
                return BadRequest(Fail("A imagem deve ter no máximo 5 MB"));

            var extension = (Path.GetExtension(file.FileName ?? string.Empty) ?? string.Empty).ToLowerInvariant();
            var isImage = (file.ContentType ?? string.Empty).StartsWith("image/", StringComparison.OrdinalIgnoreCase);
            if (!isImage || !ALLOWED_EXTENSIONS.Contains(extension))
                return BadRequest(Fail("Formato de imagem não suportado (use JPG, PNG, GIF ou WEBP)"));

            using var stream = file.OpenReadStream();
            var fileName = _imageAppService.UploadFile(stream, file.FileName);
            return Ok(new StringResult
            {
                Sucesso = true,
                Value = _imageAppService.GetImageUrl(fileName)
            });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
