namespace Lattice.Desktop;

/// <summary>
/// Text normalization helpers for raw request slots and candidate replies.
/// </summary>
internal static class RequestText
{
    internal static string UnwrapMatchingQuotes(string value)
    {
        if (value.Length >= 2)
        {
            char first = value[0];
            char last = value[^1];
            if ((first == '"' && last == '"')
                || (first == '\'' && last == '\'')
                || (first == '`' && last == '`'))
            {
                return value[1..^1].Trim();
            }
        }

        return value;
    }
}
