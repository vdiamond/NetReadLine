using System.Text;

namespace NetReadLine;

internal sealed class EditorEngine
{
    public EditorEngine(ReadLineEditor editor)
    {
        _editor = editor;
        _terminal = editor.Terminal;
        _killRing = [];
        _macros = [];
        _recordedMacro = [];
        _pendingKeys = new Queue<KeyStroke>();
        _viMarks = new Dictionary<char, int>();
        _undo = [];
        _redo = [];
        _viInsertKeys = [];
        _lastViInsertKeys = [];
    }

    public string? ReadLine(string? prompt)
    {
        EnsureInitFile();
        prompt ??= "";
        if (!_terminal.IsInteractive)
        {
            if (prompt.Length > 0)
            {
                _terminal.Write(prompt);
            }

            var plain = _terminal.ReadPlainLine();
            if (plain is not null && _editor.AddToHistory && plain.Length > 0)
            {
                _editor.History.Add(plain);
            }

            return plain;
        }

        var cursorVisible = ConsoleTerminal.TryGetCursorVisible();
        var colors = ConsoleTerminal.TryGetColors();
        try
        {
            return ReadInteractive(prompt);
        }
        finally
        {
            if (cursorVisible is not null)
            {
                ConsoleTerminal.TrySetCursorVisible(cursorVisible.Value);
            }

            if (colors is not null)
            {
                ConsoleTerminal.TrySetColors(colors.Value.Foreground, colors.Value.Background);
            }
        }
    }

    public void ReadInitFile(string? path, bool automatic)
    {
        if (!_editor.Options.LoadInitFile)
        {
            if (automatic)
            {
                _editor.InitFileRead = true;
            }

            return;
        }

        _editor.ResetBindingsAndVariables();
        var file = path ?? InitFileReader.FindInitFile(_editor.Options.InitFilePath);
        if (file is not null)
        {
            var reader = new InitFileReader(
                _editor.Variables,
                _editor.Keymaps,
                _editor.History,
                mode => _editor.SetEditingModeSilent(mode),
                () => _editor.Options.ApplicationName,
                TerminalName);
            reader.ReadFile(file, 0);
        }

        _editor.ReapplyCodeSettings();
        if (automatic)
        {
            _editor.InitFileRead = true;
        }
    }

    #region private
    private readonly ReadLineEditor _editor;
    private readonly ITerminal _terminal;
    private readonly List<string> _killRing;
    private readonly List<KeyStroke> _macros;
    private readonly List<KeyStroke> _recordedMacro;
    private readonly Queue<KeyStroke> _pendingKeys;
    private readonly Stack<KeyStroke> _unread = new();
    private readonly Dictionary<char, int> _viMarks;
    private readonly List<UndoState> _undo;
    private readonly List<UndoState> _redo;

    private string _prompt = "";
    private string _line = "";
    private string _startLine = "";
    private int _point;
    private int _mark;
    private bool _overwrite;
    private bool _viCommand;
    private bool _viReplace;
    private bool _clearedUndoOnCommand;
    private int _historyIndex = -1;
    private string _savedTyped = "";
    private int _savedPoint;
    private bool _argPresent;
    private bool _negativeArgPending;
    private int _arg = 1;
    private string? _lastViCommand;
    private KeyStroke _lastViStroke;
    private int _lastViCount = 1;
    private KeyStroke _lastViMotion;
    private bool _lastViHasMotion;
    private KeyStroke _lastViExtra;
    private bool _lastViHasExtra;
    private readonly List<KeyStroke> _viInsertKeys;
    private readonly List<KeyStroke> _lastViInsertKeys;
    private bool _viCapturingInsert;
    private bool _lastViHasInsert;
    private bool _replayingViChange;
    private bool _viOperatorAborted;
    private int _viCombinedCount = 1;
    private bool _suppressKillUndo;
    private bool _lastKill;
    private bool _lastYank;
    private int _yankStart;
    private int _yankLength;
    private int _killIndex;
    private string? _lastCommand;
    private string _lastSearch = "";
    private bool _lastSearchReverse = true;
    private int _yankArgHistory = -1;
    private int _yankArgStart;
    private int _yankArgLength;
    private int? _operateNext;
    private bool _recording;
    private int _displayRows = 1;
    private int _originLeft;
    private int _originTop;
    private bool _completionListed;
    private List<string>? _menuMatches;
    private int _menuIndex;
    private string _menuOriginal = "";
    private int _menuStart;
    private char _lastFindChar;
    private string _lastFindCommand = "f";
    private bool _accept;
    private bool _eof;
    private bool _selfInsertRun;
    private string _isearchQuery = "";

    private string? ReadInteractive(string prompt)
    {
        _prompt = prompt;
        _line = "";
        _startLine = "";
        _point = 0;
        _mark = 0;
        _overwrite = false;
        _viCommand = false;
        _viReplace = false;
        _clearedUndoOnCommand = false;
        _historyIndex = -1;
        _savedTyped = "";
        _argPresent = false;
        _negativeArgPending = false;
        _arg = 1;
        _lastKill = false;
        _lastYank = false;
        _undo.Clear();
        _redo.Clear();
        _accept = false;
        _eof = false;
        _completionListed = false;
        _menuMatches = null;
        _selfInsertRun = false;
        _viInsertKeys.Clear();
        _viCapturingInsert = _editor.EditingMode == EditingMode.Vi;
        _replayingViChange = false;
        if (_operateNext is int next)
        {
            _operateNext = null;
            if (next >= 0 && next < _editor.History.Count)
            {
                LoadHistoryEntry(next);
            }
        }

        WritePrompt();
        Redisplay();

        while (!_accept && !_eof)
        {
            Redisplay();
            var stroke = ReadStroke();
            if (_recording)
            {
                _recordedMacro.Add(stroke);
            }

            if (_viCapturingInsert && !_viCommand && !_replayingViChange
                && stroke.Key != ConsoleKey.Escape && stroke.Character != '\u001b')
            {
                _viInsertKeys.Add(stroke);
            }

            Dispatch(KeyToken.FromStroke(stroke), stroke);
            DrainPending();
        }

        _point = _line.Length;
        Redisplay();
        _terminal.Write("\n");

        if (_eof)
        {
            return null;
        }

        if (_editor.Variables.RevertAllAtNewline)
        {
            _editor.History.RestoreOriginals();
        }
        else if (_historyIndex >= 0)
        {
            _editor.History.SetEntry(_historyIndex, _line);
        }

        if (_editor.AddToHistory && _line.Length > 0)
        {
            _editor.History.Add(_line);
        }

        return _line;
    }

    private void EnsureInitFile()
    {
        if (_editor.InitFileRead)
        {
            return;
        }

        if (_editor.Options.LoadInitFile)
        {
            ReadInitFile(null, automatic: true);
        }
        else
        {
            _editor.InitFileRead = true;
        }
    }

    private string TerminalName()
    {
        if (!string.IsNullOrEmpty(_editor.Options.TerminalName))
        {
            return _editor.Options.TerminalName;
        }

        var term = Environment.GetEnvironmentVariable("TERM");
        return string.IsNullOrEmpty(term) ? "dumb" : term;
    }

    private void WritePrompt()
    {
        if (_prompt.Length == 0 && !HasPromptPrefix())
        {
            _originLeft = _terminal.CursorLeft;
            _originTop = _terminal.CursorTop;
            return;
        }

        var prefix = PromptPrefix();
        var full = prefix + _prompt;
        var lastBreak = full.LastIndexOf('\n');
        if (lastBreak >= 0)
        {
            _terminal.Write(full[..(lastBreak + 1)]);
            _originLeft = 0;
            _originTop = _terminal.CursorTop;
            _terminal.Write(full[(lastBreak + 1)..]);
        }
        else
        {
            _originLeft = _terminal.CursorLeft;
            _originTop = _terminal.CursorTop;
            _terminal.Write(full);
        }
    }

    private bool HasPromptPrefix()
    {
        return _editor.Variables.ShowModeInPrompt || (_editor.Variables.MarkModifiedLines && IsHistoryModified());
    }

    private string PromptPrefix()
    {
        var builder = new StringBuilder();
        if (_editor.Variables.MarkModifiedLines && IsHistoryModified())
        {
            builder.Append('*');
        }

        if (_editor.Variables.ShowModeInPrompt)
        {
            if (_editor.EditingMode == EditingMode.Emacs)
            {
                builder.Append(_editor.Variables.EmacsModeString);
            }
            else
            {
                builder.Append(_viCommand ? _editor.Variables.ViCmdModeString : _editor.Variables.ViInsModeString);
            }
        }

        return builder.ToString();
    }

    private string LastPromptLine()
    {
        var prompt = _prompt;
        var idx = prompt.LastIndexOf('\n');
        return idx >= 0 ? prompt[(idx + 1)..] : prompt;
    }

    private bool IsHistoryModified()
    {
        return _historyIndex >= 0 && _historyIndex < _editor.History.Count
            && _line != _editor.History.GetOriginal(_historyIndex);
    }

    private void Redisplay()
    {
        var width = Math.Max(_terminal.Width, 1);
        var height = Math.Max(_terminal.Height, 1);
        var prefix = PromptPrefix() + LastPromptLine();
        var displayLine = BuildDisplay(_line);
        var horizontal = _editor.Variables.HorizontalScrollMode || height == 1;

        _terminal.SetCursor(_originLeft, _originTop);
        if (horizontal)
        {
            var text = prefix + displayLine;
            var pointWidth = TextUtil.DisplayWidth(prefix) + DisplayWidthBefore(_point);
            var start = 0;
            if (pointWidth >= width)
            {
                start = pointWidth - width + 1;
            }

            var shown = SliceByWidth(text, start, width);
            _terminal.Write(shown);
            var used = TextUtil.DisplayWidth(shown);
            if (used < width)
            {
                _terminal.Write(new string(' ', width - used));
            }

            var col = Math.Clamp(pointWidth - start, 0, width - 1);
            _terminal.SetCursor(col, _originTop);
            _displayRows = 1;
            return;
        }

        var combined = prefix + displayLine;
        var written = 0;
        var rows = 1;
        var colNow = _originLeft;
        foreach (var element in TextUtil.TextElements(combined))
        {
            var w = TextUtil.ElementWidth(element);
            if (colNow + w > width)
            {
                _terminal.Write("\n");
                colNow = 0;
                rows++;
            }

            _terminal.Write(TextUtil.DisplayForm(element));
            colNow += w;
            written++;
        }

        var pointWidth2 = TextUtil.DisplayWidth(prefix) + DisplayWidthBefore(_point);
        var totalWidth = _originLeft + pointWidth2;
        var cursorRow = _originTop + (totalWidth / width);
        var cursorCol = totalWidth % width;
        if (cursorCol == 0 && pointWidth2 > 0 && totalWidth > 0 && totalWidth % width == 0)
        {
            // Cursor sits at the start of the next row after a full row.
        }

        while (_displayRows > rows)
        {
            _terminal.SetCursor(0, _originTop + rows);
            _terminal.Write(new string(' ', width));
            rows++;
        }

        _displayRows = Math.Max(rows, 1);
        _terminal.SetCursor(Math.Min(cursorCol, width - 1), Math.Min(cursorRow, Math.Max(_terminal.Height - 1, 0)));
        _ = written;
    }

    private static string BuildDisplay(string line)
    {
        var builder = new StringBuilder();
        foreach (var element in TextUtil.TextElements(line))
        {
            builder.Append(TextUtil.DisplayForm(element));
        }

        return builder.ToString();
    }

    private int DisplayWidthBefore(int index)
    {
        return TextUtil.DisplayWidth(BuildDisplay(_line[..Math.Clamp(index, 0, _line.Length)]));
    }

    private static string SliceByWidth(string text, int startWidth, int width)
    {
        var builder = new StringBuilder();
        var seen = 0;
        var taken = 0;
        foreach (var element in TextUtil.TextElements(text))
        {
            var w = TextUtil.ElementWidth(element);
            if (seen + w <= startWidth)
            {
                seen += w;
                continue;
            }

            if (taken + w > width)
            {
                break;
            }

            builder.Append(TextUtil.DisplayForm(element));
            taken += w;
            seen += w;
        }

        return builder.ToString();
    }

    private KeyStroke ReadStroke()
    {
        if (_unread.Count > 0)
        {
            return _unread.Pop();
        }

        if (_pendingKeys.Count > 0)
        {
            return _pendingKeys.Dequeue();
        }

        return _terminal.ReadKey();
    }

