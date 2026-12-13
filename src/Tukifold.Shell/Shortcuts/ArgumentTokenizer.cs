using System.Text;

namespace Tukifold.Shell.Shortcuts;

/// <summary>Splits the argument string stored in a <c>.lnk</c> into the tokens the launcher will receive.</summary>
public static class ArgumentTokenizer
{
    /// <summary>
    /// Whitespace separates tokens; double quotes group and are removed; <c>""</c> yields an empty token.
    /// </summary>
    /// <remarks>
    /// shortcut: ignores CommandLineToArgvW's backslash-before-quote escapes, which our own "--open {guid}" never uses;
    /// implement them if folder shortcuts ever carry user-supplied quoted text.
    /// </remarks>
    public static IReadOnlyList<string> Split(string arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        List<string> tokens = new();
        StringBuilder current = new();
        bool inQuotes = false;
        bool hasToken = false;

        foreach (char c in arguments)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                hasToken = true;
            }
            else if (!inQuotes && char.IsWhiteSpace(c))
            {
                if (hasToken)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                    hasToken = false;
                }
            }
            else
            {
                current.Append(c);
                hasToken = true;
            }
        }

        if (hasToken)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }
}
