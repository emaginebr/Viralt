using System.Text;

namespace Viralt.Domain.Utils;

/// <summary>
/// HTML escape of plain text for the e-mails (feature 010): only <c>&amp; &lt; &gt; " '</c> are
/// encoded, so accented letters stay readable UTF-8 (<c>Kit Verão &amp;amp; Praia</c>), unlike
/// <see cref="System.Net.WebUtility.HtmlEncode(string)"/>, which turns them into numeric entities.
/// Safe in text and in quoted attributes.
/// </summary>
public static class HtmlText
{
    public static string Encode(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        var builder = new StringBuilder(value.Length + 16);
        foreach (var c in value)
        {
            builder.Append(c switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' => "&quot;",
                '\'' => "&#39;",
                _ => c.ToString()
            });
        }
        return builder.ToString();
    }

    /// <summary>Escaped text with each line break (<c>\r\n</c>, <c>\r</c>, <c>\n</c>) turned into <c>&lt;br&gt;</c>.</summary>
    public static string EncodeWithLineBreaks(string value) =>
        Encode((value ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n')).Replace("\n", "<br>\n");
}