    private void Dispatch(KeyToken token, KeyStroke stroke)
    {
        var map = CurrentMap();
        var sequence = new List<KeyToken> { token };
        var node = map.Root;
        if (!TryStep(ref node, token) && token.Kind is KeyTokenKind.Meta or KeyTokenKind.MetaControl or KeyTokenKind.MetaSpecial && _editor.EditingMode == EditingMode.Emacs)
        {
            node = _editor.Keymaps["emacs-meta"].Root;
            if (!TryStep(ref node, token))
            {
                FallbackOrBell(token, stroke);
                return;
            }
        }
        else if (node == map.Root)
        {
            FallbackOrBell(token, stroke);
            return;
        }

        while (node.Children.Count > 0)
        {
            if (node.Binding is not null)
            {
                if (!_terminal.KeyAvailable(_editor.Variables.KeyseqTimeout))
                {
                    ExecuteBinding(node.Binding, stroke);
                    return;
                }
            }

            var nextStroke = ReadStroke();
            if (_recording)
            {
                _recordedMacro.Add(nextStroke);
            }

            var next = KeyToken.FromStroke(nextStroke);
            sequence.Add(next);
            if (!node.Children.TryGetValue(next, out var child))
            {
                if (node.Binding is not null)
                {
                    if (node.Binding.Command is "prefix-meta" or "prefix-ctlx")
                    {
                        _unread.Push(nextStroke);
                        ExecuteBinding(node.Binding, stroke);
                        return;
                    }

                    ExecuteBinding(node.Binding, stroke);
                    DrainPending();
                    Dispatch(next, nextStroke);
                    return;
                }

                Bell();
                return;
            }

            node = child;
            stroke = nextStroke;
        }

        if (node.Binding is not null)
        {
            ExecuteBinding(node.Binding, stroke);
            return;
        }

        FallbackOrBell(token, stroke);
    }

    private static bool TryStep(ref KeymapNode node, KeyToken token)
    {
        if (node.Children.TryGetValue(token, out var child))
        {
            node = child;
            return true;
        }

        return false;
    }

    private void FallbackOrBell(KeyToken token, KeyStroke stroke)
    {
        if (!_viCommand && token.Kind == KeyTokenKind.Character && token.Char != '\0' && !char.IsControl(token.Char))
        {
            ExecuteCommand("self-insert", stroke);
            return;
        }

        if (!_viCommand && token.Kind == KeyTokenKind.Character && token.Char > 127)
        {
            ExecuteCommand("self-insert", stroke);
            return;
        }

        Bell();
    }

    private Keymap CurrentMap()
    {
        return _editor.CurrentKeymap(_viCommand);
    }

    private void DrainPending()
    {
        while (_pendingKeys.Count > 0 && !_accept && !_eof)
        {
            var pending = _pendingKeys.Dequeue();
            Dispatch(KeyToken.FromStroke(pending), pending);
        }
    }

    private void ExecuteBinding(KeyBinding binding, KeyStroke stroke)
    {
        if (binding.Macro is not null)
        {
            foreach (var ch in binding.Macro)
            {
                _pendingKeys.Enqueue(CharStroke(ch));
            }

            return;
        }

        if (binding.IsUnbound)
        {
            Bell();
            return;
        }

        if (binding.Command is null)
        {
            Bell();
            return;
        }

        ExecuteCommand(binding.Command, stroke);
    }

    private static KeyStroke CharStroke(char ch)
    {
        if (ch == '\n' || ch == '\r')
        {
            return new KeyStroke('\r', ConsoleKey.Enter, 0);
        }

        if (ch == '\u001b')
        {
            return new KeyStroke('\u001b', ConsoleKey.Escape, 0);
        }

        if (ch == '\t')
        {
            return new KeyStroke('\t', ConsoleKey.Tab, 0);
        }

        if (ch < 32)
        {
            var key = (ConsoleKey)(ConsoleKey.A + (ch - 1));
            return new KeyStroke(ch, key, ConsoleModifiers.Control);
        }

        return new KeyStroke(ch, ConsoleKey.None, 0);
    }

    private void ExecuteCommand(string command, KeyStroke stroke)
    {
        command = CommandNames.Canonical(command);
        if (command == "prefix-meta")
        {
            // FR-2.2: Esc only Meta-modifies the next key, so it must not consume the
            // argument, kill/yank run, or last-command state the way a finished command does.
            PrefixMeta();
            ClampPoint();
            return;
        }

        var count = _argPresent ? _arg : 1;
        var negative = count < 0;
        var repeat = Math.Abs(count == 0 ? 1 : count);
        var keepArg = command is "digit-argument" or "universal-argument" or "vi-arg-digit";

        if (command is not ("yank" or "yank-pop" or "vi-yank-pop"))
        {
            if (command is not ("digit-argument" or "universal-argument"))
            {
                _lastYank = command is "yank" or "yank-pop";
            }
        }

        if (command is not ("kill-line" or "backward-kill-line" or "unix-line-discard" or "kill-whole-line"
            or "kill-word" or "backward-kill-word" or "unix-word-rubout" or "unix-filename-rubout"
            or "kill-region" or "vi-delete" or "vi-rubout" or "vi-delete-to" or "vi-change-to"
            or "backward-delete-char" or "vi-unix-word-rubout"))
        {
            if (command is not ("digit-argument" or "universal-argument" or "yank" or "yank-pop"))
            {
                _lastKill = false;
            }
        }

        if (command is not ("complete" or "menu-complete" or "menu-complete-backward"))
        {
            _completionListed = false;
            if (command is not ("menu-complete" or "menu-complete-backward"))
            {
                _menuMatches = null;
            }
        }

        switch (command)
        {
            case "digit-argument":
                ApplyDigit(stroke);
                break;
            case "universal-argument":
                ApplyUniversal();
                break;
            case "vi-arg-digit":
                ApplyViDigit(stroke);
                break;
            case "prefix-meta":
                PrefixMeta();
                break;
            case "prefix-ctlx":
                PrefixCtlx();
                break;
            case "do-lowercase-version":
                DoLowercase(stroke);
                break;
            case "self-insert":
                if (!negative)
                {
                    SelfInsert(stroke, repeat);
                }

                break;
            case "accept-line":
            case "vi-eof-maybe":
                AcceptLine();
                break;
            case "end-of-file":
                EndOfFile();
                break;
            case "abort":
                Abort();
                break;
            case "beginning-of-line":
                _point = 0;
                break;
            case "end-of-line":
                _point = ViLimitEnd();
                break;
            case "forward-char":
                MoveChars(negative ? -repeat : repeat);
                break;
            case "backward-char":
                MoveChars(negative ? repeat : -repeat);
                break;
            case "forward-word":
                for (var i = 0; i < repeat; i++)
                {
                    _point = negative ? BackwardWord(_point) : ForwardWord(_point);
                }

                break;
            case "backward-word":
                for (var i = 0; i < repeat; i++)
                {
                    _point = negative ? ForwardWord(_point) : BackwardWord(_point);
                }

                break;
            case "delete-char":
                DeleteChars(negative ? -repeat : repeat);
                break;
            case "backward-delete-char":
                BackwardDelete(repeat, _argPresent);
                break;
            case "forward-backward-delete-char":
                if (_point >= _line.Length)
                {
                    BackwardDelete(repeat, false);
                }
                else
                {
                    DeleteChars(repeat);
                }

                break;
            case "quoted-insert":
                QuotedInsert(repeat);
                break;
            case "tab-insert":
                InsertRepeated("\t", repeat);
                break;
            case "transpose-chars":
                if (!negative)
                {
                    TransposeChars();
                }

                break;
            case "transpose-words":
                for (var i = 0; i < repeat; i++)
                {
                    TransposeWords();
                }

                break;
            case "upcase-word":
                ChangeWordCase(repeat, negative, WordCase.Upper);
                break;
            case "downcase-word":
                ChangeWordCase(repeat, negative, WordCase.Lower);
                break;
            case "capitalize-word":
                ChangeWordCase(repeat, negative, WordCase.Capitalize);
                break;
            case "overwrite-mode":
                if (_editor.EditingMode == EditingMode.Emacs)
                {
                    _overwrite = _argPresent ? count > 0 : !_overwrite;
                }

                break;
            case "kill-line":
                KillLine(negative);
                break;
            case "backward-kill-line":
            case "unix-line-discard":
                KillBackToStart(negative);
                break;
            case "kill-whole-line":
                KillRange(0, _line.Length, forward: true);
                break;
            case "kill-word":
                KillWords(repeat, backward: negative);
                break;
            case "backward-kill-word":
                KillWords(repeat, backward: !negative);
                break;
            case "unix-word-rubout":
            case "vi-unix-word-rubout":
                KillWordsBy(repeat, UnixWordStart);
                break;
            case "unix-filename-rubout":
                KillWordsBy(repeat, FilenameStart);
                break;
            case "delete-horizontal-space":
                DeleteHorizontalSpace();
                break;
            case "kill-region":
                KillRegion(delete: true);
                break;
            case "copy-region-as-kill":
                KillRegion(delete: false);
                break;
            case "copy-backward-word":
                CopyWords(repeat, backward: true);
                break;
            case "copy-forward-word":
                CopyWords(repeat, backward: false);
                break;
            case "yank":
                Yank(repeat);
                break;
            case "yank-pop":
            case "vi-yank-pop":
                YankPop();
                break;
            case "set-mark":
                _mark = _argPresent ? Math.Clamp(count, 0, _line.Length) : _point;
                break;
            case "exchange-point-and-mark":
                (_point, _mark) = (_mark, _point);
                _point = Math.Clamp(_point, 0, _line.Length);
                break;
            case "character-search":
                CharacterSearch(negative ? -repeat : repeat, backward: false);
                break;
            case "character-search-backward":
                CharacterSearch(negative ? -repeat : repeat, backward: true);
                break;
            case "previous-history":
                RepeatHistory(negative ? -repeat : repeat, previous: true);
                break;
            case "next-history":
                RepeatHistory(negative ? -repeat : repeat, previous: false);
                break;
            case "beginning-of-history":
                BeginningOfHistory();
                break;
            case "end-of-history":
                EndOfHistory();
                break;
            case "fetch-history":
            case "vi-fetch-history":
                FetchHistory(command == "vi-fetch-history");
                break;
            case "operate-and-get-next":
                OperateAndGetNext();
                break;
            case "yank-nth-arg":
                YankNthArg();
                break;
            case "yank-last-arg":
                YankLastArg();
                break;
            case "reverse-search-history":
                IncrementalSearch(reverse: true);
                break;
            case "forward-search-history":
                IncrementalSearch(reverse: false);
                break;
            case "non-incremental-reverse-search-history":
                NonIncrementalSearch(reverse: true);
                break;
            case "non-incremental-forward-search-history":
                NonIncrementalSearch(reverse: false);
                break;
            case "history-search-backward":
                HistoryPrefixSearch(reverse: true, substring: false);
                break;
            case "history-search-forward":
                HistoryPrefixSearch(reverse: false, substring: false);
                break;
            case "history-substring-search-backward":
                HistoryPrefixSearch(reverse: true, substring: true);
                break;
            case "history-substring-search-forward":
                HistoryPrefixSearch(reverse: false, substring: true);
                break;
            case "complete":
                Complete(listOnly: false);
                break;
            case "possible-completions":
                Complete(listOnly: true);
                break;
            case "insert-completions":
                InsertCompletions();
                break;
            case "menu-complete":
                MenuComplete(forward: true);
                break;
            case "menu-complete-backward":
                MenuComplete(forward: false);
                break;
            case "delete-char-or-list":
                if (_point == 0 || _point == _line.Length)
                {
                    Complete(listOnly: true);
                }
                else
                {
                    DeleteChars(1);
                }

                break;
            case "start-kbd-macro":
                _recording = true;
                _recordedMacro.Clear();
                break;
            case "end-kbd-macro":
                EndMacro();
                break;
            case "call-last-kbd-macro":
                CallMacro(repeat);
                break;
            case "print-last-kbd-macro":
                PrintMacro();
                break;
            case "undo":
            case "vi-undo":
                Undo();
                break;
            case "revert-line":
                RevertLine();
                break;
            case "clear-screen":
                ClearScreen(_argPresent);
                break;
            case "clear-display":
                _terminal.ClearScrollback();
                ClearScreen(false);
                break;
            case "redraw-current-line":
                Redisplay();
                break;
            case "tilde-expand":
                TildeExpand();
                break;
            case "insert-comment":
                InsertComment();
                break;
            case "re-read-init-file":
                ReadInitFile(null, automatic: false);
                break;
            case "dump-variables":
                DumpVariables(_argPresent);
                break;
            case "execute-named-command":
                ExecuteNamed(count);
                break;
            case "emacs-editing-mode":
                _editor.SetEditingModeSilent(EditingMode.Emacs);
                _viCommand = false;
                _viReplace = false;
                break;
            case "vi-editing-mode":
                _editor.SetEditingModeSilent(EditingMode.Vi);
                _viCommand = false;
                break;
            case "vi-movement-mode":
                EnterViCommand();
                break;
            case "vi-insertion-mode":
                _viCommand = false;
                break;
            case "vi-append-mode":
                if (_point < _line.Length)
                {
                    _point = TextUtil.NextElementIndex(_line, _point);
                }

                _viCommand = false;
                break;
            case "vi-insert-beg":
                _point = 0;
                _viCommand = false;
                break;
            case "vi-append-eol":
                _point = _line.Length;
                _viCommand = false;
                break;
            case "vi-next-word":
            case "vi-forward-word":
                ViWordMotion(repeat, big: stroke.Character == 'W', end: false, backward: false);
                break;
            case "vi-forward-bigword":
                ViWordMotion(repeat, big: true, end: false, backward: false);
                break;
            case "vi-prev-word":
            case "vi-backward-word":
                ViWordMotion(repeat, big: stroke.Character == 'B', end: false, backward: true);
                break;
            case "vi-backward-bigword":
                ViWordMotion(repeat, big: true, end: false, backward: true);
                break;
            case "vi-end-word":
                ViWordMotion(repeat, big: stroke.Character == 'E', end: true, backward: false);
                break;
            case "vi-end-bigword":
                ViWordMotion(repeat, big: true, end: true, backward: false);
                break;
            case "vi-first-print":
            case "vi-back-to-indent":
                ViFirstPrint();
                break;
            case "vi-column":
                ViColumn(count);
                break;
            case "vi-char-search":
                ViCharSearch(stroke, repeat);
                break;
            case "vi-match":
                ViMatch();
                break;
            case "vi-delete":
                ViDeleteChar(repeat);
                break;
            case "vi-rubout":
                BackwardDelete(repeat, true);
                break;
            case "vi-delete-to":
                ViOperator(stroke, repeat, change: false, yank: false);
                break;
            case "vi-change-to":
                ViOperator(stroke, repeat, change: true, yank: false);
                break;
            case "vi-yank-to":
                ViOperator(stroke, repeat, change: false, yank: true);
                break;
            case "vi-subst":
                if (stroke.Character == 'S')
                {
                    KillRange(0, _line.Length, true);
                    _viCommand = false;
                }
                else
                {
                    ViDeleteChar(repeat);
                    _viCommand = false;
                }

                break;
            case "vi-change-char":
                ViChangeChar(repeat);
                break;
            case "vi-replace":
                _viReplace = true;
                _viCommand = false;
                break;
            case "vi-overstrike":
                SelfInsert(stroke, 1);
                break;
            case "vi-overstrike-delete":
                BackwardDelete(1, false);
                break;
            case "vi-change-case":
                ViChangeCase(repeat);
                break;
            case "vi-yank-arg":
                ViYankArg(count);
                break;
            case "vi-put":
                ViPut(stroke.Character == 'P', repeat);
                break;
            case "vi-redo":
                ViRedo(repeat, _argPresent);
                break;
            case "vi-search":
                ViSearch(stroke.Character == '/');
                break;
            case "vi-search-again":
                ViSearchAgain(stroke.Character == 'N');
                break;
            case "vi-set-mark":
                ViSetMark();
                break;
            case "vi-goto-mark":
                ViGotoMark();
                break;
            case "vi-complete":
                if (stroke.Character == '*')
                {
                    InsertCompletions();
                }
                else if (stroke.Character == '=')
                {
                    Complete(listOnly: true);
                }
                else
                {
                    Complete(listOnly: false);
                }

                break;
            case "vi-tilde-expand":
                TildeExpand();
                _viCommand = false;
                break;
            case "previous-screen-line":
                ScreenLine(-repeat);
                break;
            case "next-screen-line":
                ScreenLine(repeat);
                break;
            default:
                Bell();
                break;
        }

        if (!keepArg)
        {
            _argPresent = false;
            _negativeArgPending = false;
            _arg = 1;
        }

        if (!_replayingViChange && _editor.EditingMode == EditingMode.Vi)
        {
            var recorded = command is "vi-delete-to" or "vi-change-to" or "vi-yank-to" ? _viCombinedCount : repeat;
            RememberViChange(command, stroke, recorded);
        }

        if (command is "yank" or "yank-pop" or "vi-yank-pop")
        {
            _lastYank = true;
        }
        else if (command is not ("digit-argument" or "universal-argument"))
        {
            if (command is not "yank-pop")
            {
                // yank-pop handled above
            }
        }

        if (command is not ("self-insert" or "vi-overstrike"))
        {
            _selfInsertRun = false;
        }

        _lastCommand = command;
        ClampPoint();
    }

