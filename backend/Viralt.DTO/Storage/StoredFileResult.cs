using System.IO;

namespace Viralt.DTO.Storage;

/// <summary>Content of a stored object read by <c>IImageAppService.OpenReadAsync</c>. The caller disposes <see cref="Content"/>.</summary>
public class StoredFileResult
{
    public Stream Content { get; set; }

    /// <summary>Content-Type stored with the object (may be empty).</summary>
    public string ContentType { get; set; } = string.Empty;

    public long Length { get; set; }
}
