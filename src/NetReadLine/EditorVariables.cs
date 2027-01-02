namespace NetReadLine;

internal sealed class EditorVariables
{
    public EditorVariables()
    {
        ResetToDefaults();
    }

    public string BellStyle { get; set; } = "audible";
    public bool BlinkMatchingParen { get; set; }
    public string CommentBegin { get; set; } = "#";
    public int CompletionDisplayWidth { get; set; } = -1;
    public bool CompletionIgnoreCase { get; set; }
    public bool CompletionMapCase { get; set; }
    public int CompletionPrefixDisplayLength { get; set; }
    public int CompletionQueryItems { get; set; } = 100;
    public bool DisableCompletion { get; set; }
    public string EditingMode { get; set; } = "emacs";
    public string EmacsModeString { get; set; } = "@";
    public bool ExpandTilde { get; set; }
    public bool HistoryPreservePoint { get; set; }
    public int? HistorySize { get; set; }
    public bool HorizontalScrollMode { get; set; }
    public string IsearchTerminators { get; set; } = "\u001b\n";
    public string Keymap { get; set; } = "emacs";
    public int KeyseqTimeout { get; set; } = 500;
    public bool MarkDirectories { get; set; } = true;
    public bool MarkModifiedLines { get; set; }
    public bool MatchHiddenFiles { get; set; } = true;
    public bool MenuCompleteDisplayPrefix { get; set; }
    public bool PageCompletions { get; set; } = true;
    public bool PrintCompletionsHorizontally { get; set; }
    public bool RevertAllAtNewline { get; set; }
    public bool SearchIgnoreCase { get; set; }
    public bool ShowAllIfAmbiguous { get; set; }
    public bool ShowAllIfUnmodified { get; set; }
    public bool ShowModeInPrompt { get; set; }
    public bool SkipCompletedText { get; set; }
    public string ViCmdModeString { get; set; } = "(cmd)";
    public string ViInsModeString { get; set; } = "(ins)";

    /// <summary>Gets a value indicating whether <c>set keymap</c> selected the binding keymap.</summary>
    public bool KeymapWasSet { get; set; }

    public void ResetToDefaults()
    {
        BellStyle = "audible";
        BlinkMatchingParen = false;
        CommentBegin = "#";
        CompletionDisplayWidth = -1;
        CompletionIgnoreCase = false;
        CompletionMapCase = false;
        CompletionPrefixDisplayLength = 0;
        CompletionQueryItems = 100;
        DisableCompletion = false;
        EditingMode = "emacs";
        EmacsModeString = "@";
        ExpandTilde = false;
        HistoryPreservePoint = false;
        HistorySize = null;
        HorizontalScrollMode = false;
        IsearchTerminators = "\u001b\n";
        Keymap = "emacs";
        KeymapWasSet = false;
        KeyseqTimeout = 500;
        MarkDirectories = true;
        MarkModifiedLines = false;
        MatchHiddenFiles = true;
        MenuCompleteDisplayPrefix = false;
        PageCompletions = true;
        PrintCompletionsHorizontally = false;
        RevertAllAtNewline = false;
        SearchIgnoreCase = false;
        ShowAllIfAmbiguous = false;
        ShowAllIfUnmodified = false;
        ShowModeInPrompt = false;
        SkipCompletedText = false;
        ViCmdModeString = "(cmd)";
        ViInsModeString = "(ins)";
    }

    public static bool IsIgnored(string name)
    {
        return Ignored.Contains(name);
    }

    public static bool IsSupported(string name)
    {
        return Supported.Contains(name);
    }