    private void ApplyDigit(KeyStroke stroke)
    {
        var ch = stroke.Character;
        if (ch == '-' || (stroke.Modifiers.HasFlag(ConsoleModifiers.Alt) && ch == '-'))
        {
            _arg = _argPresent ? -Math.Abs(_arg) : -1;
            _argPresent = true;
            _negativeArgPending = true;
            return;
        }

        if (ch is >= '0' and <= '9')
        {
            var digit = ch - '0';
            if (!_argPresent)
            {
                _arg = digit;
            }
            else if (_arg == -1 && _negativeArgPending)
            {
                _arg = -digit;
                _negativeArgPending = false;
            }
            else
            {
                _arg = (_arg < 0 ? -1 : 1) * (Math.Abs(_arg) * 10 + digit);
            }

            _argPresent = true;
        }
    }

    private void ApplyUniversal()
    {
        if (!_argPresent)
        {
            _arg = 4;
            _argPresent = true;
        }
        else
        {
            _arg *= 4;
        }

        ReadUniversalDigits();
    }

    private void ReadUniversalDigits()
    {
        var sawDigit = false;
        var sawMinus = false;
        while (true)
        {
            var stroke = ReadStroke();
            var ch = stroke.Character;
            if (!sawDigit && !sawMinus && ch == '-')
            {
                // FR-10.2: a leading minus with no digits gives -1; digits keep the sign.
                sawMinus = true;
                _arg = -1;
                _argPresent = true;
                if (_recording)
                {
                    _recordedMacro.Add(stroke);
                }

                continue;
            }

            if (ch is >= '0' and <= '9')
            {
                var digit = ch - '0';
                if (!sawDigit)
                {
                    _arg = sawMinus ? -digit : digit;
                    sawDigit = true;
                }
                else
                {
                    _arg = (_arg < 0 ? -1 : 1) * (Math.Abs(_arg) * 10 + digit);
                }

                _argPresent = true;
                if (_recording)
                {
                    _recordedMacro.Add(stroke);
                }

                continue;
            }

            // FR-10.2: a minus after a digit is not part of the argument.
            _unread.Push(stroke);
            break;
        }
    }

    private void ApplyViDigit(KeyStroke stroke)
    {
        var digit = stroke.Character - '0';
        if (!_argPresent)
        {
            _arg = digit;
        }
        else
        {
            _arg = _arg * 10 + digit;
        }

        _argPresent = true;
    }

    private void PrefixMeta()
    {
        var stroke = ReadStroke();
        if (_recording)
        {
            _recordedMacro.Add(stroke);
        }

        var token = KeyToken.FromStroke(stroke).WithMeta();
        Dispatch(token, stroke);
    }

    private void PrefixCtlx()
    {
        var stroke = ReadStroke();
        if (_recording)
        {
            _recordedMacro.Add(stroke);
        }

        var token = KeyToken.FromStroke(stroke);
        var node = _editor.Keymaps["emacs-ctlx"].Root;
        if (node.Children.TryGetValue(token, out var child) && child.Binding is not null)
        {
            ExecuteBinding(child.Binding, stroke);
            return;
        }

        Bell();
    }

    private void DoLowercase(KeyStroke stroke)
    {
        var ch = char.ToLowerInvariant(stroke.Character);
        var token = _editor.EditingMode == EditingMode.Emacs
            ? KeyToken.Meta(ch)
            : KeyToken.FromChar(ch);
        Dispatch(token, new KeyStroke(ch, stroke.Key, stroke.Modifiers));
    }

    private void SelfInsert(KeyStroke stroke, int repeat)
    {
        var text = stroke.Character == '\0' ? "" : stroke.Character.ToString();
        if (text.Length == 0)
        {
            return;
        }

        if (!_selfInsertRun)
        {
            PushUndo();
            _selfInsertRun = true;
        }

        for (var i = 0; i < repeat; i++)
        {
            if ((_overwrite || _viReplace) && _point < _line.Length)
            {
                var next = TextUtil.NextElementIndex(_line, _point);
                _line = _line[.._point] + text + _line[next..];
                _point += text.Length;
            }
            else
            {
                _line = _line.Insert(_point, text);
                _point += text.Length;
            }
        }

        if (_editor.Variables.BlinkMatchingParen && text is ")" or "]" or "}")
        {
            BlinkMatch(text[0]);
        }

        if (_viReplace && stroke.Key == ConsoleKey.Escape)
        {
            _viReplace = false;
            EnterViCommand();
        }
    }

    private void AcceptLine()
    {
        _accept = true;
    }

    private void EndOfFile()
    {
        if (_line.Length == 0)
        {
            _eof = true;
            return;
        }

        var count = _argPresent ? _arg : 1;
        DeleteChars(count == 0 ? 1 : count);
    }

    private void Abort()
    {
        _argPresent = false;
        _arg = 1;
        _recording = false;
        Bell();
    }

    private void MoveChars(int delta)
    {
        if (delta > 0)
        {
            for (var i = 0; i < delta; i++)
            {
                if (_point >= _line.Length)
                {
                    break;
                }

                _point = TextUtil.NextElementIndex(_line, _point);
            }
        }
        else
        {
            for (var i = 0; i < -delta; i++)
            {
                if (_point <= 0)
                {
                    break;
                }

                _point = TextUtil.PreviousElementIndex(_line, _point);
            }
        }

        ClampPoint();
    }

    private int ViLimitEnd()
    {
        if (_viCommand && _line.Length > 0)
        {
            return TextUtil.PreviousElementIndex(_line, _line.Length);
        }

        return _line.Length;
    }

    private void ClampPoint()
    {
        _point = Math.Clamp(_point, 0, _line.Length);
        if (_viCommand && _line.Length > 0 && _point >= _line.Length)
        {
            _point = TextUtil.PreviousElementIndex(_line, _line.Length);
        }
    }

    private int ForwardWord(int point)
    {
        var i = point;
        while (i < _line.Length)
        {
            var next = TextUtil.NextElementIndex(_line, i);
            if (TextUtil.IsWordChar(_line[i..next]))
            {
                break;
            }

            i = next;
        }

        while (i < _line.Length)
        {
            var next = TextUtil.NextElementIndex(_line, i);
            if (!TextUtil.IsWordChar(_line[i..next]))
            {
                break;
            }

            i = next;
        }

        return i;
    }

    private int BackwardWord(int point)
    {
        var i = point;
        while (i > 0)
        {
            var prev = TextUtil.PreviousElementIndex(_line, i);
            if (TextUtil.IsWordChar(_line[prev..i]))
            {
                break;
            }

            i = prev;
        }

        while (i > 0)
        {
            var prev = TextUtil.PreviousElementIndex(_line, i);
            if (!TextUtil.IsWordChar(_line[prev..i]))
            {
                break;
            }

            i = prev;
        }

        return i;
    }

    private void DeleteChars(int count)
    {
        if (count < 0)
        {
            BackwardDelete(-count, false);
            return;
        }

        if (_point >= _line.Length)
        {
            Bell();
            return;
        }

        PushUndo();
        for (var i = 0; i < count && _point < _line.Length; i++)
        {
            var next = TextUtil.NextElementIndex(_line, _point);
            _line = _line.Remove(_point, next - _point);
        }
    }

    private void BackwardDelete(int count, bool kill)
    {
        if (_point <= 0)
        {
            Bell();
            return;
        }

        if (_overwrite && !_viCommand)
        {
            PushUndo();
            var prev = TextUtil.PreviousElementIndex(_line, _point);
            _line = _line[..prev] + " " + _line[_point..];
            _point = prev;
            return;
        }

        var start = _point;
        for (var i = 0; i < count && start > 0; i++)
        {
            start = TextUtil.PreviousElementIndex(_line, start);
        }

        var killed = _line[start.._point];
        PushUndo();
        _line = _line.Remove(start, _point - start);
        _point = start;
        if (kill)
        {
            AddKill(killed, backward: true);
        }
    }

    private void QuotedInsert(int repeat)
    {
        var stroke = ReadStroke();
        var text = stroke.Key == ConsoleKey.Enter || stroke.Character is '\r' or '\n'
            ? "\n"
            : stroke.Character.ToString();
        PushUndo();
        for (var i = 0; i < repeat; i++)
        {
            _line = _line.Insert(_point, text);
            _point += text.Length;
        }
    }

    private void InsertText(string text, bool undo)
    {
        if (undo)
        {
            PushUndo();
        }

        _line = _line.Insert(_point, text);
        _point += text.Length;
    }

    private void InsertRepeated(string text, int repeat)
    {
        PushUndo();
        for (var i = 0; i < repeat; i++)
        {
            _line = _line.Insert(_point, text);
            _point += text.Length;
        }
    }

