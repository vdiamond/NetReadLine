namespace NetReadLine;

internal static class CommandNames
{
    public static readonly HashSet<string> OutOfScope = new(StringComparer.OrdinalIgnoreCase)
    {
        "export-completions",
        "bracketed-paste-begin",
        "skip-csi-sequence",
        "dump-functions",
        "dump-macros",
    };

    public static readonly HashSet<string> Supported = new(StringComparer.OrdinalIgnoreCase)
    {
        "beginning-of-line", "end-of-line", "forward-char", "backward-char", "forward-word", "backward-word",
        "previous-screen-line", "next-screen-line", "clear-display", "clear-screen", "redraw-current-line",
        "accept-line", "previous-history", "next-history", "beginning-of-history", "end-of-history",
        "operate-and-get-next", "fetch-history", "reverse-search-history", "forward-search-history",
        "non-incremental-reverse-search-history", "non-incremental-forward-search-history",
        "history-search-backward", "history-search-forward", "history-substring-search-backward",
        "history-substring-search-forward", "yank-nth-arg", "yank-last-arg", "end-of-file", "delete-char",
        "backward-delete-char", "forward-backward-delete-char", "quoted-insert", "tab-insert", "self-insert",
        "transpose-chars", "transpose-words", "upcase-word", "downcase-word", "capitalize-word", "overwrite-mode",
        "kill-line", "backward-kill-line", "unix-line-discard", "kill-whole-line", "kill-word", "backward-kill-word",
        "unix-word-rubout", "unix-filename-rubout", "delete-horizontal-space", "kill-region", "copy-region-as-kill",
        "copy-backward-word", "copy-forward-word", "yank", "yank-pop", "digit-argument", "universal-argument",
        "complete", "possible-completions", "insert-completions", "menu-complete", "menu-complete-backward",
        "delete-char-or-list", "start-kbd-macro", "end-kbd-macro", "call-last-kbd-macro", "print-last-kbd-macro",
        "re-read-init-file", "abort", "do-lowercase-version", "prefix-meta", "undo", "revert-line", "tilde-expand",
        "set-mark", "exchange-point-and-mark", "character-search", "character-search-backward", "insert-comment",
        "dump-variables", "execute-named-command", "emacs-editing-mode", "vi-editing-mode",
        "vi-append-eol", "vi-append-mode", "vi-arg-digit", "vi-back-to-indent", "vi-backward-bigword",
        "vi-backward-word", "vi-change-case", "vi-change-char", "vi-change-to", "vi-char-search", "vi-column",
        "vi-complete", "vi-delete", "vi-delete-to", "vi-end-bigword", "vi-end-word", "vi-eof-maybe",
        "vi-fetch-history", "vi-first-print", "vi-forward-bigword", "vi-forward-word", "vi-goto-mark",
        "vi-insert-beg", "vi-insertion-mode", "vi-match", "vi-movement-mode", "vi-next-word", "vi-overstrike",
        "vi-overstrike-delete", "vi-prev-word", "vi-put", "vi-redo", "vi-replace", "vi-rubout", "vi-search",
        "vi-search-again", "vi-set-mark", "vi-subst", "vi-tilde-expand", "vi-undo", "vi-unix-word-rubout",
        "vi-yank-arg", "vi-yank-pop", "vi-yank-to",
        "vi-bword", "vi-fword", "vi-eword", "vi-bWord", "vi-fWord", "vi-eWord",
    };

    public static string Canonical(string name)
    {
        if (name.Equals("vi-bword", StringComparison.OrdinalIgnoreCase))
        {
            return "vi-backward-word";
        }

        if (name.Equals("vi-fword", StringComparison.OrdinalIgnoreCase))
        {
            return "vi-forward-word";
        }

        if (name.Equals("vi-eword", StringComparison.OrdinalIgnoreCase))
        {
            return "vi-end-word";
        }

        if (name.Equals("vi-bWord", StringComparison.OrdinalIgnoreCase))
        {
            return "vi-backward-bigword";
        }

        if (name.Equals("vi-fWord", StringComparison.OrdinalIgnoreCase))
        {
            return "vi-forward-bigword";
        }

        if (name.Equals("vi-eWord", StringComparison.OrdinalIgnoreCase))
        {
            return "vi-end-bigword";
        }

        foreach (var supported in Supported)
        {
            if (supported.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return supported;
            }
        }

        return name;
    }

    public static bool IsBindable(string name)
    {
        return Supported.Contains(name) && !OutOfScope.Contains(name);
    }
}
