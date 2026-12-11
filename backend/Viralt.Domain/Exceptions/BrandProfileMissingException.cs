using Viralt.DTO.Brand;

namespace Viralt.Domain.Exceptions;

/// <summary>
/// 400 <c>BRAND_PROFILE_MISSING</c> (feature 014, FR-015): an entry that uses the brand profile, but the
/// brand has no profile for <see cref="Network"/> (null when the missing target is the brand website,
/// VisitPage).
/// </summary>
public class BrandProfileMissingException : DomainValidationException
{
    public int? Network { get; }

    public BrandProfileMissingException(string message, int? network)
        : base(message, new[] { message }, BrandCodes.BRAND_PROFILE_MISSING)
    {
        Network = network;
    }
}