    private void TransposeChars()
    {
        if (_line.Length == 0)
        {
            return;
        }

        PushUndo();
        if (_point >= _line.Length)
        {
            var last = TextUtil.PreviousElementIndex(_line, _line.Length);
            var prev = TextUtil.PreviousElementIndex(_line, last);
            if (last == 0)
            {
                return;
            }

            var a = _line[prev..last];
            var b = _line[last..];
            _line = _line[..prev] + b + a;
            _point = _line.Length;
            return;
        }

        if (_point == 0)
        {
            return;
        }

        var before = TextUtil.PreviousElementIndex(_line, _point);
        var after = TextUtil.NextElementIndex(_line, _point);
        var left = _line[before.._point];
        var right = _line[_point..after];
        _line = _line[..before] + right + left + _line[after..];
        _point = before + right.Length + left.Length;
    }

    private void TransposeWords()
    {
        var end2 = ForwardWord(_point);
        var start2 = BackwardWord(end2);
        var start1 = BackwardWord(_point);
        if (start1 == start2)
        {
            return;
        }

        PushUndo();
        var w1 = _line[start1..start2];
        var mid = _line[start2..end2];
        // simpler: swap words around point
        var wordBeforeStart = BackwardWord(_point);
        var wordBeforeEnd = ForwardWord(wordBeforeStart);
        var wordAfterStart = wordBeforeEnd;
        while (wordAfterStart < _line.Length && !TextUtil.IsWordChar(TextUtil.TextElements(_line[wordAfterStart..])[0]))
        {
            wordAfterStart = TextUtil.NextElementIndex(_line, wordAfterStart);
        }

        var wordAfterEnd = ForwardWord(wordAfterStart);
        if (wordAfterStart >= _line.Length)
        {
            return;
        }

        var before = _line[wordBeforeStart..wordBeforeEnd];
        var between = _line[wordBeforeEnd..wordAfterStart];
        var after = _line[wordAfterStart..wordAfterEnd];
        _line = _line[..wordBeforeStart] + after + between + before + _line[wordAfterEnd..];
        _point = wordAfterEnd;
        _ = (end2, start1, w1, mid);
    }

    private void ChangeWordCase(int repeat, bool negative, WordCase mode)
    {
        PushUndo();
        if (negative)
        {
            for (var i = 0; i < repeat; i++)
            {
                var start = BackwardWord(_point);
                ApplyCase(start, _point, mode);
            }

            return;
        }

        for (var i = 0; i < repeat; i++)
        {
            var start = _point;
            while (start < _line.Length)
            {
                var next = TextUtil.NextElementIndex(_line, start);
                if (TextUtil.IsWordChar(_line[start..next]))
                {
                    break;
                }

                start = next;
            }

            var end = ForwardWord(start);
            ApplyCase(start, end, mode);
            _point = end;
        }
    }

    private void ApplyCase(int start, int end, WordCase mode)
    {
        if (start >= end)
        {
            return;
        }

        var slice = _line[start..end];
        var changed = mode switch
        {
            WordCase.Upper => slice.ToUpperInvariant(),
            WordCase.Lower => slice.ToLowerInvariant(),
            _ => Capitalize(slice),
        };
        _line = _line[..start] + changed + _line[end..];
    }

    private static string Capitalize(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        var elements = TextUtil.TextElements(text);
        var builder = new StringBuilder();
        builder.Append(elements[0].ToUpperInvariant());
        for (var i = 1; i < elements.Count; i++)
        {
            builder.Append(elements[i].ToLowerInvariant());
        }

        return builder.ToString();
    }

    private void KillLine(bool negative)
    {
        if (negative)
        {
            KillRange(0, _point, forward: false);
        }
        else
        {
            KillRange(_point, _line.Length, forward: true);
        }
    }

    private void KillBackToStart(bool negative)
    {
        if (negative)
        {
            KillRange(_point, _line.Length, forward: true);
        }
        else
        {
            KillRange(0, _point, forward: false);
        }
    }

    private void KillTo(int target, bool forward)
    {
        var start = Math.Min(_point, target);
        var end = Math.Max(_point, target);
        KillRange(start, end, forward);
    }

    private void KillWords(int repeat, bool backward)
    {
        var first = backward ? BackwardWord(_point) : ForwardWord(_point);
        if (first == _point)
        {
            Bell();
            return;
        }

        // FR-13.5: one counted kill command is one undo step.
        PushUndo();
        _suppressKillUndo = true;
        try
        {
            for (var i = 0; i < repeat; i++)
            {
                var target = backward ? BackwardWord(_point) : ForwardWord(_point);
                if (target == _point)
                {
                    Bell();
                    return;
                }

                KillTo(target, forward: !backward);
            }
        }
        finally
        {
            _suppressKillUndo = false;
        }
    }

    private void KillWordsBy(int repeat, Func<int, int> startOfWord)
    {
        var first = startOfWord(_point);
        if (first == _point)
        {
            Bell();
            return;
        }

        // FR-13.5: one counted kill command is one undo step.
        PushUndo();
        _suppressKillUndo = true;
        try
        {
            for (var i = 0; i < repeat; i++)
            {
                var target = startOfWord(_point);
                if (target == _point)
                {
                    Bell();
                    return;
                }

                KillTo(target, forward: false);
            }
        }
        finally
        {
            _suppressKillUndo = false;
        }
    }

    private void CopyWords(int repeat, bool backward)
    {
        if (backward)
        {
            var start = _point;
            for (var i = 0; i < repeat; i++)
            {
                var next = BackwardWord(start);
                if (next == start)
                {
                    break;
                }

                start = next;
            }

            CopyRange(start, _point);
            return;
        }

        var end = _point;
        for (var i = 0; i < repeat; i++)
        {
            var next = ForwardWord(end);
            if (next == end)
            {
                break;
            }

            end = next;
        }

        CopyRange(_point, end);
    }

    private void KillRange(int start, int end, bool forward)
    {
        if (start == end)
        {
            Bell();
            return;
        }

        var text = _line[start..end];
        if (!_suppressKillUndo)
        {
            PushUndo();
        }

        _line = _line.Remove(start, end - start);
        _point = start;
        AddKill(text, backward: !forward);
    }

    private void AddKill(string text, bool backward)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (_lastKill && _killRing.Count > 0)
        {
            _killRing[^1] = backward ? text + _killRing[^1] : _killRing[^1] + text;
        }
        else
        {
            _killRing.Add(text);
            if (_killRing.Count > 10)
            {
                _killRing.RemoveAt(0);
            }
        }

