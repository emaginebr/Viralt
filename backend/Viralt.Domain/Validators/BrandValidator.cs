using FluentValidation;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Utils;
using Viralt.DTO.Brand;

namespace Viralt.Domain.Validators;

/// <summary>
/// Input rules of <c>POST api/Brand/insert|update</c> (feature 014, contracts/api-brands.md): name 1–120
/// after trim; website http(s) ≤ 500; contact e-mail valid ≤ 260; profiles of known networks with a URL
/// of the network domain (Instagram normalized), at most one per network except the extra links (99),
/// up to 10 extra links with a 1–80 label. Profile failures carry <see cref="BrandCodes.INVALID_BRAND_PROFILE"/>.
/// Limit, ownership, slug and logo need the database or the current row and live in <see cref="BrandService"/>.
/// </summary>
public class BrandValidator : AbstractValidator<BrandSaveInfo>
{
    public const string MSG_NAME_REQUIRED = "Informe o nome da marca.";
    public const string MSG_NAME_TOO_LONG = "O nome da marca pode ter no máximo 120 caracteres.";
    public const string MSG_WEBSITE_INVALID = "Informe o site com http:// ou https:// (até 500 caracteres).";
    public const string MSG_EMAIL_INVALID = "Informe um e-mail de contato válido (até 260 caracteres).";
    public const string MSG_NETWORK_UNKNOWN = "Rede social desconhecida.";
    public const string MSG_PROFILE_URL_INVALID = "O endereço do perfil {0} não é válido para essa rede.";
    public const string MSG_PROFILE_DUPLICATE = "Informe no máximo um perfil por rede ({0}).";
    public const string MSG_LINK_LABEL = "Cada link extra precisa de um rótulo de 1 a 80 caracteres.";
    public const string MSG_TOO_MANY_LINKS = "A marca pode ter no máximo 10 links extras.";

    public BrandValidator()
    {
        RuleFor(x => x.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage(MSG_NAME_REQUIRED)
            .DependentRules(() =>
            {
                RuleFor(x => x.Name)
                    .Must(name => name.Trim().Length <= Brand.NAME_MAX_LENGTH)
                    .WithMessage(MSG_NAME_TOO_LONG);
            });

        RuleFor(x => x.WebsiteUrl)
            .Must(url => url.Trim().Length <= Brand.URL_MAX_LENGTH && CampaignEntryValidator.IsAbsoluteHttpUrl(url.Trim()))
            .WithMessage(MSG_WEBSITE_INVALID)
            .When(x => !string.IsNullOrWhiteSpace(x.WebsiteUrl));

        RuleFor(x => x.ContactEmail)
            .Must(email => email.Trim().Length <= Brand.EMAIL_MAX_LENGTH && EmailValidator.IsValidEmail(email.Trim()))
            .WithMessage(MSG_EMAIL_INVALID)
            .When(x => !string.IsNullOrWhiteSpace(x.ContactEmail));

        RuleForEach(x => x.Profiles)
            .Must(p => p != null && BrandNetworks.IsKnown(p.Network))
            .WithErrorCode(BrandCodes.INVALID_BRAND_PROFILE)
            .WithMessage(MSG_NETWORK_UNKNOWN)
            .DependentRules(() =>
            {
                RuleForEach(x => x.Profiles)
                    .Must(p => IsValidProfileUrl(p))
                    .WithErrorCode(BrandCodes.INVALID_BRAND_PROFILE)
                    .WithMessage((_, p) => string.Format(MSG_PROFILE_URL_INVALID, BrandNetworks.NameOf(p.Network)));

                RuleForEach(x => x.Profiles)
                    .Must(p => p.Network != (int)BrandNetwork.Link
                               || (!string.IsNullOrWhiteSpace(p.Label) && p.Label.Trim().Length <= BrandProfile.LABEL_MAX_LENGTH))
                    .WithErrorCode(BrandCodes.INVALID_BRAND_PROFILE)
                    .WithMessage(MSG_LINK_LABEL);
            });

        RuleFor(x => x.Profiles)
            .Must(profiles => DuplicatedNetwork(profiles) == null)
            .WithErrorCode(BrandCodes.INVALID_BRAND_PROFILE)
            .WithMessage(x => string.Format(MSG_PROFILE_DUPLICATE, BrandNetworks.NameOf(DuplicatedNetwork(x.Profiles) ?? 0)))
            .Must(profiles => profiles.Count(p => p?.Network == (int)BrandNetwork.Link) <= BrandNetworks.MAX_LINKS)
            .WithErrorCode(BrandCodes.INVALID_BRAND_PROFILE)
            .WithMessage(MSG_TOO_MANY_LINKS)
            .When(x => x.Profiles != null);
    }

    /// <summary>http(s) URL ≤ 500 of the network domain (Instagram: a valid profile).</summary>
    public static bool IsValidProfileUrl(BrandProfileInfo profile)
    {
        var url = profile?.Url?.Trim();
        if (string.IsNullOrEmpty(url) || url.Length > Brand.URL_MAX_LENGTH)
            return false;
        return BrandUrlRules.NormalizeProfileUrl((BrandNetwork)profile.Network, url) != null;
    }

    /// <summary>First network (≠ 99) informed more than once, or null.</summary>
    private static int? DuplicatedNetwork(IEnumerable<BrandProfileInfo> profiles) =>
        profiles?.Where(p => p != null && p.Network != (int)BrandNetwork.Link)
            .GroupBy(p => p.Network)
            .Where(g => g.Count() > 1)
            .Select(g => (int?)g.Key)
            .FirstOrDefault();
}
