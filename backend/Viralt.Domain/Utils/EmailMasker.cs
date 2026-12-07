namespace Viralt.Domain.Utils;

/// <summary>Partially hidden e-mail for public listings (feature 010): <c>ana@gmail.com</c> → <c>an***@gmail.com</c>.</summary>
public static class EmailMasker
{
    public static string Mask(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return string.Empty;
        var value = email.Trim();
        var at = value.LastIndexOf('@');
        if (at <= 0)
            return "***";
        var local = value[..at];
        var visible = local.Length <= 2 ? 1 : 2;
        return $"{local[..visible]}***{value[at..]}";
    }
}
