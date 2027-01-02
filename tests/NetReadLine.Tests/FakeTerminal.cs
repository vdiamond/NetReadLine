using System.Diagnostics;
using System.Text;
using NetReadLine;

namespace NetReadLine.Tests;

internal sealed class FakeTerminal : ITerminal
{
    public FakeTerminal(int width = 80, int height = 24, bool interactive = true)
    {
        Width = width;
        Height = height;
        IsInteractive = interactive;
        _screen = new char[height, width];
        ClearBuffer();
    }

    public bool IsInteractive { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public int CursorLeft { get; private set; }

    public int CursorTop { get; private set; }

    public int MaxCursorTop { get; private set; }

    public int ReadKeyCalls { get; private set; }

    public int BeepCount { get; private set; }

    public bool Cleared { get; private set; }

    public string Output => _output.ToString();

    public Queue<string?> PlainLines { get; } = new();

    public void Enqueue(params KeyStroke[] keys)
    {
        foreach (var key in keys)
        {
            _keys.Enqueue(key);
        }
    }

    public void EnqueueText(string text)
    {
        foreach (var ch in text)
        {
            Enqueue(Keys.Char(ch));
        }
    }

    public KeyStroke ReadKey()
    {
        ReadKeyCalls++;
        OnBeforeReadKey?.Invoke();
        if (_keys.Count == 0)
        {
            throw new InvalidOperationException("The fake terminal key queue is empty.");
        }

        var key = _keys.Dequeue();
        OnAfterReadKey?.Invoke();
        return key;
    }

    public bool HoldKeysForTimeout { get; set; }

    public bool KeyAvailable(int timeoutMilliseconds)
    {
        if (_keys.Count > 0 && !HoldKeysForTimeout)
        {
            return true;
        }

        if (timeoutMilliseconds > 0)
        {
            Thread.Sleep(timeoutMilliseconds);
        }

        HoldKeysForTimeout = false;
        return _keys.Count > 0;
    }

    public string? ReadPlainLine()
    {
        if (PlainLines.Count == 0)
        {
            return null;
        }

        return PlainLines.Dequeue();
    }

    public void Write(string text)
    {
        _output.Append(text);
        foreach (var ch in text)
        {
            if (ch == '\n')
            {
                CursorLeft = 0;
                CursorTop = Math.Min(CursorTop + 1, Height - 1);
                MaxCursorTop = Math.Max(MaxCursorTop, CursorTop);
                continue;
            }

            if (CursorTop >= 0 && CursorTop < Height && CursorLeft >= 0 && CursorLeft < Width)
            {
                _screen[CursorTop, CursorLeft] = ch;
            }

            CursorLeft++;
            if (CursorLeft >= Width)
            {
                CursorLeft = 0;
                CursorTop = Math.Min(CursorTop + 1, Height - 1);
            }

            MaxCursorTop = Math.Max(MaxCursorTop, CursorTop);
        }
    }

    public void SetCursor(int left, int top)
    {
        CursorLeft = Math.Clamp(left, 0, Math.Max(Width - 1, 0));
        CursorTop = Math.Clamp(top, 0, Math.Max(Height - 1, 0));
        MaxCursorTop = Math.Max(MaxCursorTop, CursorTop);
    }

    public void ClearScreen()
    {
        Cleared = true;
        ClearBuffer();
        CursorLeft = 0;
        CursorTop = 0;
        _output.Append("\u000c");
    }

    public void ClearScrollback()
    {
        ClearScreen();
    }

    public void Beep()
    {
        BeepCount++;
    }

    public string Row(int row)
    {
        var builder = new StringBuilder();
        for (var c = 0; c < Width; c++)
        {
            builder.Append(_screen[row, c]);
        }

        return builder.ToString().TrimEnd();
    }

    public Action? OnBeforeReadKey { get; set; }

    public Action? OnAfterReadKey { get; set; }

    #region private
    private readonly Queue<KeyStroke> _keys = new();
    private readonly StringBuilder _output = new();
    private readonly char[,] _screen;

    private void ClearBuffer()
    {
        for (var r = 0; r < Height; r++)
        {
            for (var c = 0; c < Width; c++)
            {
                _screen[r, c] = ' ';
            }
        }
    }
    #endregion
}

internal static class Keys
{
    public static KeyStroke Char(char c) => new(c, ConsoleKey.None, 0);

