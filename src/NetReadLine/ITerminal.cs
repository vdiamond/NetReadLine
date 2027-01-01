namespace NetReadLine;

/// <summary>
/// The terminal boundary used by <see cref="ReadLineEditor"/> for all input and output.
/// </summary>
public interface ITerminal
{
    /// <summary>Gets a value indicating whether input is an interactive console.</summary>
    bool IsInteractive { get; }

    /// <summary>Gets the terminal width in columns.</summary>
    int Width { get; }

    /// <summary>Gets the terminal height in rows.</summary>
    int Height { get; }

    /// <summary>Gets the cursor column.</summary>
    int CursorLeft { get; }

    /// <summary>Gets the cursor row.</summary>
    int CursorTop { get; }

    /// <summary>Reads the next key without echoing it.</summary>
    /// <returns>The key that was read.</returns>
    KeyStroke ReadKey();

    /// <summary>Waits up to <paramref name="timeoutMilliseconds"/> for another key to become available.</summary>
    /// <param name="timeoutMilliseconds">The maximum time to wait, in milliseconds.</param>
    /// <returns><see langword="true"/> if a key is available; otherwise <see langword="false"/>.</returns>
    bool KeyAvailable(int timeoutMilliseconds);

    /// <summary>Reads one plain line when input is not interactive.</summary>
    /// <returns>The line without its terminator, or <see langword="null"/> at end of input.</returns>
    string? ReadPlainLine();

    /// <summary>Writes text at the current cursor position.</summary>
    /// <param name="text">The text to write.</param>
    void Write(string text);

    /// <summary>Moves the cursor to the given column and row.</summary>
    /// <param name="left">The column.</param>
    /// <param name="top">The row.</param>
    void SetCursor(int left, int top);

    /// <summary>Clears the screen and moves the cursor to the top-left corner.</summary>
    void ClearScreen();

    /// <summary>Clears the scrollback buffer when the terminal supports it.</summary>
    void ClearScrollback();

    /// <summary>Rings the terminal bell.</summary>
    void Beep();
}