    public bool TrySet(string name, string value, History history, Action<EditingMode> setMode)
    {
        var key = name.Trim().ToLowerInvariant();
        if (Ignored.Contains(key) || !Supported.Contains(key))
        {
            return false;
        }

        switch (key)
        {
            case "bell-style":
                BellStyle = string.IsNullOrEmpty(value) ? "audible" : value.ToLowerInvariant();
                return true;
            case "blink-matching-paren":
                BlinkMatchingParen = IsOn(value);
                return true;
            case "comment-begin":
                CommentBegin = value;
                return true;
            case "completion-display-width":
                CompletionDisplayWidth = ParseInt(value, -1);
                return true;
            case "completion-ignore-case":
                CompletionIgnoreCase = IsOn(value);
                return true;
            case "completion-map-case":
                CompletionMapCase = IsOn(value);
                return true;
            case "completion-prefix-display-length":
                CompletionPrefixDisplayLength = ParseInt(value, 0);
                return true;
            case "completion-query-items":
                CompletionQueryItems = ParseInt(value, 100);
                return true;
            case "disable-completion":
                DisableCompletion = IsOn(value);
                return true;
            case "editing-mode":
                if (value.Equals("vi", StringComparison.OrdinalIgnoreCase))
                {
                    EditingMode = "vi";
                    if (!KeymapWasSet)
                    {
                        Keymap = "vi-insert";
                    }

                    setMode(NetReadLine.EditingMode.Vi);
                }
                else
                {
                    EditingMode = "emacs";
                    if (!KeymapWasSet)
                    {
                        Keymap = "emacs";
                    }

                    setMode(NetReadLine.EditingMode.Emacs);
                }

                return true;
            case "emacs-mode-string":
                EmacsModeString = Unquote(value);
                return true;
            case "expand-tilde":
                ExpandTilde = IsOn(value);
                return true;
            case "history-preserve-point":
                HistoryPreservePoint = IsOn(value);
                return true;
            case "history-size":
                ApplyHistorySize(value, history);
                return true;
            case "horizontal-scroll-mode":
                HorizontalScrollMode = IsOn(value);
                return true;
            case "isearch-terminators":
                IsearchTerminators = KeyParser.ExpandEscapes(Unquote(value));
                return true;
            case "keymap":
                Keymap = NormalizeKeymap(value);
                KeymapWasSet = true;
                return true;
            case "keyseq-timeout":
                KeyseqTimeout = ParseInt(value, 500);
                return true;
            case "mark-directories":
                MarkDirectories = IsOn(value);
                return true;
            case "mark-modified-lines":
                MarkModifiedLines = IsOn(value);
                return true;
            case "match-hidden-files":
                MatchHiddenFiles = IsOn(value);
                return true;
            case "menu-complete-display-prefix":
                MenuCompleteDisplayPrefix = IsOn(value);
                return true;
            case "page-completions":
                PageCompletions = IsOn(value);
                return true;
            case "print-completions-horizontally":
                PrintCompletionsHorizontally = IsOn(value);
                return true;
            case "revert-all-at-newline":
                RevertAllAtNewline = IsOn(value);
                return true;
            case "search-ignore-case":
                SearchIgnoreCase = IsOn(value);
                return true;
            case "show-all-if-ambiguous":
                ShowAllIfAmbiguous = IsOn(value);
                return true;
            case "show-all-if-unmodified":
                ShowAllIfUnmodified = IsOn(value);
                return true;
            case "show-mode-in-prompt":
                ShowModeInPrompt = IsOn(value);
                return true;
            case "skip-completed-text":
                SkipCompletedText = IsOn(value);
                return true;
            case "vi-cmd-mode-string":
                ViCmdModeString = Unquote(value);
                return true;
            case "vi-ins-mode-string":
                ViInsModeString = Unquote(value);
                return true;
            default:
                return false;
        }
    }

    public string? Get(string name)
    {
        var key = name.Trim().ToLowerInvariant();
        if (!Supported.Contains(key))
        {
            return null;
        }

        return key switch
        {
            "bell-style" => BellStyle,
            "blink-matching-paren" => OnOff(BlinkMatchingParen),
            "comment-begin" => CommentBegin,
            "completion-display-width" => CompletionDisplayWidth.ToString(),
            "completion-ignore-case" => OnOff(CompletionIgnoreCase),
            "completion-map-case" => OnOff(CompletionMapCase),
            "completion-prefix-display-length" => CompletionPrefixDisplayLength.ToString(),
            "completion-query-items" => CompletionQueryItems.ToString(),
            "disable-completion" => OnOff(DisableCompletion),
            "editing-mode" => EditingMode,
            "emacs-mode-string" => EmacsModeString,
            "expand-tilde" => OnOff(ExpandTilde),
            "history-preserve-point" => OnOff(HistoryPreservePoint),
            "history-size" => HistorySize?.ToString() ?? "",
            "horizontal-scroll-mode" => OnOff(HorizontalScrollMode),
            "isearch-terminators" => IsearchTerminators,
            "keymap" => Keymap,
            "keyseq-timeout" => KeyseqTimeout.ToString(),
            "mark-directories" => OnOff(MarkDirectories),
            "mark-modified-lines" => OnOff(MarkModifiedLines),
            "match-hidden-files" => OnOff(MatchHiddenFiles),
            "menu-complete-display-prefix" => OnOff(MenuCompleteDisplayPrefix),
            "page-completions" => OnOff(PageCompletions),
            "print-completions-horizontally" => OnOff(PrintCompletionsHorizontally),
            "revert-all-at-newline" => OnOff(RevertAllAtNewline),
            "search-ignore-case" => OnOff(SearchIgnoreCase),
            "show-all-if-ambiguous" => OnOff(ShowAllIfAmbiguous),
            "show-all-if-unmodified" => OnOff(ShowAllIfUnmodified),
            "show-mode-in-prompt" => OnOff(ShowModeInPrompt),
            "skip-completed-text" => OnOff(SkipCompletedText),
            "vi-cmd-mode-string" => ViCmdModeString,
            "vi-ins-mode-string" => ViInsModeString,
            _ => null,
        };
    }