    public static KeyStroke Ctrl(char c)
    {
        var letter = char.ToLowerInvariant(c);
        var key = letter is >= 'a' and <= 'z' ? ConsoleKey.A + (letter - 'a') : ConsoleKey.None;
        var ch = letter == '@' ? '\0' : (char)(letter - 'a' + 1);
        if (letter == ']')
        {
            return new KeyStroke('\u001d', ConsoleKey.Oem6, ConsoleModifiers.Control);
        }

        if (letter == '_')
        {
            return new KeyStroke('\u001f', ConsoleKey.OemMinus, ConsoleModifiers.Control);
        }

        if (letter == '@' || letter == ' ')
        {
            return new KeyStroke('\0', ConsoleKey.Spacebar, ConsoleModifiers.Control);
        }

        return new KeyStroke(ch, key, ConsoleModifiers.Control);
    }

    public static KeyStroke Meta(char c) => new(c, ConsoleKey.None, ConsoleModifiers.Alt);

    public static KeyStroke MetaCtrl(char c)
    {
        var ctrl = Ctrl(c);
        return new KeyStroke(ctrl.Character, ctrl.Key, ConsoleModifiers.Control | ConsoleModifiers.Alt);
    }

    public static KeyStroke Enter() => new('\r', ConsoleKey.Enter, 0);

    public static KeyStroke Esc() => new('\u001b', ConsoleKey.Escape, 0);

    public static KeyStroke Tab() => new('\t', ConsoleKey.Tab, 0);

    public static KeyStroke Backspace() => new('\b', ConsoleKey.Backspace, 0);

    public static KeyStroke MetaBackspace() => new('\b', ConsoleKey.Backspace, ConsoleModifiers.Alt);

    public static KeyStroke MetaDelete() => new('\0', ConsoleKey.Delete, ConsoleModifiers.Alt);

    public static KeyStroke Left() => new('\0', ConsoleKey.LeftArrow, 0);

    public static KeyStroke Right() => new('\0', ConsoleKey.RightArrow, 0);

    public static KeyStroke Up() => new('\0', ConsoleKey.UpArrow, 0);

    public static KeyStroke Down() => new('\0', ConsoleKey.DownArrow, 0);

    public static KeyStroke Home() => new('\0', ConsoleKey.Home, 0);

    public static KeyStroke End() => new('\0', ConsoleKey.End, 0);

    public static KeyStroke Delete() => new('\0', ConsoleKey.Delete, 0);

    public static KeyStroke PageUp() => new('\0', ConsoleKey.PageUp, 0);

    public static KeyStroke PageDown() => new('\0', ConsoleKey.PageDown, 0);
}

internal static class EditorHarness
{
    public static (ReadLineEditor Editor, FakeTerminal Terminal) Create(
        bool loadInit = false,
        EditingMode mode = EditingMode.Emacs,
        int width = 80,
        int height = 24,
        string? initFile = null)
    {
        var terminal = new FakeTerminal(width, height);
        var options = new ReadLineOptions
        {
            LoadInitFile = loadInit,
            EditingMode = mode,
            InitFilePath = initFile,
        };
        return (new ReadLineEditor(options, terminal), terminal);
    }

    public static string? Run(ReadLineEditor editor, FakeTerminal terminal, string? prompt, params KeyStroke[] keys)
    {
        terminal.Enqueue(keys);
        return editor.ReadLine(prompt);
    }
}
