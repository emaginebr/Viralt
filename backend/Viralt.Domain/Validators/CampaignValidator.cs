using FluentValidation;
using Viralt.DTO.Campaign;

namespace Viralt.Domain.Validators;

/// <summary>
/// Input rules of a campaign (feature 007): background mode and overlay must be values of
/// <see cref="BgImageMode"/> / <see cref="BgOverlay"/>. Image values are checked by
/// <see cref="Services.CampaignImageRules"/>, which needs the stored value and the owner.
/// </summary>
public class CampaignValidator : AbstractValidator<CampaignInfo>
{
    public const string BG_IMAGE_MODE_INVALID = "bgImageMode: valor inválido (use 1 Cobrir, 2 Mosaico ou 3 Fixa)";
    public const string BG_OVERLAY_INVALID = "bgOverlay: valor inválido (use 0 Nenhuma, 1 Leve, 2 Média ou 3 Forte)";

    public CampaignValidator()
    {
        RuleFor(x => x.BgImageMode)
            .Must(value => Enum.IsDefined(typeof(BgImageMode), value)).WithMessage(BG_IMAGE_MODE_INVALID);

        RuleFor(x => x.BgOverlay)
            .Must(value => Enum.IsDefined(typeof(BgOverlay), value)).WithMessage(BG_OVERLAY_INVALID);
    }
}