    public IReadOnlyList<string> SupportedNames => SupportedList;

    #region private
    private static readonly HashSet<string> Supported = new(StringComparer.OrdinalIgnoreCase)
    {
        "bell-style", "blink-matching-paren", "comment-begin", "completion-display-width",
        "completion-ignore-case", "completion-map-case", "completion-prefix-display-length",
        "completion-query-items", "disable-completion", "editing-mode", "emacs-mode-string",
        "expand-tilde", "history-preserve-point", "history-size", "horizontal-scroll-mode",
        "isearch-terminators", "keymap", "keyseq-timeout", "mark-directories", "mark-modified-lines",
        "match-hidden-files", "menu-complete-display-prefix", "page-completions",
        "print-completions-horizontally", "revert-all-at-newline", "search-ignore-case",
        "show-all-if-ambiguous", "show-all-if-unmodified", "show-mode-in-prompt", "skip-completed-text",
        "vi-cmd-mode-string", "vi-ins-mode-string",
    };

    private static readonly string[] SupportedList =
    [
        "bell-style", "blink-matching-paren", "comment-begin", "completion-display-width",
        "completion-ignore-case", "completion-map-case", "completion-prefix-display-length",
        "completion-query-items", "disable-completion", "editing-mode", "emacs-mode-string",
        "expand-tilde", "history-preserve-point", "history-size", "horizontal-scroll-mode",
        "isearch-terminators", "keymap", "keyseq-timeout", "mark-directories", "mark-modified-lines",
        "match-hidden-files", "menu-complete-display-prefix", "page-completions",
        "print-completions-horizontally", "revert-all-at-newline", "search-ignore-case",
        "show-all-if-ambiguous", "show-all-if-unmodified", "show-mode-in-prompt", "skip-completed-text",
        "vi-cmd-mode-string", "vi-ins-mode-string",
    ];

    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
    {
        "active-region-start-color", "active-region-end-color", "enable-active-region",
        "enable-bracketed-paste", "colored-completion-prefix", "colored-stats", "visible-stats",
        "bind-tty-special-chars", "echo-control-characters", "convert-meta", "input-meta", "meta-flag",
        "output-meta", "enable-meta-key", "force-meta-prefix", "enable-keypad",
        "mark-symlinked-directories", "prefer-visible-bell",
    };

    private void ApplyHistorySize(string value, History history)
    {
        if (!int.TryParse(value, out var size))
        {
            size = 500;
        }

        HistorySize = size;
        if (size < 0)
        {
            history.MaxEntries = null;
        }
        else
        {
            history.MaxEntries = size;
        }
    }

    private static bool IsOn(string value)
    {
        return value.Length == 0
            || value.Equals("on", StringComparison.OrdinalIgnoreCase)
            || value == "1";
    }

    private static string OnOff(bool value) => value ? "on" : "off";

    private static int ParseInt(string value, int fallback)
    {
        return int.TryParse(value, out var n) ? n : fallback;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
        {
            return value[1..^1];
        }

        return value;
    }

    private static string NormalizeKeymap(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "emacs" or "emacs-standard" => "emacs",
            "emacs-meta" => "emacs-meta",
            "emacs-ctlx" => "emacs-ctlx",
            "vi" or "vi-command" or "vi-move" => "vi-command",
            "vi-insert" => "vi-insert",
            _ => "emacs",
        };
    }
    #endregion
}
