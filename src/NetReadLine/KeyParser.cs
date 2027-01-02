using System.Globalization;
using System.Text;

namespace NetReadLine;

internal static class KeyParser
{
    public static IReadOnlyList<KeyToken> Parse(string keySequence)
    {
        ArgumentNullException.ThrowIfNull(keySequence);
        if (keySequence.Length == 0)
        {
            throw new ArgumentException("The key sequence is empty.", nameof(keySequence));
        }

        if (keySequence[0] is '"' or '\'')
        {
            var quote = keySequence[0];
            var end = keySequence.LastIndexOf(quote);
            if (end <= 0)
            {
                throw new ArgumentException("The quoted key sequence is not closed.", nameof(keySequence));
            }

            var quoted = ParseQuoted(keySequence[1..end]);
            if (quoted.Count == 0)
            {
                throw new ArgumentException("The quoted key sequence contains no keys.", nameof(keySequence));
            }

            return quoted;
        }

        return ParseNamed(keySequence);
    }

    public static string ExpandEscapes(string text)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\' || i + 1 >= text.Length)
            {
                builder.Append(text[i]);
                continue;
            }

            i++;
            builder.Append(ReadEscape(text, ref i));
        }

        return builder.ToString();
    }

    public static IReadOnlyList<KeyToken> ParseQuoted(string text)
    {
        var tokens = new List<KeyToken>();
        var meta = false;
        for (var i = 0; i < text.Length; i++)
        {
            char c;
            if (text[i] == '\\' && i + 1 < text.Length)
            {
                i++;
                if ((text[i] == 'C' || text[i] == 'M') && i + 1 < text.Length && text[i + 1] == '-')
                {
                    var kind = text[i];
                    i += 2;
                    if (i >= text.Length)
                    {
                        break;
                    }

                    c = text[i];
                    if (c == '\\' && i + 1 < text.Length)
                    {
                        i++;
                        c = ReadEscape(text, ref i);
                    }

                    if (kind == 'M')
                    {
                        meta = true;
                    }

                    tokens.Add(MakeToken(c, control: kind == 'C' || char.IsControl(c), meta));
                    meta = false;
                    continue;
                }

                c = ReadEscape(text, ref i);
            }
            else
            {
                c = text[i];
            }

            tokens.Add(MakeToken(c, char.IsControl(c) && c != '\u001b', meta));
            meta = false;
        }

        return tokens;
    }

    #region private
    private static IReadOnlyList<KeyToken> ParseNamed(string name)
    {
        var tokens = new List<KeyToken>();
        var remaining = name;
        var control = false;
        var meta = false;
        while (true)
        {
            if (remaining.StartsWith("Control-", StringComparison.OrdinalIgnoreCase) || remaining.StartsWith("C-", StringComparison.OrdinalIgnoreCase))
            {
                control = true;
                remaining = remaining[(remaining.StartsWith("Control-", StringComparison.OrdinalIgnoreCase) ? 8 : 2)..];
                continue;
            }

            if (remaining.StartsWith("Meta-", StringComparison.OrdinalIgnoreCase) || remaining.StartsWith("M-", StringComparison.OrdinalIgnoreCase))
            {
                meta = true;
                remaining = remaining[(remaining.StartsWith("Meta-", StringComparison.OrdinalIgnoreCase) ? 5 : 2)..];
                continue;
            }

            break;
        }

        var c = NamedChar(remaining);
        tokens.Add(MakeToken(c, control || char.IsControl(c), meta));
        return tokens;
    }

    private static char NamedChar(string name)
    {
        return name.ToUpperInvariant() switch
        {
            "DEL" or "RUBOUT" => '\u007f',
            "ESC" or "ESCAPE" => '\u001b',
            "LFD" or "NEWLINE" => '\n',
            "RET" or "RETURN" => '\r',
            "SPACE" or "SPC" => ' ',
            "TAB" => '\t',
            _ when name.Length == 1 => name[0],
            _ => throw new ArgumentException($"Unknown key name '{name}'.", nameof(name)),
        };
    }

    private static KeyToken MakeToken(char c, bool control, bool meta)
    {
        KeyToken token;
        if (c == '\u001b')
        {
            token = KeyToken.Escape;
        }
        else if (c == '\u007f')
        {
            token = KeyToken.FromSpecial(ConsoleKey.Backspace);
        }
        else if (c is '\r' or '\n')
        {
            token = KeyToken.Control('j');
        }
        else if (c == '\t')
        {
            token = KeyToken.Control('i');
        }
        else if (control || c < 32)
        {
            var letter = c;
            if (c < 32)
            {
                letter = c == 0 ? '@' : (char)(c + 96);
            }

            token = KeyToken.Control(letter);
        }
        else
        {
            token = KeyToken.FromChar(c);
        }

        return meta ? token.WithMeta() : token;
    }

    private static char ReadEscape(string text, ref int i)
    {
        var c = text[i];
        switch (c)
        {
            case 'a': return '\a';
            case 'b': return '\b';
            case 'd': return '\u007f';
            case 'e': return '\u001b';
            case 'f': return '\f';
            case 'n': return '\n';
            case 'r': return '\r';
            case 't': return '\t';
            case 'v': return '\v';
            case '\\': return '\\';
            case '"': return '"';
            case '\'': return '\'';
            case 'x':
            {
                var start = i + 1;
                var len = 0;
                while (start + len < text.Length && len < 2 && Uri.IsHexDigit(text[start + len]))
                {
                    len++;
                }

                if (len == 0)
                {
                    return 'x';
                }

                i += len;
                return (char)int.Parse(text.Substring(start, len), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
            default:
                if (c is >= '0' and <= '7')
                {
                    var start = i;
                    var len = 1;
                    while (start + len < text.Length && len < 3 && text[start + len] is >= '0' and <= '7')
                    {
                        len++;
                    }

                    i += len - 1;
                    return (char)Convert.ToInt32(text.Substring(start, len), 8);
                }

                return c;
        }
    }
    #endregion
}
