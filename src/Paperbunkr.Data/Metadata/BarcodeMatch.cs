namespace Paperbunkr.Data.Metadata;

public static class BarcodeMatch
{
    private const int MinimumUpcDigits = 12;

    public static string? Digits(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    public static bool IsUsableUpc(string? value) => Digits(value) is { Length: >= MinimumUpcDigits };

    public static bool UpcMatches(string? local, string? remote)
    {
        string? a = Digits(local);
        string? b = Digits(remote);
        if (a is null || b is null || a.Length < MinimumUpcDigits || b.Length < MinimumUpcDigits) return false;
        return a == b || a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal);
    }

    public static string? NormalizeIsbn(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string compact = new(value.Where(c => char.IsAsciiDigit(c) || c is 'X' or 'x').ToArray());
        if (compact.Length == 13 && compact.All(char.IsAsciiDigit)) return compact;
        if (compact.Length != 10 || !compact[..9].All(char.IsAsciiDigit)) return null;

        string body = "978" + compact[..9];
        int sum = 0;
        for (int i = 0; i < 12; i++)
        {
            sum += (body[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        int check = (10 - sum % 10) % 10;
        return body + (char)('0' + check);
    }

    public static bool IsbnMatches(string? local, string? remote)
    {
        string? a = NormalizeIsbn(local);
        string? b = NormalizeIsbn(remote);
        return a is not null && b is not null && a == b;
    }

    public static bool Matches(string? localUpc, string? localIsbn, string? remoteUpc, string? remoteIsbn) =>
        UpcMatches(localUpc, remoteUpc) || IsbnMatches(localIsbn, remoteIsbn);
}
