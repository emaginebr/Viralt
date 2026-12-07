using System.Text.RegularExpressions;
using FluentValidation;
using Viralt.DTO.Campaign;

namespace Viralt.Domain.Validators;

/// <summary>
/// Rules of one survey question (feature 009, data-model <c>survey_data</c>), used by
/// <see cref="CampaignEntryValidator"/> through <c>RuleForEach</c>. Messages carry the path of the
/// question (<c>survey.questions[i]</c>), so the builder shows them next to the field.
/// Internal: built per question by the parent (not registered in DI by the assembly scan).
/// </summary>
internal sealed class EntrySurveyQuestionValidator : AbstractValidator<EntrySurveyQuestionInfo>
{
    public const int ID_MAX_LENGTH = 20;
    public const int TEXT_MAX_LENGTH = 300;
    public const int MIN_OPTIONS = 2;
    public const int MAX_OPTIONS = 10;

    internal static readonly Regex ID_PATTERN = new("^[A-Za-z0-9_-]{1,20}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public EntrySurveyQuestionValidator(int index, IReadOnlyList<EntrySurveyQuestionInfo> siblings)
    {
        var path = $"survey.questions[{index}]";

        RuleFor(q => q.Id)
            .Cascade(CascadeMode.Stop)
            .Must(id => id != null && ID_PATTERN.IsMatch(id))
                .WithMessage($"{path}.id: informe um identificador de 1 a 20 caracteres (letras, números, _ ou -)")
            .Must(id => siblings.Count(s => s != null && s.Id == id) == 1)
                .WithMessage($"{path}.id: identificador repetido");

        RuleFor(q => q.Text)
            .Cascade(CascadeMode.Stop)
            .Must(text => !string.IsNullOrWhiteSpace(text)).WithMessage($"{path}.text: informe a pergunta")
            .MaximumLength(TEXT_MAX_LENGTH).WithMessage($"{path}.text: a pergunta deve ter no máximo 300 caracteres");

        RuleFor(q => q.Kind)
            .Must(kind => kind != null && EntrySurveyQuestionKinds.All.Contains(kind))
            .WithMessage($"{path}.kind: use text, single ou multiple");

        // Choice questions: 2–10 options, each one valid and with a unique id.
        When(q => EntrySurveyQuestionKinds.IsChoice(q.Kind), () =>
        {
            RuleFor(q => q.Options)
                .Must(options => options != null
                                 && options.Count >= MIN_OPTIONS
                                 && options.Count <= MAX_OPTIONS
                                 && options.All(o => o != null))
                .WithMessage($"{path}.options: inclua de 2 a 10 opções");

            RuleForEach(q => q.Options)
                .SetValidator((question, option) => new EntrySurveyOptionValidator(
                    path, question.Options.IndexOf(option), question.Options))
                .When(q => q.Options != null);
        });

        // Text questions have no options.
        RuleFor(q => q.Options)
            .Must(options => options == null || options.Count == 0)
            .WithMessage($"{path}.options: uma pergunta de texto não tem opções")
            .When(q => q.Kind == EntrySurveyQuestionKinds.TEXT);
    }
}

/// <summary>Rules of one option of a choice question (<c>survey.questions[i].options[j]</c>).</summary>
internal sealed class EntrySurveyOptionValidator : AbstractValidator<EntrySurveyOptionInfo>
{
    public const int TEXT_MAX_LENGTH = 100;

    public EntrySurveyOptionValidator(string questionPath, int index, IReadOnlyList<EntrySurveyOptionInfo> siblings)
    {
        var path = $"{questionPath}.options[{index}]";

        RuleFor(o => o.Id)
            .Cascade(CascadeMode.Stop)
            .Must(id => id != null && EntrySurveyQuestionValidator.ID_PATTERN.IsMatch(id))
                .WithMessage($"{path}.id: informe um identificador de 1 a 20 caracteres (letras, números, _ ou -)")
            .Must(id => siblings.Count(s => s != null && s.Id == id) == 1)
                .WithMessage($"{path}.id: identificador repetido");

        RuleFor(o => o.Text)
            .Cascade(CascadeMode.Stop)
            .Must(text => !string.IsNullOrWhiteSpace(text)).WithMessage($"{path}.text: informe a opção")
            .MaximumLength(TEXT_MAX_LENGTH).WithMessage($"{path}.text: a opção deve ter no máximo 100 caracteres");
    }
}
