using System.Globalization;
using System.Text;

namespace NetReadLine;

internal static class TextUtil
{
    public static List<string> TextElements(string text)
    {
        var list = new List<string>();
        var enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            list.Add(enumerator.GetTextElement());
        }

        return list;
    }

    public static int NextElementIndex(string text, int index)
    {
        if (index >= text.Length)
        {
            return text.Length;
        }

        var length = StringInfo.GetNextTextElementLength(text.AsSpan(index));
        return Math.Min(text.Length, index + Math.Max(length, 1));
    }

    public static int PreviousElementIndex(string text, int index)
    {
        if (index <= 0)
        {
            return 0;
        }

        var elements = TextElements(text[..index]);
        if (elements.Count == 0)
        {
            return 0;
        }

        return index - elements[^1].Length;
    }

    public static int DisplayWidth(string text)
    {
        var width = 0;
        foreach (var element in TextElements(text))
        {
            width += ElementWidth(element);
        }

        return width;
    }

    public static int ElementWidth(string element)
    {
        if (element.Length == 0)
        {
            return 0;
        }

        if (element[0] == '\t')
        {
            return 1;
        }

        if (element[0] == '\n')
        {
            return 2;
        }

        if (!Rune.TryGetRuneAt(element, 0, out var rune))
        {
            return 1;
        }

        return IsWide(rune.Value) ? 2 : 1;
    }

    public static string DisplayForm(string element)
    {
        if (element == "\n")
        {
            return "^J";
        }

        if (element == "\t")
        {
            return " ";
        }

        return element;
    }

    public static bool IsWordChar(string element)
    {
        if (element.Length == 0)
        {
            return false;
        }

        return char.IsLetterOrDigit(element, 0);
    }

    public static bool IsBlank(string element)
    {
        return element is " " or "\t";
    }

    public static bool IsWhiteSpaceElement(string element)
    {
        return element.Length > 0 && char.IsWhiteSpace(element, 0);
    }

    #region private
    private static bool IsWide(int codePoint)
    {
        return codePoint is
            (>= 0x1100 and <= 0x115F) or
            (>= 0x231A and <= 0x231B) or
            (>= 0x2329 and <= 0x232A) or
            (>= 0x23E9 and <= 0x23EC) or
            0x23F0 or 0x23F3 or
            (>= 0x25FD and <= 0x25FE) or
            (>= 0x2614 and <= 0x2615) or
            (>= 0x2648 and <= 0x2653) or
            0x267F or 0x2693 or 0x26A1 or
            (>= 0x26AA and <= 0x26AB) or
            (>= 0x26BD and <= 0x26BE) or
            (>= 0x26C4 and <= 0x26C5) or
            0x26CE or 0x26D4 or 0x26EA or
            (>= 0x26F2 and <= 0x26F3) or
            0x26F5 or 0x26FA or 0x26FD or
            0x2705 or (>= 0x270A and <= 0x270B) or
            0x2728 or 0x274C or 0x274E or
            (>= 0x2753 and <= 0x2755) or
            0x2757 or (>= 0x2795 and <= 0x2797) or
            0x27B0 or 0x27BF or
            (>= 0x2B1B and <= 0x2B1C) or
            0x2B50 or 0x2B55 or
            (>= 0x2E80 and <= 0xA4CF) or
            (>= 0xAC00 and <= 0xD7A3) or
            (>= 0xF900 and <= 0xFAFF) or
            (>= 0xFE10 and <= 0xFE19) or
            (>= 0xFE30 and <= 0xFE6F) or
            (>= 0xFF00 and <= 0xFF60) or
            (>= 0xFFE0 and <= 0xFFE6) or
            (>= 0x1F300 and <= 0x1F64F) or
            (>= 0x1F900 and <= 0x1F9FF) or
            (>= 0x20000 and <= 0x3FFFD);
    }
    #endregion
}
