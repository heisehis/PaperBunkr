using System.Text;

namespace Paperbunkr.App.Services.Books;

public static class QuoteExcerpt
{
    public const int DefaultMaxLength = 160;

    public static string? Cut(string? text, int maxLength = DefaultMaxLength)
    {
        string collapsed = Collapse(text);
        if (collapsed.Length == 0)
        {
            return null;
        }

        if (collapsed.Length <= maxLength)
        {
            return collapsed;
        }

        int cut = collapsed.LastIndexOf(' ', maxLength);
        string head = (cut > 0 ? collapsed[..cut] : collapsed[..maxLength]).TrimEnd(' ', ',', ';', ':', '-', '—', '–');
        return head + "…";
    }

    private static string Collapse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        bool pendingSpace = false;
        foreach (char c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
        }

        return builder.ToString();
    }
}
