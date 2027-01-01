namespace NetReadLine;

internal sealed class InitFileReader
{
    public InitFileReader(
        EditorVariables variables,
        Dictionary<string, Keymap> keymaps,
        History history,
        Action<EditingMode> setMode,
        Func<string?> applicationName,
        Func<string> terminalName)
    {
        _variables = variables;
        _keymaps = keymaps;
        _history = history;
        _setMode = setMode;
        _applicationName = applicationName;
        _terminalName = terminalName;
    }

    public void ReadFile(string path, int depth)
    {
        if (depth > 16)
        {
            return;
        }

        string[] lines;
        try
        {
            if (!File.Exists(path))
            {
                return;
            }

            lines = File.ReadAllLines(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        var frames = new Stack<IfFrame>();
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (StartsWithDirective(line, "$if"))
            {
                var parentActive = IsActive(frames);
                var condition = line.Length > 3 ? line[3..].Trim() : "";
                var pass = parentActive && EvaluateIf(condition);
                frames.Push(new IfFrame(parentActive, pass, false));
                continue;
            }

            if (StartsWithDirective(line, "$else"))
            {
                if (frames.Count > 0)
                {
                    var frame = frames.Pop();
                    var takeElse = frame.ParentActive && !frame.ConditionTrue && !frame.SeenElse;
                    frames.Push(new IfFrame(frame.ParentActive, takeElse, true));
                }

                continue;
            }

            if (StartsWithDirective(line, "$endif"))
            {
                if (frames.Count > 0)
                {
                    frames.Pop();
                }

                continue;
            }

            if (!IsActive(frames))
            {
                continue;
            }

            if (StartsWithDirective(line, "$include"))
            {
                var file = line.Length > 8 ? line[8..].Trim() : "";
                file = ExpandHome(file);
                try
                {
                    ReadFile(file, depth + 1);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Missing or unreadable includes are ignored.
                }

                continue;
            }

            try
            {
                ParseLine(line);
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException)
            {
                // Unreadable lines are skipped.
            }
        }
    }

    public static string? FindInitFile(string? initFilePath)
    {
        if (!string.IsNullOrEmpty(initFilePath))
        {
            return initFilePath;
        }

        var inputrc = Environment.GetEnvironmentVariable("INPUTRC");
        if (!string.IsNullOrEmpty(inputrc))
        {
            return inputrc;
        }

        var home = HomeDirectory();
        var userFile = Path.Combine(home, ".inputrc");
        if (CanRead(userFile))
        {
            return userFile;
        }

        const string systemFile = "/etc/inputrc";
        if (File.Exists(systemFile) && CanRead(systemFile))
        {
            return systemFile;
        }

        return File.Exists(userFile) ? null : (File.Exists(systemFile) ? systemFile : null);
    }

    public static string HomeDirectory()
    {
        var home = Environment.GetEnvironmentVariable("HOME");
        if (!string.IsNullOrEmpty(home))
        {
            return home;
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    #region private
    private readonly EditorVariables _variables;
    private readonly Dictionary<string, Keymap> _keymaps;
    private readonly History _history;
    private readonly Action<EditingMode> _setMode;
    private readonly Func<string?> _applicationName;
    private readonly Func<string> _terminalName;

    private void ParseLine(string line)
    {
        if (line.StartsWith("set ", StringComparison.OrdinalIgnoreCase) || line.Equals("set", StringComparison.OrdinalIgnoreCase))
        {
            var rest = line.Length > 3 ? line[3..].Trim() : "";
            var space = rest.IndexOfAny([' ', '\t']);
            string name;
            string value;
            if (space < 0)
            {
                name = rest;
                value = "";
            }
            else
            {
                name = rest[..space];
                value = rest[(space + 1)..].Trim();
            }

            _variables.TrySet(name, value, _history, _setMode);
            return;
        }

        string keyPart;
        string rhs;
        if (line[0] is '"' or '\'')
        {
            var quote = line[0];
            var end = FindClosingQuote(line, quote);
            if (end < 0)
            {
                return;
            }

            keyPart = line[..(end + 1)];
            var colon = line.IndexOf(':', end + 1);
            if (colon < 0)
            {
                return;
            }

            rhs = line[(colon + 1)..].Trim();
        }
        else
        {
            var colon = line.IndexOf(':');
            if (colon < 0)
            {
                return;
            }

            keyPart = line[..colon].Trim();
            rhs = line[(colon + 1)..].Trim();
        }

        var sequence = KeyParser.Parse(keyPart);
        var keymap = CurrentKeymap();
        if (rhs.Length >= 2 && rhs[0] is '"' or '\'' && rhs[^1] == rhs[0])
        {
            var macro = KeyParser.ExpandEscapes(rhs[1..^1]);
            CurrentKeymap().Bind(sequence, new KeyBinding(null, macro));
            return;
        }

        if (!CommandNames.IsBindable(rhs))
        {
            return;
        }

        CurrentKeymap().Bind(sequence, new KeyBinding(CommandNames.Canonical(rhs), null));
    }

    private Keymap CurrentKeymap()
    {
        // With no `set keymap`, Readline binds into the keymap selected by editing-mode.
        var name = _variables.KeymapWasSet
            ? _variables.Keymap
            : (_variables.EditingMode.Equals("vi", StringComparison.OrdinalIgnoreCase) ? "vi-insert" : "emacs");
        if (_keymaps.TryGetValue(name, out var map))
        {
            return map;
        }

        return _keymaps["emacs"];
    }

    private bool EvaluateIf(string condition)
    {
        condition = condition.Trim();
        if (condition.StartsWith("mode=", StringComparison.OrdinalIgnoreCase))
        {
            var mode = condition[5..].Trim();
            return _variables.EditingMode.Equals(mode, StringComparison.OrdinalIgnoreCase);
        }

        if (condition.StartsWith("term=", StringComparison.OrdinalIgnoreCase))
        {
            var term = condition[5..].Trim();
            var actual = _terminalName();
            if (actual.Equals(term, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var dash = actual.IndexOf('-');
            var prefix = dash >= 0 ? actual[..dash] : actual;
            return prefix.Equals(term, StringComparison.OrdinalIgnoreCase);
        }

        if (condition.StartsWith("version", StringComparison.OrdinalIgnoreCase))
        {
            return CompareVersion(condition[7..].Trim());
        }

        foreach (var op in new[] { "==", "!=", "=" })
        {
            var idx = condition.IndexOf(op, StringComparison.Ordinal);
            if (idx > 0)
            {
                var left = condition[..idx].Trim();
                var right = condition[(idx + op.Length)..].Trim();
                var current = _variables.Get(left) ?? "";
                var equal = current.Equals(right, StringComparison.OrdinalIgnoreCase);
                return op == "!=" ? !equal : equal;
            }
        }

        var app = _applicationName() ?? "";
        return app.Equals(condition, StringComparison.Ordinal);
    }

    private static bool CompareVersion(string rest)
    {
        const double current = 8.3;
        string op;
        string number;
        if (rest.StartsWith("==", StringComparison.Ordinal) || rest.StartsWith("!=", StringComparison.Ordinal)
            || rest.StartsWith("<=", StringComparison.Ordinal) || rest.StartsWith(">=", StringComparison.Ordinal))
        {
            op = rest[..2];
            number = rest[2..].Trim();
        }
        else if (rest.StartsWith('=') || rest.StartsWith('<') || rest.StartsWith('>'))
        {
            op = rest[..1];
            number = rest[1..].Trim();
        }
        else
        {
            return false;
        }

        if (!double.TryParse(number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        return op switch
        {
            "=" or "==" => Math.Abs(current - value) < 0.0001,
            "!=" => Math.Abs(current - value) >= 0.0001,
            "<" => current < value,
            "<=" => current <= value,
            ">" => current > value,
            ">=" => current >= value,
            _ => false,
        };
    }

    private static bool IsActive(Stack<IfFrame> frames)
    {
        foreach (var frame in frames)
        {
            if (!frame.Executing)
            {
                return false;
            }
        }

        return true;
    }

    private readonly record struct IfFrame(bool ParentActive, bool ConditionTrue, bool SeenElse)
    {
        public bool Executing => ParentActive && ConditionTrue;
    }

    private static bool StartsWithDirective(string line, string directive)
    {
        return line.StartsWith(directive, StringComparison.OrdinalIgnoreCase)
            && (line.Length == directive.Length || char.IsWhiteSpace(line[directive.Length]) || directive is "$else" or "$endif");
    }

    private static int FindClosingQuote(string line, char quote)
    {
        for (var i = 1; i < line.Length; i++)
        {
            if (line[i] == '\\')
            {
                i++;
                continue;
            }

            if (line[i] == quote)
            {
                return i;
            }
        }

        return -1;
    }

    private static string ExpandHome(string path)
    {
        if (path.StartsWith("~/", StringComparison.Ordinal) || path == "~")
        {
            return Path.Combine(HomeDirectory(), path.Length > 2 ? path[2..] : "");
        }

        return path;
    }

    private static bool CanRead(string path)
    {
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
    #endregion
}
