using System.Text;

namespace NetReadLine;

/// <summary>
/// The built-in terminal that talks to <see cref="Console"/>.
/// </summary>
internal sealed class ConsoleTerminal : ITerminal
{
    /// <inheritdoc />
    public bool IsInteractive
    {
        get
        {
            try
            {
                return !Console.IsInputRedirected && !Console.IsOutputRedirected;
            }
            catch (IOException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    /// <inheritdoc />
    public int Width
    {
        get
        {
            try
            {
                var width = Console.WindowWidth;
                return width > 0 ? width : 80;
            }
            catch (IOException)
            {
                return 80;
            }
            catch (InvalidOperationException)
            {
                return 80;
            }
        }
    }

    /// <inheritdoc />
    public int Height
    {
        get
        {
            try
            {
                var height = Console.WindowHeight;
                return height > 0 ? height : 24;
            }
            catch (IOException)
            {
                return 24;
            }
            catch (InvalidOperationException)
            {
                return 24;
            }
        }
    }

    /// <inheritdoc />
    public int CursorLeft
    {
        get
        {
            try
            {
                return Console.CursorLeft;
            }
            catch (IOException)
            {
                return 0;
            }
            catch (InvalidOperationException)
            {
                return 0;
            }
        }
    }

    /// <inheritdoc />
    public int CursorTop
    {
        get
        {
            try
            {
                return Console.CursorTop;
            }
            catch (IOException)
            {
                return 0;
            }
            catch (InvalidOperationException)
            {
                return 0;
            }
        }
    }

    /// <inheritdoc />
    public KeyStroke ReadKey()
    {
        var info = Console.ReadKey(intercept: true);
        return new KeyStroke(info.KeyChar, info.Key, info.Modifiers);
    }

    /// <inheritdoc />
    public bool KeyAvailable(int timeoutMilliseconds)
    {
        if (timeoutMilliseconds <= 0)
        {
            return SafeKeyAvailable();
        }

        var deadline = Environment.TickCount64 + timeoutMilliseconds;
        while (true)
        {
            if (SafeKeyAvailable())
            {
                return true;
            }

            if (Environment.TickCount64 >= deadline)
            {
                return false;
            }

            Thread.Sleep(10);
        }
    }

    /// <inheritdoc />
    public string? ReadPlainLine()
    {
        // Match TextReader.ReadLine: strip a CR before LF and return a final unterminated line.
        return Console.In.ReadLine();
    }

    /// <inheritdoc />
    public void Write(string text)
    {
        try
        {
            Console.Write(text);
        }
        catch (IOException)
        {
            // Redirected or missing console: ignore write failures so editing can still finish.
        }
    }

    /// <inheritdoc />
    public void SetCursor(int left, int top)
    {
        try
        {
            var width = Math.Max(Width, 1);
            var height = Math.Max(Height, 1);
            Console.SetCursorPosition(Math.Clamp(left, 0, width - 1), Math.Clamp(top, 0, height - 1));
        }
        catch (IOException)
        {
        }
        catch (ArgumentOutOfRangeException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    /// <inheritdoc />
    public void ClearScreen()
    {
        try
        {
            Console.Clear();
        }
        catch (IOException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    /// <inheritdoc />
    public void ClearScrollback()
    {
        // .NET has no portable scrollback clear; clearing the screen is the supported subset.
        ClearScreen();
    }

    /// <inheritdoc />
    public void Beep()
    {
        try
        {
            Console.Beep();
        }
        catch (Exception ex) when (ex is IOException or PlatformNotSupportedException or InvalidOperationException)
        {
            try
            {
                Console.Write('\a');
            }
            catch (IOException)
            {
            }
        }
    }

    internal static bool? TryGetCursorVisible()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            return Console.CursorVisible;
        }
        catch (PlatformNotSupportedException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    internal static void TrySetCursorVisible(bool visible)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            Console.CursorVisible = visible;
        }
        catch (PlatformNotSupportedException)
        {
        }
        catch (IOException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    internal static (ConsoleColor Foreground, ConsoleColor Background)? TryGetColors()
    {
        try
        {
            return (Console.ForegroundColor, Console.BackgroundColor);
        }
        catch (IOException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    internal static void TrySetColors(ConsoleColor foreground, ConsoleColor background)
    {
        try
        {
            Console.ForegroundColor = foreground;
            Console.BackgroundColor = background;
        }
        catch (IOException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    #region private
    private static bool SafeKeyAvailable()
    {
        try
        {
            return Console.KeyAvailable;
        }
        catch (IOException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
    #endregion
}
