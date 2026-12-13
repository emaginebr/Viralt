using Microsoft.Extensions.Options;
using Viralt.DTO.Settings;

namespace Viralt.Application;

/// <summary>
/// Startup validation of <see cref="AsaasSettings"/> (feature 017, skill <c>dotnet-asaas</c>). Payments
/// are optional: without an API key nothing is validated (payments disabled); with a key every item must
/// be valid and the key must match the environment (a sandbox key in production is refused).
/// </summary>
public class AsaasSettingsValidator : IValidateOptions<AsaasSettings>
{
    public ValidateOptionsResult Validate(string name, AsaasSettings options)
    {
        if (options == null || !options.IsConfigured)
            return ValidateOptionsResult.Success;
        var errors = options.Validate();
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
