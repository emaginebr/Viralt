using System;

namespace Viralt.DTO.Storage;

/// <summary>
/// The uploaded content is not a supported image (JPEG, PNG, GIF or WEBP, detected by the file
/// signature). SVG and any other type end here. The API maps it to 400.
/// </summary>
public class InvalidImageException : Exception
{
    public const string DEFAULT_MESSAGE = "Formato de imagem não suportado (use JPG, PNG, GIF ou WEBP)";

    public InvalidImageException() : base(DEFAULT_MESSAGE)
    {
    }

    public InvalidImageException(string message) : base(message)
    {
    }
}
