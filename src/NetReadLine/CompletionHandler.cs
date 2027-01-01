namespace NetReadLine;

/// <summary>
/// Supplies completion matches for the word under the cursor.
/// </summary>
/// <param name="line">The whole current line.</param>
/// <param name="wordStart">The 0-based UTF-16 index of the start of the word.</param>
/// <param name="wordEnd">The exclusive 0-based UTF-16 index of the end of the word, equal to the current point.</param>
/// <returns>The candidate replacements for <c>line[wordStart..wordEnd]</c>.</returns>
public delegate IReadOnlyList<string> CompletionHandler(string line, int wordStart, int wordEnd);