        _killIndex = _killRing.Count - 1;
        _lastKill = true;
    }

    private int UnixWordStart(int point)
    {
        var i = point;
        while (i > 0)
        {
            var prev = TextUtil.PreviousElementIndex(_line, i);
            if (!TextUtil.IsWhiteSpaceElement(_line[prev..i]))
            {
                break;
            }

            i = prev;
        }

        while (i > 0)
        {
            var prev = TextUtil.PreviousElementIndex(_line, i);
            if (TextUtil.IsWhiteSpaceElement(_line[prev..i]))
            {
                break;
            }

            i = prev;
        }

        return i;
    }

    private int FilenameStart(int point)
    {
        var i = point;
        while (i > 0)
        {
            var prev = TextUtil.PreviousElementIndex(_line, i);
            var el = _line[prev..i];
            if (TextUtil.IsWhiteSpaceElement(el) || el is "/" or "\\")
            {
                break;
            }

            i = prev;
        }

        return i;
    }

    private void DeleteHorizontalSpace()
    {
        var start = _point;
        while (start > 0)
        {
            var prev = TextUtil.PreviousElementIndex(_line, start);
            if (_line[prev] is not (' ' or '\t'))
            {
                break;
            }

            start = prev;
        }

        var end = _point;
        while (end < _line.Length && _line[end] is ' ' or '\t')
        {
            end++;
        }

        if (start == end)
        {
            return;
        }

        PushUndo();
        _line = _line.Remove(start, end - start);
        _point = start;
    }

    private void KillRegion(bool delete)
    {
        var start = Math.Min(_point, _mark);
        var end = Math.Max(_point, _mark);
        if (delete)
        {
            KillRange(start, end, forward: _point >= _mark);
        }
        else
        {
            CopyRange(start, end);
        }
    }

    private void CopyRange(int start, int end)
    {
        if (start > end)
        {
            (start, end) = (end, start);
        }

        AddKill(_line[start..end], backward: false);
        _lastKill = false;
    }

    private void Yank(int repeat)
    {
        if (_killRing.Count == 0)
        {
            Bell();
            return;
        }

        _killIndex = _killRing.Count - 1;
        var text = string.Concat(Enumerable.Repeat(_killRing[_killIndex], Math.Max(repeat, 1)));
        PushUndo();
        _yankStart = _point;
        _line = _line.Insert(_point, text);
        _point += text.Length;
        _yankLength = text.Length;
        _lastYank = true;
    }

    private void YankPop()
    {
        if (!_lastYank || _killRing.Count == 0)
        {
            Bell();
            return;
        }

        _killIndex = (_killIndex - 1 + _killRing.Count) % _killRing.Count;
        var text = _killRing[_killIndex];
        PushUndo();
        _line = _line.Remove(_yankStart, _yankLength);
        _line = _line.Insert(_yankStart, text);
        _yankLength = text.Length;
        _point = _yankStart + text.Length;
        _lastYank = true;
    }

    private void CharacterSearch(int count, bool backward)
    {
        var stroke = ReadStroke();
        var target = stroke.Character.ToString();
        var found = 0;
        var i = _point;
        var step = backward ? -1 : 1;
        if (count < 0)
        {
            step = -step;
            count = -count;
        }

        while (found < count)
        {
            if (step > 0)
            {
                i = TextUtil.NextElementIndex(_line, i);
                if (i >= _line.Length)
                {
                    Bell();
                    return;
                }

                var next = TextUtil.NextElementIndex(_line, i);
                if (_line[i..next] == target)
                {
                    found++;
                    if (found == count)
                    {
                        _point = i;
                    }
                }
            }
            else
            {
                if (i <= 0)
                {
                    Bell();
                    return;
                }

                i = TextUtil.PreviousElementIndex(_line, i);
                var next = TextUtil.NextElementIndex(_line, i);
                if (_line[i..next] == target)
                {
                    found++;
                    if (found == count)
                    {
                        _point = i;
                    }
                }
            }
        }
    }

    private void SaveTypedIfNeeded()
    {
        if (_historyIndex < 0)
        {
            _savedTyped = _line;
            _savedPoint = _point;
        }
        else
        {
            _editor.History.SetEntry(_historyIndex, _line);
        }
    }

    private void LoadHistoryEntry(int index)
    {
        _historyIndex = index;
        _line = _editor.History.Entries[index];
        _startLine = _line;
        _point = _editor.Variables.HistoryPreservePoint ? Math.Min(_savedPoint, _line.Length) : _line.Length;
        _undo.Clear();
        ClampPoint();
    }

    private void RepeatHistory(int count, bool previous)
    {
        var steps = Math.Abs(count == 0 ? 1 : count);
        var goPrevious = count < 0 ? !previous : previous;
        for (var i = 0; i < steps; i++)
        {
            if (goPrevious)
            {
                if (!PreviousHistory())
                {
                    return;
                }
            }
            else if (!NextHistory())
            {
                return;
            }
        }
    }

    private bool PreviousHistory()
    {
        if (_editor.History.Count == 0)
        {
            Bell();
            return false;
        }

        SaveTypedIfNeeded();
        if (_historyIndex < 0)
        {
            LoadHistoryEntry(_editor.History.Count - 1);
            return true;
        }

        if (_historyIndex > 0)
        {
            LoadHistoryEntry(_historyIndex - 1);
            return true;
        }

        Bell();
        return false;
    }

    private bool NextHistory()
    {
        if (_historyIndex < 0)
        {
            Bell();
            return false;
        }

        SaveTypedIfNeeded();
        if (_historyIndex < _editor.History.Count - 1)
        {
            LoadHistoryEntry(_historyIndex + 1);
            return true;
        }

        _historyIndex = -1;
        _line = _savedTyped;
        _point = _editor.Variables.HistoryPreservePoint ? Math.Min(_savedPoint, _line.Length) : _line.Length;
        return true;
    }

    private void BeginningOfHistory()
    {
        if (_editor.History.Count == 0)
        {
            Bell();
            return;
        }

        SaveTypedIfNeeded();
        LoadHistoryEntry(0);
    }

    private void EndOfHistory()
    {
        if (_historyIndex >= 0)
        {
            SaveTypedIfNeeded();
        }

        _historyIndex = -1;
        _line = _savedTyped;
        _point = _line.Length;
    }

    private void FetchHistory(bool vi)
    {
        if (_editor.History.Count == 0)
        {
            Bell();
            return;
        }

        SaveTypedIfNeeded();
        int index;
        if (!_argPresent)
        {
            index = vi ? 0 : 0;
        }
        else if (_arg < 0)
        {
            index = _editor.History.Count + _arg;
        }
        else
        {
            index = _arg - 1;
        }

        if (index < 0 || index >= _editor.History.Count)
        {
            Bell();
            return;
        }

        LoadHistoryEntry(index);
    }

    private void OperateAndGetNext()
    {
        var next = _historyIndex < 0 ? _editor.History.Count : _historyIndex + 1;
        _operateNext = next;
        AcceptLine();
    }

    private IReadOnlyList<string> PreviousHistoryWords()
    {
        if (_editor.History.Count == 0)
        {
            return [];
        }

        var index = _historyIndex < 0 ? _editor.History.Count - 1 : _historyIndex - 1;
        if (index < 0)
        {
            return [];
        }

        return HistoryWords.Split(_editor.History.Entries[index]);
    }

    private void YankNthArg()
    {
        var words = PreviousHistoryWords();
        if (words.Count == 0)
        {
            Bell();
            return;
        }

        int n;
        if (!_argPresent)
        {
            n = 1;
        }
        else if (_arg < 0)
        {
            n = words.Count + _arg - 1;
        }
        else
        {
            n = _arg;
        }

        if (n < 0 || n >= words.Count)
        {
            Bell();
            return;
        }

        InsertText(words[n], true);
    }

    private void YankLastArg()
    {
        if (_lastCommand == "yank-last-arg" && _yankArgHistory >= 0)
        {
            var next = _yankArgHistory - 1;
            if (next < 0)
            {
                Bell();
                return;
            }

            var words = HistoryWords.Split(_editor.History.Entries[next]);
            if (words.Count == 0)
            {
                Bell();
                return;
            }

            PushUndo();
            _line = _line.Remove(_yankArgStart, _yankArgLength);
            var word = words[^1];
            _line = _line.Insert(_yankArgStart, word);
            _yankArgLength = word.Length;
            _point = _yankArgStart + word.Length;
            _yankArgHistory = next;
            return;
        }

        var prev = PreviousHistoryWords();
        if (prev.Count == 0)
        {
            Bell();
            return;
        }

        _yankArgStart = _point;
        InsertText(prev[^1], true);
        _yankArgLength = prev[^1].Length;
        _yankArgHistory = _historyIndex < 0 ? _editor.History.Count - 1 : _historyIndex - 1;
    }

    private bool Matches(string entry, string query, bool prefix, bool substring)
    {
        var comparison = _editor.Variables.SearchIgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (prefix)
        {
            return entry.StartsWith(query, comparison);
        }

        if (substring || query.Length > 0)
        {
            return entry.Contains(query, comparison);
        }

        return false;
    }

    private void IncrementalSearch(bool reverse)
    {
        var originalLine = _line;
        var originalPoint = _point;
        var originalHistory = _historyIndex;
        _isearchQuery = "";
        var foundIndex = _historyIndex;
        UpdateIsearchPrompt(reverse);

        while (true)
        {
            var stroke = ReadStroke();
            var token = KeyToken.FromStroke(stroke);
            if (token.Kind == KeyTokenKind.Control && token.Char == 'g')
            {
                _line = originalLine;
                _point = originalPoint;
                _historyIndex = originalHistory;
                RestoreMainPrompt();
                return;
            }

            if (IsIsearchTerminator(token, stroke))
            {
                _lastSearch = _isearchQuery;
                _lastSearchReverse = reverse;
                RestoreMainPrompt();
                if (token.Kind == KeyTokenKind.Control && token.Char == 'j')
                {
                    AcceptLine();
                }

                return;
            }

            if (token.Kind == KeyTokenKind.Control && token.Char is 'q' or 'v')
            {
                var quoted = ReadStroke();
                _isearchQuery += quoted.Character;
            }
            else if (token.Kind == KeyTokenKind.Control && token.Char == 'r')
            {
                reverse = true;
                if (_isearchQuery.Length == 0 && _lastSearch.Length > 0)
                {
                    _isearchQuery = _lastSearch;
                }
                else
                {
                    var next = FindHistory(_isearchQuery, reverse, foundIndex, skipCurrent: true);
                    if (next >= 0)
                    {
                        foundIndex = next;
                        LoadHistoryEntry(next);
                    }
                    else
                    {
                        Bell();
                    }

                    UpdateIsearchPrompt(reverse);
                    Redisplay();
                    continue;
                }
            }
            else if (token.Kind == KeyTokenKind.Control && token.Char == 's')
            {
                reverse = false;
                var next = FindHistory(_isearchQuery, reverse, foundIndex, skipCurrent: true);
                if (next >= 0)
                {
                    foundIndex = next;
                    LoadHistoryEntry(next);
                }
                else
                {
                    Bell();
                }

                UpdateIsearchPrompt(reverse);
                Redisplay();
                continue;
            }
            else if (stroke.Key == ConsoleKey.Backspace || (token.Kind == KeyTokenKind.Control && token.Char == 'h'))
            {
                if (_isearchQuery.Length > 0)
                {
                    _isearchQuery = _isearchQuery[..^1];
                }
            }
            else if (token.Kind == KeyTokenKind.Character && !char.IsControl(token.Char))
            {
                _isearchQuery += token.Char;
            }
            else
            {
                _lastSearch = _isearchQuery;
                _lastSearchReverse = reverse;
                RestoreMainPrompt();
                Dispatch(token, stroke);
                return;
            }

            if (_isearchQuery.Length > 0)
            {
                var idx = FindHistory(_isearchQuery, reverse, reverse ? _editor.History.Count : -1, skipCurrent: false);
                if (idx >= 0)
                {
                    foundIndex = idx;
                    LoadHistoryEntry(idx);
                }
                else
                {
                    Bell();
                }
            }

            UpdateIsearchPrompt(reverse);
            Redisplay();
        }
    }

    private bool IsIsearchTerminator(KeyToken token, KeyStroke stroke)
    {
        var terms = _editor.Variables.IsearchTerminators;
        if (stroke.Key == ConsoleKey.Escape || token.Equals(KeyToken.Escape))
        {
            return terms.Contains('\u001b');
        }

        if (token.Kind == KeyTokenKind.Control && token.Char == 'j')
        {
            return terms.Contains('\n') || terms.Contains('\r') || stroke.Key == ConsoleKey.Enter;
        }

        return token.Kind == KeyTokenKind.Character && terms.Contains(token.Char);
    }

    private int FindHistory(string query, bool reverse, int from, bool skipCurrent)
    {
        if (_editor.History.Count == 0 || query.Length == 0)
        {
            return -1;
        }

        if (reverse)
        {
            var start = from >= _editor.History.Count ? _editor.History.Count - 1 : from - (skipCurrent ? 1 : 0);
            if (!skipCurrent && from >= 0 && from < _editor.History.Count)
            {
                start = from;
            }

            if (from >= _editor.History.Count || from < 0)
            {
                start = _editor.History.Count - 1;
            }

            for (var i = start; i >= 0; i--)
            {
                if (Matches(_editor.History.Entries[i], query, prefix: false, substring: true))
                {
                    return i;
                }
            }
        }
        else
        {
            var start = from < 0 ? 0 : from + (skipCurrent ? 1 : 0);
            for (var i = start; i < _editor.History.Count; i++)
            {
                if (Matches(_editor.History.Entries[i], query, prefix: false, substring: true))
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private void UpdateIsearchPrompt(bool reverse)
    {
        var label = reverse ? "(reverse-i-search)`" : "(i-search)`";
        _terminal.SetCursor(_originLeft, _originTop);
        _terminal.Write(label + _isearchQuery + "': ");
    }

    private void RestoreMainPrompt()
    {
        _terminal.SetCursor(_originLeft, _originTop);
        _terminal.Write(PromptPrefix() + LastPromptLine());
    }

    private void NonIncrementalSearch(bool reverse)
    {
        var query = ReadPromptString(reverse ? "(reverse-i-search)`': " : "(i-search)`': ");
        if (query is null)
        {
            return;
        }

        _lastSearch = query;
        _lastSearchReverse = reverse;
        SaveTypedIfNeeded();
        var start = reverse ? _editor.History.Count - 1 : 0;
        if (_historyIndex >= 0)
        {
            start = reverse ? _historyIndex - 1 : _historyIndex + 1;
        }

        var idx = FindHistory(query, reverse, reverse ? start + 1 : start - 1, skipCurrent: false);
        if (reverse)
        {
            idx = -1;
            for (var i = start; i >= 0; i--)
            {
                if (Matches(_editor.History.Entries[i], query, false, true))
                {
                    idx = i;
                    break;
                }
            }
        }
        else
        {
            idx = -1;
            for (var i = Math.Max(start, 0); i < _editor.History.Count; i++)
            {
                if (Matches(_editor.History.Entries[i], query, false, true))
                {
                    idx = i;
                    break;
                }
            }
        }

        if (idx < 0)
        {
            Bell();
            RestoreMainPrompt();
            return;
        }

        LoadHistoryEntry(idx);
        RestoreMainPrompt();
    }

    private string? ReadPromptString(string prompt)
    {
        _terminal.Write("\n");
        _terminal.Write(prompt);
        var builder = new StringBuilder();
        while (true)
        {
            var stroke = ReadStroke();
            if (stroke.Key == ConsoleKey.Enter || stroke.Character is '\r' or '\n')
            {
                return builder.ToString();
            }

            if (stroke.Key == ConsoleKey.Escape)
            {
                return builder.ToString();
            }

            var token = KeyToken.FromStroke(stroke);
            if (token.Kind == KeyTokenKind.Control && token.Char == 'g')
            {
                Bell();
                return null;
            }

            if (token.Kind == KeyTokenKind.Control && token.Char is 'q' or 'v')
            {
                var quoted = ReadStroke();
                builder.Append(quoted.Character);
                _terminal.Write(quoted.Character.ToString());
                continue;
            }

            if (stroke.Key == ConsoleKey.Backspace)
            {
                if (builder.Length > 0)
                {
                    builder.Length--;
                }

                continue;
            }

            if (stroke.Character != '\0' && !char.IsControl(stroke.Character))
            {
                builder.Append(stroke.Character);
                _terminal.Write(stroke.Character.ToString());
            }
        }
    }

    private void HistoryPrefixSearch(bool reverse, bool substring)
    {
        var query = _line[.._point];
        SaveTypedIfNeeded();
        var start = _historyIndex < 0 ? (reverse ? _editor.History.Count - 1 : 0) : (reverse ? _historyIndex - 1 : _historyIndex + 1);
        var idx = -1;
        if (reverse)
        {
            for (var i = start; i >= 0; i--)
            {
                if (Matches(_editor.History.Entries[i], query, prefix: !substring, substring: substring))
                {
                    idx = i;
                    break;
                }
            }
        }
        else
        {
            for (var i = Math.Max(start, 0); i < _editor.History.Count; i++)
            {
                if (Matches(_editor.History.Entries[i], query, prefix: !substring, substring: substring))
                {
                    idx = i;
                    break;
                }
            }
        }

        if (idx < 0)
        {
            Bell();
            return;
        }

        LoadHistoryEntry(idx);
        _point = Math.Min(query.Length, _line.Length);
    }

    private (int Start, int End) CompletionWord()
    {
        var end = _point;
        var start = end;
        while (start > 0)
        {
            var prev = TextUtil.PreviousElementIndex(_line, start);
            if (TextUtil.IsWhiteSpaceElement(_line[prev..start]))
            {
                break;
            }

            start = prev;
        }

        return (start, end);
    }

    private List<string> GetMatches(int start, int end)
    {
        if (_editor.CompletionHandler is not null)
        {
            var result = _editor.CompletionHandler(_line, start, end);
            // §6.11: a null callback result is no matches, not file-name completion.
            return result is null ? [] : result.ToList();
        }

        return FileMatches(_line[start..end]);
    }

    private List<string> FileMatches(string word)
    {
        var expanded = word;
        if (_editor.Variables.ExpandTilde)
        {
            expanded = ExpandTildeText(word);
        }

        var dir = Directory.GetCurrentDirectory();
        var prefix = expanded;
        var slash = Math.Max(expanded.LastIndexOf('/'), expanded.LastIndexOf('\\'));
        if (slash >= 0)
        {
            dir = expanded[..(slash + 1)];
            if (!Path.IsPathRooted(dir))
            {
                dir = Path.Combine(Directory.GetCurrentDirectory(), dir);
            }

            prefix = expanded[(slash + 1)..];
        }

        var matches = new List<string>();
        if (!Directory.Exists(dir))
        {
            return matches;
        }

        foreach (var path in Directory.EnumerateFileSystemEntries(dir))
        {
            var name = Path.GetFileName(path);
            if (!_editor.Variables.MatchHiddenFiles && name.StartsWith('.') && !prefix.StartsWith('.'))
            {
                continue;
            }

            if (!FileNameEquals(name, prefix))
            {
                continue;
            }

            var display = slash >= 0 ? word[..(word.LastIndexOfAny(['/', '\\']) + 1)] + name : name;
            if (_editor.Variables.MarkDirectories && Directory.Exists(path))
            {
                display += OperatingSystem.IsWindows() ? "\\" : "/";
            }

            matches.Add(display);
        }

        matches.Sort(StringComparer.Ordinal);
        return matches;
    }

    private bool FileNameEquals(string name, string prefix)
    {
        var comparison = _editor.Variables.CompletionIgnoreCase || _editor.Variables.CompletionMapCase
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (_editor.Variables.CompletionMapCase)
        {
            name = name.Replace('_', '-');
            prefix = prefix.Replace('_', '-');
        }

        return name.StartsWith(prefix, comparison);
    }

    private void Complete(bool listOnly)
    {
        if (_editor.Variables.DisableCompletion && !listOnly)
        {
            InsertText("\t", true);
            return;
        }

        var (start, end) = CompletionWord();
        var matches = GetMatches(start, end);
        if (matches.Count == 0)
        {
            Bell();
            return;
        }

        if (listOnly)
        {
            ListMatches(matches);
            return;
        }

        if (matches.Count == 1)
        {
            ReplaceWord(start, end, matches[0], addSpace: !matches[0].EndsWith('/') && !matches[0].EndsWith('\\'));
            return;
        }

        var common = CommonPrefix(matches);
        var word = _line[start..end];
        if (common.Length > word.Length)
        {
            ReplaceWord(start, end, common, addSpace: false);
            return;
        }

        if (_editor.Variables.ShowAllIfAmbiguous || (_editor.Variables.ShowAllIfUnmodified && common.Length == 0))
        {
            ListMatches(matches);
            return;
        }

        if (_completionListed)
        {
            ListMatches(matches);
            _completionListed = false;
        }
        else
        {
            Bell();
            _completionListed = true;
        }
    }

    private void ReplaceWord(int start, int end, string replacement, bool addSpace)
    {
        PushUndo();
        var insert = replacement;
        var skip = 0;
        if (_editor.Variables.SkipCompletedText)
        {
            // FR-11.12: do not insert the part of the match that already sits after point.
            var wordEnd = end;
            while (wordEnd < _line.Length)
            {
                var next = TextUtil.NextElementIndex(_line, wordEnd);
                if (TextUtil.IsWhiteSpaceElement(_line[wordEnd..next]))
                {
                    break;
                }

                wordEnd = next;
            }

            var rest = _line[end..wordEnd];
            var prefix = _line[start..end];
            if (replacement.StartsWith(prefix, StringComparison.Ordinal) && replacement.Length >= prefix.Length)
            {
                var extra = replacement[prefix.Length..];
                while (skip < extra.Length && skip < rest.Length)
                {
                    var extraNext = TextUtil.NextElementIndex(extra, skip);
                    var restNext = TextUtil.NextElementIndex(rest, skip);
                    if (extra[skip..extraNext] != rest[skip..restNext])
                    {
                        break;
                    }

                    skip = extraNext;
                    if (restNext != extraNext)
                    {
                        break;
                    }
                }
            }
        }

        _line = _line[..start] + insert + _line[(end + skip)..];
        _point = start + insert.Length;
        if (addSpace)
        {
            _line = _line.Insert(_point, " ");
            _point++;
        }
    }

    private List<string> FormatCompletionDisplay(List<string> matches)
    {
        var limit = _editor.Variables.CompletionPrefixDisplayLength;
        if (limit <= 0 || matches.Count == 0)
        {
            return matches;
        }

        var fileNames = _editor.CompletionHandler is null;
        var parts = new List<string>(matches.Count);
        var starts = new List<int>(matches.Count);
        foreach (var match in matches)
        {
            var start = 0;
            if (fileNames)
            {
                // FR-11.6: file-name prefixes are counted from the last separator.
                var slash = Math.Max(match.LastIndexOf('/'), match.LastIndexOf('\\'));
                start = slash + 1;
            }

            starts.Add(start);
            parts.Add(match[start..]);
        }

        var common = CommonPrefix(parts);
        if (common.Length <= limit || common.Length <= 3)
        {
            return matches;
        }

        var displayed = new List<string>(matches.Count);
        for (var i = 0; i < matches.Count; i++)
        {
            var match = matches[i];
            var part = parts[i];
            if (part == common)
            {
                displayed.Add(match);
                continue;
            }

            var marker = common.Length < part.Length && part[common.Length] == '.' ? "___" : "...";
            displayed.Add(match[..starts[i]] + marker + part[common.Length..]);
        }

        return displayed;
    }

    private static string CommonPrefix(IReadOnlyList<string> matches)
    {
        var prefix = matches[0];
        foreach (var match in matches)
        {
            var i = 0;
            while (i < prefix.Length && i < match.Length && prefix[i] == match[i])
            {
                i++;
            }

            prefix = prefix[..i];
        }

        return prefix;
    }

    private void ListMatches(List<string> matches)
    {
        if (matches.Count >= _editor.Variables.CompletionQueryItems)
        {
            _terminal.Write($"\nDisplay all {matches.Count} possibilities? (y or n)");
            var stroke = ReadStroke();
            if (stroke.Character is not ('y' or 'Y' or ' '))
            {
                return;
            }
        }

        _terminal.Write("\n");
        var displayed = FormatCompletionDisplay(matches);
        var width = _editor.Variables.CompletionDisplayWidth;
        if (width <= 0 || width > _terminal.Width)
        {
            width = _terminal.Width;
        }

        if (_editor.Variables.CompletionDisplayWidth == 0)
        {
            foreach (var match in displayed)
            {
                _terminal.Write(match + "\n");
            }
        }
        else
        {
            var colWidth = displayed.Max(m => m.Length) + 2;
            var cols = Math.Max(1, width / Math.Max(colWidth, 1));
            var rows = (matches.Count + cols - 1) / cols;
            if (_editor.Variables.PrintCompletionsHorizontally)
            {
                for (var i = 0; i < displayed.Count; i++)
                {
                    _terminal.Write(displayed[i].PadRight(colWidth));
                    if ((i + 1) % cols == 0)
                    {
                        _terminal.Write("\n");
                    }
                }

                if (displayed.Count % cols != 0)
                {
                    _terminal.Write("\n");
                }
            }
            else
            {
                for (var r = 0; r < rows; r++)
                {
                    for (var c = 0; c < cols; c++)
                    {
                        var i = c * rows + r;
                        if (i < displayed.Count)
                        {
                            _terminal.Write(displayed[i].PadRight(colWidth));
                        }
                    }

                    _terminal.Write("\n");
                    if (_editor.Variables.PageCompletions && r + 1 < rows && (r + 1) % Math.Max(_terminal.Height - 1, 1) == 0)
                    {
                        _terminal.Write("--More--");
                        var key = ReadStroke();
                        if (key.Character != ' ')
                        {
                            break;
                        }
                    }
                }
            }
        }

        _originLeft = 0;
        _originTop = _terminal.CursorTop;
        WritePrompt();
        Redisplay();
    }

    private void InsertCompletions()
    {
        var (start, end) = CompletionWord();
        var matches = GetMatches(start, end);
        if (matches.Count == 0)
        {
            Bell();
            return;
        }

        ReplaceWord(start, end, string.Join(' ', matches), addSpace: false);
    }

    private void MenuComplete(bool forward)
    {
        var (start, end) = CompletionWord();
        if (_menuMatches is null || _lastCommand is not ("menu-complete" or "menu-complete-backward"))
        {
            _menuMatches = GetMatches(start, end);
            _menuOriginal = _line[start..end];
            _menuStart = start;
            _menuIndex = -1;
            if (_editor.Variables.MenuCompleteDisplayPrefix && _menuMatches.Count > 0)
            {
                var prefix = CommonPrefix(_menuMatches);
                ReplaceWord(start, end, prefix, false);
                end = start + prefix.Length;
            }
        }

        if (_menuMatches.Count == 0)
        {
            Bell();
            return;
        }

        _menuIndex += forward ? 1 : -1;
        if (_menuIndex >= _menuMatches.Count || _menuIndex < -1)
        {
            Bell();
            ReplaceWord(_menuStart, _point, _menuOriginal, false);
            _menuMatches = null;
            return;
        }

        if (_menuIndex == -1)
        {
            ReplaceWord(_menuStart, _point, _menuOriginal, false);
            return;
        }

        ReplaceWord(_menuStart, _point, _menuMatches[_menuIndex], false);
    }

    private void EndMacro()
    {
        _recording = false;
        // Drop the keys that ended the macro: C-x )
        if (_recordedMacro.Count >= 2)
        {
            _recordedMacro.RemoveAt(_recordedMacro.Count - 1);
            _recordedMacro.RemoveAt(_recordedMacro.Count - 1);
        }

        _macros.Clear();
        _macros.AddRange(_recordedMacro);
    }

    private void CallMacro(int repeat)
    {
        if (_macros.Count == 0)
        {
            Bell();
            return;
        }

        for (var r = 0; r < repeat; r++)
        {
            foreach (var stroke in _macros)
            {
                Dispatch(KeyToken.FromStroke(stroke), stroke);
                if (_accept || _eof)
                {
                    return;
                }
            }
        }
    }

    private void PrintMacro()
    {
        _terminal.Write("\n");
        _terminal.Write(FormatMacro(_macros));
        _terminal.Write("\n");
        _originTop = _terminal.CursorTop;
        WritePrompt();
    }

    private static string FormatMacro(List<KeyStroke> macros)
    {
        var builder = new StringBuilder();
        foreach (var stroke in macros)
        {
            AppendMacroKey(builder, stroke);
        }

        return builder.ToString();
    }

    private static void AppendMacroKey(StringBuilder builder, KeyStroke stroke)
    {
        var meta = stroke.Modifiers.HasFlag(ConsoleModifiers.Alt);
        var control = stroke.Modifiers.HasFlag(ConsoleModifiers.Control);
        if (meta)
        {
            builder.Append("\\M-");
        }

        if (stroke.Key == ConsoleKey.Escape || stroke.Character == '\u001b')
        {
            builder.Append("\\e");
            return;
        }

        if (stroke.Character == '\u007f' || stroke.Key == ConsoleKey.Delete)
        {
            builder.Append("\\C-?");
            return;
        }

        if (control || (stroke.Character != '\0' && stroke.Character < 32))
        {
            var letter = stroke.Character;
            if (letter is >= '\u0001' and <= '\u001a')
            {
                letter = (char)(letter + 96);
            }
            else if (letter == '\0')
            {
                letter = '@';
            }
            else if (stroke.Key is >= ConsoleKey.A and <= ConsoleKey.Z)
            {
                letter = (char)('a' + (stroke.Key - ConsoleKey.A));
            }

            builder.Append("\\C-");
            builder.Append(char.ToLowerInvariant(letter));
            return;
        }

        if (stroke.Character is '\\' or '"')
        {
            builder.Append('\\');
        }

        if (stroke.Character != '\0')
        {
            builder.Append(stroke.Character);
        }
    }

    private void PushUndo()
    {
        _undo.Add(new UndoState(_line, _point, _mark));
        _redo.Clear();
    }

    private void Undo()
    {
        if (_undo.Count == 0)
        {
            Bell();
            return;
        }

        _redo.Add(new UndoState(_line, _point, _mark));
        var state = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _line = state.Line;
        _point = state.Point;
        _mark = state.Mark;
    }

    private void RevertLine()
    {
        if (_undo.Count == 0)
        {
            Bell();
            return;
        }

        var before = _line;
        string? lastNonEmpty = null;
        foreach (var state in _undo)
        {
            if (state.Line.Length > 0)
            {
                lastNonEmpty = state.Line;
            }
        }

        while (_undo.Count > 0)
        {
            Undo();
        }

        _line = _startLine;
        _point = _line.Length;
        if (_line.Length == 0 && before.Length == 0 && lastNonEmpty is not null)
        {
            // T-36: after a kill that emptied a newly typed line, revert restores that typed text.
            _line = lastNonEmpty;
            _point = _line.Length;
        }
    }

    private void ClearScreen(bool justRedisplay)
    {
        if (!justRedisplay)
        {
            _terminal.ClearScreen();
            _originLeft = 0;
            _originTop = 0;
            WritePrompt();
        }

        Redisplay();
    }

    private void TildeExpand()
    {
        var (start, end) = CurrentWordBounds();
        var word = _line[start..end];
        var expanded = ExpandTildeText(word);
        if (expanded != word)
        {
            PushUndo();
            _line = _line[..start] + expanded + _line[end..];
            _point = start + expanded.Length;
        }
    }

    private (int Start, int End) CurrentWordBounds()
    {
        var start = _point;
        while (start > 0)
        {
            var prev = TextUtil.PreviousElementIndex(_line, start);
            if (TextUtil.IsWhiteSpaceElement(_line[prev..start]))
            {
                break;
            }

            start = prev;
        }

        var end = _point;
        while (end < _line.Length)
        {
            var next = TextUtil.NextElementIndex(_line, end);
            if (TextUtil.IsWhiteSpaceElement(_line[end..next]))
            {
                break;
            }

            end = next;
        }

        return (start, end);
    }

    private static string ExpandTildeText(string word)
    {
        if (!word.StartsWith('~'))
        {
            return word;
        }

        var slash = word.IndexOfAny(['/', '\\']);
        var user = slash < 0 ? word[1..] : word[1..slash];
        var rest = slash < 0 ? "" : word[slash..];
        if (user.Length == 0)
        {
            return InitFileReader.HomeDirectory() + rest;
        }

        var home = Path.Combine(Path.GetDirectoryName(InitFileReader.HomeDirectory()) ?? "/home", user);
        if (Directory.Exists(home))
        {
            return home + rest;
        }

        return word;
    }

    private void InsertComment()
    {
        var begin = _editor.Variables.CommentBegin;
        PushUndo();
        if (_argPresent)
        {
            if (_line.StartsWith(begin, StringComparison.Ordinal))
            {
                _line = _line[begin.Length..];
                _point = Math.Max(0, _point - begin.Length);
            }
            else
            {
                _line = begin + _line;
                _point += begin.Length;
            }
        }
        else
        {
            _line = begin + _line;
            _point += begin.Length;
        }

        AcceptLine();
    }

    private void DumpVariables(bool inputrc)
    {
        _terminal.Write("\n");
        foreach (var name in _editor.Variables.SupportedNames)
        {
            var value = _editor.Variables.Get(name) ?? "";
            if (inputrc)
            {
                _terminal.Write($"set {name} {value}\n");
            }
            else
            {
                _terminal.Write($"{name} is set to `{value}'\n");
            }
        }

        _originTop = _terminal.CursorTop;
        WritePrompt();
    }

    private void ExecuteNamed(int count)
    {
        var name = ReadPromptString(":");
        if (name is null || !CommandNames.IsBindable(name))
        {
            Bell();
            RestoreMainPrompt();
            return;
        }

        RestoreMainPrompt();
        _argPresent = count != 1 || _argPresent;
        ExecuteCommand(CommandNames.Canonical(name), default);
    }

    private void EnterViCommand()
    {
        if (_viCapturingInsert && !_replayingViChange)
        {
            _lastViCommand ??= "vi-insertion-mode";
            _lastViInsertKeys.Clear();
            _lastViInsertKeys.AddRange(_viInsertKeys);
            _lastViHasInsert = true;
            _viCapturingInsert = false;
            _viInsertKeys.Clear();
        }

        if (!_clearedUndoOnCommand)
        {
            _undo.Clear();
            _clearedUndoOnCommand = true;
        }

        _viCommand = true;
        _viReplace = false;
        if (_point > 0)
        {
            _point = TextUtil.PreviousElementIndex(_line, _point);
        }

        ClampPoint();
    }

    private void ViWordMotion(int repeat, bool big, bool end, bool backward)
    {
        for (var i = 0; i < repeat; i++)
        {
            if (backward)
            {
                _point = ViPrevWord(_point, big);
            }
            else if (end)
            {
                _point = ViEndWord(_point, big);
            }
            else
            {
                _point = ViNextWord(_point, big);
            }
        }
    }

    private bool ViWordChar(int index, bool big)
    {
        if (index < 0 || index >= _line.Length)
        {
            return false;
        }

        var next = TextUtil.NextElementIndex(_line, index);
        var el = _line[index..next];
        return big ? !TextUtil.IsWhiteSpaceElement(el) : TextUtil.IsWordChar(el);
    }

    private int ViNextWord(int point, bool big)
    {
        var i = point;
        if (i < _line.Length && ViWordChar(i, big))
        {
            while (i < _line.Length && ViWordChar(i, big))
            {
                i = TextUtil.NextElementIndex(_line, i);
            }
        }

        while (i < _line.Length && !ViWordChar(i, big))
        {
            i = TextUtil.NextElementIndex(_line, i);
        }

        return i < _line.Length ? i : ViLimitEnd();
    }

    private int ViPrevWord(int point, bool big)
    {
        var i = point;
        if (i > 0)
        {
            i = TextUtil.PreviousElementIndex(_line, i);
        }

        while (i > 0 && !ViWordChar(i, big))
        {
            i = TextUtil.PreviousElementIndex(_line, i);
        }

        while (i > 0)
        {
            var prev = TextUtil.PreviousElementIndex(_line, i);
            if (!ViWordChar(prev, big))
            {
                break;
            }

            i = prev;
        }

        return i;
    }

    private int ViEndWord(int point, bool big)
    {
        var i = point;
        if (i < _line.Length)
        {
            var next = TextUtil.NextElementIndex(_line, i);
            if (next < _line.Length)
            {
                i = next;
            }
        }

        while (i < _line.Length && !ViWordChar(i, big))
        {
            i = TextUtil.NextElementIndex(_line, i);
        }

        while (i < _line.Length)
        {
            var next = TextUtil.NextElementIndex(_line, i);
            if (next >= _line.Length || !ViWordChar(next, big))
            {
                break;
            }

            i = next;
        }

        return i;
    }

    private void ViFirstPrint()
    {
        var i = 0;
        while (i < _line.Length)
        {
            var next = TextUtil.NextElementIndex(_line, i);
            if (!TextUtil.IsWhiteSpaceElement(_line[i..next]))
            {
                _point = i;
                return;
            }

            i = next;
        }

        _point = 0;
    }

    private void ViColumn(int count)
    {
        var target = Math.Max(count, 1);
        var i = 0;
        var col = 1;
        while (i < _line.Length && col < target)
        {
            i = TextUtil.NextElementIndex(_line, i);
            col++;
        }

        _point = i < _line.Length ? i : ViLimitEnd();
    }

    private void ViCharSearch(KeyStroke stroke, int repeat)
    {
        var cmd = stroke.Character.ToString();
        char ch;
        if (cmd is ";" or ",")
        {
            ch = _lastFindChar;
            cmd = _lastFindCommand;
            if (cmd == ",")
            {
                cmd = _lastFindCommand switch
                {
                    "f" => "F",
                    "F" => "f",
                    "t" => "T",
                    "T" => "t",
                    _ => "f",
                };
            }
        }
        else
        {
            var next = ReadStroke();
            ch = next.Character;
            _lastFindChar = ch;
            _lastFindCommand = cmd;
        }

        var found = FindChar(ch, cmd, repeat);
        if (found >= 0)
        {
            _point = found;
        }
        else
        {
            Bell();
        }
    }

    private int FindChar(char ch, string cmd, int repeat)
    {
        var forward = cmd is "f" or "t";
        var till = cmd is "t" or "T";
        var i = _point;
        var found = 0;
        while (found < repeat)
        {
            if (forward)
            {
                if (i >= _line.Length)
                {
                    return -1;
                }

                i = TextUtil.NextElementIndex(_line, i);
                while (i < _line.Length && _line[i] != ch)
                {
                    i = TextUtil.NextElementIndex(_line, i);
                }

                if (i >= _line.Length || _line[i] != ch)
                {
                    return -1;
                }
            }
            else
            {
                if (i <= 0)
                {
                    return -1;
                }

                i = TextUtil.PreviousElementIndex(_line, i);
                while (i > 0 && _line[i] != ch)
                {
                    i = TextUtil.PreviousElementIndex(_line, i);
                }

                if (_line[i] != ch)
                {
                    return -1;
                }
            }

            found++;
        }

        if (till)
        {
            i = forward ? TextUtil.PreviousElementIndex(_line, i) : TextUtil.NextElementIndex(_line, i);
        }

        return i;
    }

    private void ViMatch()
    {
        if (_point >= _line.Length)
        {
            Bell();
            return;
        }

        var c = _line[_point];
        var pairs = new Dictionary<char, char> { ['('] = ')', [')'] = '(', ['['] = ']', [']'] = '[', ['{'] = '}', ['}'] = '{' };
        if (!pairs.TryGetValue(c, out var other))
        {
            Bell();
            return;
        }

        var dir = c is '(' or '[' or '{' ? 1 : -1;
        var depth = 0;
        var i = _point;
        while (i >= 0 && i < _line.Length)
        {
            if (_line[i] == c)
            {
                depth++;
            }
            else if (_line[i] == other)
            {
                depth--;
                if (depth == 0)
                {
                    _point = i;
                    return;
                }
            }

            i += dir;
        }

        Bell();
    }

    private void ViDeleteChar(int repeat)
    {
        if (_line.Length == 0)
        {
            Bell();
            return;
        }

        PushUndo();
        var start = _point;
        var end = _point;
        for (var i = 0; i < repeat && end < _line.Length; i++)
        {
            end = TextUtil.NextElementIndex(_line, end);
        }

        var text = _line[start..end];
        _line = _line.Remove(start, end - start);
        AddKill(text, false);
        ClampPoint();
    }

    private void ViOperator(KeyStroke stroke, int repeat, bool change, bool yank)
    {
        _viOperatorAborted = false;
        _viCombinedCount = Math.Max(repeat, 1);
        var op = stroke.Character;
        if (op is 'D' or 'C' or 'Y')
        {
            // FR-15: D, C and Y operate to the end of the line and do not read a motion.
            ApplyViOperatorToEol(change, yank);
            _lastViHasMotion = false;
            return;
        }

        var motionStroke = ReadViOperatorMotion(out var motionCount);
        if (motionCount > 0)
        {
            _viCombinedCount = Math.Max(repeat, 1) * motionCount;
        }

        if (motionCount == 0 && motionStroke.Character == op)
        {
            _lastViMotion = motionStroke;
            _lastViHasMotion = true;
            if (yank)
            {
                CopyRange(0, _line.Length);
            }
            else
            {
                KillRange(0, _line.Length, true);
                if (change)
                {
                    _viCommand = false;
                }
            }

            return;
        }

        if (IsViEolOperatorMotion(op, motionStroke))
        {
            // dD, cC and yY are the same as d$, c$ and y$.
            motionStroke = new KeyStroke('$', ConsoleKey.None, 0);
        }
        else if (!IsViOperatorMotion(motionStroke))
        {
            // '.' and other non-motions must not run as the operator target.
            _viOperatorAborted = true;
            _lastViHasMotion = false;
            Bell();
            return;
        }

        _lastViMotion = motionStroke;
        _lastViHasMotion = true;
        var startPoint = _point;
        var before = _line;
        var combined = _viCombinedCount;
        if (change && motionStroke.Character is 'w' or 'W')
        {
            ApplyViChangeWord(startPoint, combined, motionStroke.Character == 'W');
            return;
        }

        ExecuteCommandForMotion(motionStroke, combined);
        if (_line != before)
        {
            _line = before;
        }

        var endPoint = _point;
        _point = startPoint;
        if (endPoint == startPoint)
        {
            if (change && motionStroke.Character is 'f' or 'F')
            {
                _viOperatorAborted = true;
                return;
            }

            _viOperatorAborted = true;
            Bell();
            return;
        }

        var start = Math.Min(startPoint, endPoint);
        var end = Math.Max(startPoint, endPoint);
        if (motionStroke.Character is 'f' or 't' or 'e' or 'E' or '$' or '%')
        {
            end = TextUtil.NextElementIndex(_line, Math.Max(startPoint, endPoint) == _line.Length ? TextUtil.PreviousElementIndex(_line, _line.Length) : Math.Max(startPoint, endPoint));
            if (Math.Max(startPoint, endPoint) < _line.Length)
            {
                end = TextUtil.NextElementIndex(_line, Math.Max(startPoint, endPoint));
            }
        }
        else if (motionStroke.Character is 'w' or 'W' && IsViLastWordMotion(endPoint))
        {
            // w on the last word has no following word, so the operator covers the rest of the line.
            end = _line.Length;
        }

        if (yank)
        {
            CopyRange(start, end);
            _point = start;
            return;
        }

        KillRange(start, end, endPoint >= startPoint);
        if (change)
        {
            _viCommand = false;
        }
    }

    private KeyStroke ReadViOperatorMotion(out int motionCount)
    {
        motionCount = 0;
        var stroke = ReadStroke();
        if (stroke.Character is < '1' or > '9')
        {
            return stroke;
        }

        motionCount = stroke.Character - '0';
        while (true)
        {
            var next = ReadStroke();
            if (next.Character is >= '0' and <= '9')
            {
                motionCount = (motionCount * 10) + (next.Character - '0');
                continue;
            }

            return next;
        }
    }

    private void ApplyViChangeWord(int startPoint, int count, bool big)
    {
        var end = ViChangeWordEnd(startPoint, count, big);
        if (end <= startPoint)
        {
            _viOperatorAborted = true;
            Bell();
            return;
        }

        KillRange(startPoint, end, forward: true);
        _viCommand = false;
    }

    private int ViChangeWordEnd(int point, int count, bool big)
    {
        if (point >= _line.Length)
        {
            return point;
        }

        count = Math.Max(count, 1);
        if (ViIsWhiteSpaceAt(point))
        {
            if (count <= 1)
            {
                return ViWordFollowsWhitespace(point, big)
                    ? TextUtil.NextElementIndex(_line, point)
                    : _line.Length;
            }

            var afterSpace = point;
            while (afterSpace < _line.Length && ViIsWhiteSpaceAt(afterSpace))
            {
                afterSpace = TextUtil.NextElementIndex(_line, afterSpace);
            }

            if (afterSpace >= _line.Length)
            {
                return _line.Length;
            }

            // The white space at point is the first step of a count greater than 1.
            return ViEndOfWordCount(afterSpace, count - 1, big);
        }

        return ViEndOfWordCount(point, count, big);
    }

    private int ViEndOfWordCount(int point, int count, bool big)
    {
        var i = point;
        for (var n = 0; n < count; n++)
        {
            if (i >= _line.Length)
            {
                return _line.Length;
            }

            if (!ViWordChar(i, big))
            {
                while (i < _line.Length && !ViWordChar(i, big))
                {
                    i = TextUtil.NextElementIndex(_line, i);
                }

                if (i >= _line.Length)
                {
                    return _line.Length;
                }
            }

            while (i < _line.Length && ViWordChar(i, big))
            {
                i = TextUtil.NextElementIndex(_line, i);
            }

            if (n + 1 < count)
            {
                while (i < _line.Length && !ViWordChar(i, big))
                {
                    i = TextUtil.NextElementIndex(_line, i);
                }
            }
        }

        return i;
    }

    private bool ViIsWhiteSpaceAt(int index)
    {
        if (index < 0 || index >= _line.Length)
        {
            return false;
        }

        var next = TextUtil.NextElementIndex(_line, index);
        return TextUtil.IsWhiteSpaceElement(_line[index..next]);
    }

    private bool ViWordFollowsWhitespace(int point, bool big)
    {
        var i = point;
        while (i < _line.Length && ViIsWhiteSpaceAt(i))
        {
            i = TextUtil.NextElementIndex(_line, i);
        }

        return i < _line.Length && ViWordChar(i, big);
    }

    private void ApplyViOperatorToEol(bool change, bool yank)
    {
        if (_point >= _line.Length)
        {
            _viOperatorAborted = true;
            Bell();
            return;
        }

        if (yank)
        {
            CopyRange(_point, _line.Length);
            return;
        }

        KillRange(_point, _line.Length, forward: true);
        if (change)
        {
            _viCommand = false;
        }
    }

    private static bool IsViEolOperatorMotion(char op, KeyStroke motion)
    {
        return (op == 'd' && motion.Character == 'D')
            || (op == 'c' && motion.Character == 'C')
            || (op == 'y' && motion.Character == 'Y');
    }

    private bool IsViOperatorMotion(KeyStroke stroke)
    {
        if (stroke.Character == '.')
        {
            return false;
        }

        var token = KeyToken.FromStroke(stroke);
        var map = _editor.Keymaps["vi-command"];
        if (!map.Root.Children.TryGetValue(token, out var node) || node.Binding?.Command is not string command)
        {
            return false;
        }

        return command is "backward-char" or "forward-char" or "beginning-of-line" or "end-of-line"
            or "vi-next-word" or "vi-prev-word" or "vi-end-word" or "vi-forward-word" or "vi-backward-word"
            or "vi-forward-bigword" or "vi-backward-bigword" or "vi-end-bigword"
            or "vi-first-print" or "vi-back-to-indent" or "vi-char-search" or "vi-match" or "vi-column";
    }

    private bool IsViLastWordMotion(int endPoint)
    {
        if (_line.Length == 0)
        {
            return false;
        }

        var last = TextUtil.PreviousElementIndex(_line, _line.Length);
        return endPoint >= last;
    }

    private void ExecuteCommandForMotion(KeyStroke stroke, int repeat)
    {
        var token = KeyToken.FromStroke(stroke);
        var map = _editor.Keymaps["vi-command"];
        if (map.Root.Children.TryGetValue(token, out var node) && node.Binding?.Command is string command
            && IsViOperatorMotion(stroke))
        {
            var savedArg = _arg;
            var savedPresent = _argPresent;
            _arg = repeat;
            _argPresent = repeat != 1;
            ExecuteCommand(command, stroke);
            _arg = savedArg;
            _argPresent = savedPresent;
        }
    }

    private void ViChangeChar(int repeat)
    {
        var stroke = ReadStroke();
        _lastViExtra = stroke;
        _lastViHasExtra = true;
        if (_point >= _line.Length)
        {
            Bell();
            return;
        }

        PushUndo();
        for (var i = 0; i < repeat && _point < _line.Length; i++)
        {
            var next = TextUtil.NextElementIndex(_line, _point);
            _line = _line[.._point] + stroke.Character + _line[next..];
            _point += 1;
        }

        ClampPoint();
    }

    private void ViChangeCase(int repeat)
    {
        PushUndo();
        for (var i = 0; i < repeat && _point < _line.Length; i++)
        {
            var next = TextUtil.NextElementIndex(_line, _point);
            var el = _line[_point..next];
            var changed = el == el.ToUpperInvariant() ? el.ToLowerInvariant() : el.ToUpperInvariant();
            _line = _line[.._point] + changed + _line[next..];
            _point += changed.Length;
        }

        ClampPoint();
    }

    private void ViYankArg(int count)
    {
        var words = PreviousHistoryWords();
        if (words.Count == 0)
        {
            Bell();
            return;
        }

        var index = _argPresent ? count - 1 : words.Count - 1;
        if (!_argPresent)
        {
            index = words.Count - 1;
        }

        if (index < 0 || index >= words.Count)
        {
            Bell();
            return;
        }

        if (_point < _line.Length)
        {
            _point = TextUtil.NextElementIndex(_line, _point);
        }

        _viCommand = false;
        InsertText(" " + words[index], true);
    }

    private void ViPut(bool before, int repeat)
    {
        if (_killRing.Count == 0)
        {
            Bell();
            return;
        }

        var text = string.Concat(Enumerable.Repeat(_killRing[^1], repeat));
        PushUndo();
        if (!before && _point < _line.Length)
        {
            _point = TextUtil.NextElementIndex(_line, _point);
        }

        _line = _line.Insert(_point, text);
        _point += text.Length;
        ClampPoint();
    }

    private void RememberViChange(string command, KeyStroke stroke, int repeat)
    {
        if (_viOperatorAborted)
        {
            _viOperatorAborted = false;
            return;
        }

        if (command == "vi-redo" || stroke.Character == '.')
        {
            return;
        }

        if (!IsViChangeCommand(command))
        {
            return;
        }

        // Keys typed during an insert session belong to that session, not a new change.
        if (_viCapturingInsert && !_viCommand
            && command is not ("vi-insertion-mode" or "vi-append-mode" or "vi-insert-beg" or "vi-append-eol"
                or "vi-replace" or "vi-change-to" or "vi-subst" or "vi-yank-arg" or "vi-tilde-expand"))
        {
            return;
        }

        _lastViCommand = command;
        _lastViStroke = stroke;
        _lastViCount = repeat;
        if (command is not ("vi-delete-to" or "vi-change-to" or "vi-yank-to"))
        {
            _lastViHasMotion = false;
        }

        if (command != "vi-change-char")
        {
            _lastViHasExtra = false;
        }

        if (command is "vi-insertion-mode" or "vi-append-mode" or "vi-insert-beg" or "vi-append-eol"
            or "vi-replace" or "vi-change-to" or "vi-subst" or "vi-yank-arg" or "vi-tilde-expand")
        {
            _viCapturingInsert = !_viCommand;
            if (_viCapturingInsert)
            {
                _viInsertKeys.Clear();
            }

            _lastViHasInsert = _viCapturingInsert;
            if (!_viCapturingInsert)
            {
                _lastViInsertKeys.Clear();
            }
        }
        else
        {
            _lastViHasInsert = false;
            _lastViInsertKeys.Clear();
        }
    }

    private static bool IsViChangeCommand(string command)
    {
        return command is "vi-delete" or "vi-rubout" or "vi-delete-to" or "vi-change-to" or "vi-subst"
            or "vi-change-char" or "vi-replace" or "vi-change-case" or "vi-yank-arg" or "vi-put"
            or "vi-yank-pop" or "yank" or "vi-insertion-mode" or "vi-append-mode" or "vi-insert-beg"
            or "vi-append-eol" or "vi-unix-word-rubout" or "vi-tilde-expand" or "insert-comment"
            or "backward-delete-char" or "delete-char" or "unix-word-rubout" or "unix-line-discard"
            or "transpose-chars" or "kill-line" or "quoted-insert" or "complete" or "vi-complete";
    }

    private void ViRedo(int count, bool countPresent)
    {
        if (_lastViCommand is null || _lastViCommand == "vi-redo")
        {
            Bell();
            return;
        }

        // FR-15.1: a count on '.' replaces the original change count.
        var changeCount = countPresent ? Math.Max(count, 1) : _lastViCount;
        if (countPresent)
        {
            // T-60: a later '.' without a count continues with the count used by the previous '.'.
            _lastViCount = changeCount;
        }
        _replayingViChange = true;
        try
        {
            ReplayLastViChange(changeCount);
        }
        finally
        {
            _replayingViChange = false;
        }
    }

    private void ReplayLastViChange(int changeCount)
    {
        if (_lastViHasMotion)
        {
            if (_lastViMotion.Character == '.')
            {
                Bell();
                return;
            }

            _pendingKeys.Enqueue(_lastViMotion);
            if (_lastViMotion.Character is 'f' or 'F' or 't' or 'T')
            {
                _pendingKeys.Enqueue(new KeyStroke(_lastFindChar, ConsoleKey.None, 0));
            }
        }

        if (_lastViHasExtra)
        {
            _pendingKeys.Enqueue(_lastViExtra);
        }

        var savedPresent = _argPresent;
        var savedArg = _arg;
        _argPresent = changeCount != 1;
        _arg = changeCount;
        ExecuteCommand(_lastViCommand!, _lastViStroke);
        _argPresent = savedPresent;
        _arg = savedArg;

        if (_lastViHasInsert)
        {
            foreach (var insertStroke in _lastViInsertKeys)
            {
                Dispatch(KeyToken.FromStroke(insertStroke), insertStroke);
            }

            if (!_viCommand)
            {
                var esc = new KeyStroke('\u001b', ConsoleKey.Escape, 0);
                Dispatch(KeyToken.FromStroke(esc), esc);
            }
        }
    }

    private void ViSearch(bool reverse)
    {
        NonIncrementalSearch(reverse);
    }

    private void ViSearchAgain(bool opposite)
    {
        var reverse = opposite ? !_lastSearchReverse : _lastSearchReverse;
        if (_lastSearch.Length == 0)
        {
            Bell();
            return;
        }

        SaveTypedIfNeeded();
        var start = _historyIndex < 0 ? (reverse ? _editor.History.Count - 1 : 0) : (reverse ? _historyIndex - 1 : _historyIndex + 1);
        var idx = -1;
        if (reverse)
        {
            for (var i = start; i >= 0; i--)
            {
                if (Matches(_editor.History.Entries[i], _lastSearch, false, true))
                {
                    idx = i;
                    break;
                }
            }
        }
        else
        {
            for (var i = Math.Max(start, 0); i < _editor.History.Count; i++)
            {
                if (Matches(_editor.History.Entries[i], _lastSearch, false, true))
                {
                    idx = i;
                    break;
                }
            }
        }

        if (idx < 0)
        {
            Bell();
            return;
        }

        LoadHistoryEntry(idx);
    }

    private void ViSetMark()
    {
        var stroke = ReadStroke();
        if (stroke.Character is >= 'a' and <= 'z')
        {
            _viMarks[stroke.Character] = _point;
        }
    }

    private void ViGotoMark()
    {
        var stroke = ReadStroke();
        if (stroke.Character == '`')
        {
            return;
        }

        if (_viMarks.TryGetValue(stroke.Character, out var pos))
        {
            _viMarks['`'] = _point;
            _point = Math.Clamp(pos, 0, _line.Length);
            ClampPoint();
        }
        else
        {
            Bell();
        }
    }

    private void ScreenLine(int delta)
    {
        var width = Math.Max(_terminal.Width, 1);
        var prefix = TextUtil.DisplayWidth(PromptPrefix() + LastPromptLine());
        var pos = prefix + DisplayWidthBefore(_point);
        var target = pos + (delta * width);
        if (target < prefix)
        {
            _point = 0;
            return;
        }

        var i = 0;
        var w = prefix;
        while (i < _line.Length && w < target)
        {
            var next = TextUtil.NextElementIndex(_line, i);
            w += TextUtil.ElementWidth(_line[i..next]);
            i = next;
        }

        _point = i;
        ClampPoint();
    }

    private void BlinkMatch(char close)
    {
        var open = close switch { ')' => '(', ']' => '[', _ => '{' };
        var depth = 0;
        for (var i = _point - 1; i >= 0; i--)
        {
            if (_line[i] == close)
            {
                depth++;
            }
            else if (_line[i] == open)
            {
                if (depth == 0)
                {
                    var saved = _point;
                    _point = i;
                    Redisplay();
                    Thread.Sleep(100);
                    _point = saved;
                    return;
                }

                depth--;
            }
        }
    }

    private void Bell()
    {
        if (_editor.Variables.BellStyle.Equals("audible", StringComparison.OrdinalIgnoreCase))
        {
            _terminal.Beep();
        }
    }

    private readonly record struct UndoState(string Line, int Point, int Mark);

    private enum WordCase
    {
        Upper,
        Lower,
        Capitalize,
    }
    #endregion
}
