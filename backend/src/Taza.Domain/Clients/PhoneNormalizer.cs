namespace Taza.Domain.Clients;

public static class PhoneNormalizer
{
    public static string? Normalize(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var trimmed = phone.Trim();
        Span<char> buffer = stackalloc char[16];
        var length = 0;

        for (var i = 0; i < trimmed.Length; i++)
        {
            var ch = trimmed[i];
            if (ch is ' ' or '-' or '(' or ')')
            {
                continue;
            }

            if (ch == '+' && length == 0)
            {
                buffer[length++] = ch;
                continue;
            }

            if (char.IsAsciiDigit(ch) && length < buffer.Length)
            {
                buffer[length++] = ch;
                continue;
            }

            return null;
        }

        var clean = buffer[..length];
        if (clean.Length == 10 && clean[0] == '0' && clean[1] is '9' or '7')
        {
            return string.Concat("+251", clean[1..]);
        }

        if (clean.Length == 13 && clean.StartsWith("+251", StringComparison.Ordinal) && clean[4] is '9' or '7')
        {
            return new string(clean);
        }

        return null;
    }

    public static bool IsValidEthiopian(string? phone) => Normalize(phone) is not null;
}
