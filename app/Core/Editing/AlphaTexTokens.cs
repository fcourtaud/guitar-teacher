using System.Text;

namespace GuitarTeacher.Core.Editing;

/// <summary>
/// Splits alphaTex into top-level tokens: whitespace separates tokens except inside parentheses,
/// braces and quoted strings ("(0.1 2.2){d}" is one token).
/// </summary>
public static class AlphaTexTokens
{
    public static List<string> Split(string text)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        int depth = 0;
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                current.Append(c);
                if (c == '\\' && i + 1 < text.Length)
                    current.Append(text[++i]);
                else if (c == '"')
                    quoted = false;
                continue;
            }
            if (c == '/' && depth == 0 && i + 1 < text.Length && text[i + 1] == '/')
            {
                // Line comment.
                while (i < text.Length && text[i] != '\n')
                    i++;
                Flush();
                continue;
            }
            if (char.IsWhiteSpace(c) && depth == 0)
            {
                Flush();
                continue;
            }
            if (c == '|' && depth == 0)
            {
                // A bar line is a token of its own, even when glued to a beat.
                Flush();
                tokens.Add("|");
                continue;
            }
            switch (c)
            {
                case '"': quoted = true; break;
                case '(' or '{': depth++; break;
                case ')' or '}': depth = Math.Max(0, depth - 1); break;
            }
            current.Append(c);
        }
        Flush();
        return tokens;

        void Flush()
        {
            if (current.Length > 0)
                tokens.Add(current.ToString());
            current.Clear();
        }
    }

    /// <summary>The content of a "{...}" token without its braces, split in tokens.</summary>
    public static List<string> Inner(string block) =>
        block.Length >= 2 && block[0] == '{' && block[^1] == '}' ? Split(block[1..^1]) : [];
}
