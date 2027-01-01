namespace NetReadLine;

internal static class HistoryWords
{
    public static IReadOnlyList<string> Split(string entry)
    {
        var words = new List<string>();
        var i = 0;
        while (i < entry.Length)
        {
            while (i < entry.Length && IsSeparator(entry[i]))
            {
                i++;
            }

            if (i >= entry.Length)
            {
                break;
            }

            var start = i;
            i = ReadWord(entry, start);
            if (i == start)
            {
                i++;
            }

            words.Add(entry[start..i]);
        }

        return words;
    }

    #region private
    private static bool IsSeparator(char c) => c is ' ' or '\t' or '\n';

    private static bool IsMeta(char c) => c is ';' or '&' or '|' or '(' or ')' or '<' or '>';

    private static bool IsQuote(char c) => c is '\'' or '"' or '`';

    private static bool IsGroupPrefix(char c) => c is '<' or '>' or '$' or '!' or '@' or '?' or '+' or '*';

    private static int ReadWord(string entry, int start)
    {
        var i = start;
        if (entry[i] is '(' or ')')
        {
            return i + 1;
        }

        if (char.IsAsciiDigit(entry[i]))
        {
            var j = i;
            while (j < entry.Length && char.IsAsciiDigit(entry[j]))
            {
                j++;
            }

            if (j < entry.Length && entry[j] is '<' or '>')
            {
                i = j;
            }
            else
            {
                return ReadPlainWord(entry, i);
            }
        }

        if (i < entry.Length && entry[i] is '<' or '>' or ';' or '&' or '|')
        {
            return ReadOperatorOrGroup(entry, i);
        }

        return ReadPlainWord(entry, i);
    }

    private static int ReadOperatorOrGroup(string entry, int i)
    {
        var c = entry[i];
        var peek = i + 1 < entry.Length ? entry[i + 1] : '\0';
        if (peek == c && c is ';' or '&' or '|' or '<' or '>')
        {
            if (c == '<' && i + 2 < entry.Length && entry[i + 2] is '-' or '<')
            {
                return i + 3;
            }

            return i + 2;
        }

        if (peek == '&' && c is '<' or '>')
        {
            var j = i + 2;
            while (j < entry.Length && char.IsAsciiDigit(entry[j]))
            {
                j++;
            }

            if (j < entry.Length && entry[j] == '-')
            {
                j++;
            }

            return j;
        }

        if ((c == '&' && peek == '>') || (c == '>' && peek == '|'))
        {
            return i + 2;
        }

        if (peek == '(' && c is '<' or '>')
        {
            return ReadPlainWord(entry, i);
        }

        return i + 1;
    }

    private static int ReadPlainWord(string entry, int i)
    {
        char delimiter = '\0';
        var nest = 0;
        while (i < entry.Length)
        {
            var c = entry[i];
            if (c == '\\')
            {
                if (delimiter == '\'')
                {
                    if (i + 1 < entry.Length && entry[i + 1] == '\n')
                    {
                        i += 2;
                        continue;
                    }
                }
                else
                {
                    if (i + 1 >= entry.Length)
                    {
                        return entry.Length;
                    }

                    i += 2;
                    continue;
                }
            }

            if (nest > 0)
            {
                if (c == '(')
                {
                    nest++;
                }
                else if (c == ')')
                {
                    nest--;
                    if (nest == 0)
                    {
                        delimiter = '\0';
                    }
                }

                i++;
                continue;
            }

            if (delimiter != '\0')
            {
                if (c == delimiter)
                {
                    delimiter = '\0';
                }

                i++;
                continue;
            }

            if (IsQuote(c))
            {
                delimiter = c;
                i++;
                continue;
            }

            if (IsGroupPrefix(c) && i + 1 < entry.Length && entry[i + 1] == '(')
            {
                if (i + 2 >= entry.Length && c is not ('<' or '>'))
                {
                    // Spec: a trailing group opener that is the last character ends the word before '('.
                    return i + 1;
                }

                nest = 1;
                delimiter = ')';
                i += 2;
                continue;
            }

            if (IsSeparator(c) || IsMeta(c))
            {
                break;
            }

            i++;
        }

        return i;
    }
    #endregion
}
