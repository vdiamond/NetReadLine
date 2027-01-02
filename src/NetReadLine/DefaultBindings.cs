namespace NetReadLine;

internal static class DefaultBindings
{
    public static Dictionary<string, Keymap> Create()
    {
        var maps = new Dictionary<string, Keymap>(StringComparer.OrdinalIgnoreCase)
        {
            ["emacs"] = new Keymap(),
            ["emacs-meta"] = new Keymap(),
            ["emacs-ctlx"] = new Keymap(),
            ["vi-insert"] = new Keymap(),
            ["vi-command"] = new Keymap(),
        };

        BindEmacs(maps["emacs"], maps["emacs-meta"], maps["emacs-ctlx"]);
        BindViInsert(maps["vi-insert"]);
        BindViCommand(maps["vi-command"]);
        BindSpecialKeys(maps["emacs"]);
        BindSpecialKeys(maps["vi-insert"]);
        BindSpecialKeys(maps["vi-command"]);
        return maps;
    }

    #region private
    private static void BindEmacs(Keymap emacs, Keymap meta, Keymap ctlx)
    {
        Bind(emacs, KeyToken.Control('@'), "set-mark");
        Bind(emacs, KeyToken.Control('a'), "beginning-of-line");
        Bind(emacs, KeyToken.Control('b'), "backward-char");
        Bind(emacs, KeyToken.Control('d'), "end-of-file");
        Bind(emacs, KeyToken.Control('e'), "end-of-line");
        Bind(emacs, KeyToken.Control('f'), "forward-char");
        Bind(emacs, KeyToken.Control('g'), "abort");
        Bind(emacs, KeyToken.Control('h'), "backward-delete-char");
        Bind(emacs, KeyToken.Control('i'), "complete");
        Bind(emacs, KeyToken.Control('j'), "accept-line");
        Bind(emacs, KeyToken.Control('k'), "kill-line");
        Bind(emacs, KeyToken.Control('l'), "clear-screen");
        Bind(emacs, KeyToken.Control('m'), "accept-line");
        Bind(emacs, KeyToken.Control('n'), "next-history");
        Bind(emacs, KeyToken.Control('o'), "operate-and-get-next");
        Bind(emacs, KeyToken.Control('p'), "previous-history");
        Bind(emacs, KeyToken.Control('q'), "quoted-insert");
        Bind(emacs, KeyToken.Control('r'), "reverse-search-history");
        Bind(emacs, KeyToken.Control('s'), "forward-search-history");
        Bind(emacs, KeyToken.Control('t'), "transpose-chars");
        Bind(emacs, KeyToken.Control('u'), "unix-line-discard");
        Bind(emacs, KeyToken.Control('v'), "quoted-insert");
        Bind(emacs, KeyToken.Control('w'), "unix-word-rubout");
        Bind(emacs, KeyToken.Control('y'), "yank");
        Bind(emacs, KeyToken.Control(']'), "character-search");
        Bind(emacs, KeyToken.Control('_'), "undo");
        Bind(emacs, KeyToken.FromSpecial(ConsoleKey.Backspace), "backward-delete-char");

        emacs.Bind([KeyToken.Escape], new KeyBinding("prefix-meta", null));
        emacs.Bind([KeyToken.Control('x')], new KeyBinding("prefix-ctlx", null));

        Bind(meta, KeyToken.MetaControl('g'), "abort");
        Bind(meta, KeyToken.MetaControl('h'), "backward-kill-word");
        Bind(meta, KeyToken.MetaControl('i'), "tab-insert");
        Bind(meta, KeyToken.MetaControl('j'), "vi-editing-mode");
        Bind(meta, KeyToken.MetaControl('l'), "clear-display");
        Bind(meta, KeyToken.MetaControl('m'), "vi-editing-mode");
        Bind(meta, KeyToken.MetaControl('r'), "revert-line");
        Bind(meta, KeyToken.MetaControl('y'), "yank-nth-arg");
        Bind(meta, KeyToken.MetaControl('['), "complete");
        Bind(meta, KeyToken.MetaControl(']'), "character-search-backward");
        Bind(meta, KeyToken.Meta(' '), "set-mark");
        Bind(meta, KeyToken.Meta('#'), "insert-comment");
        Bind(meta, KeyToken.Meta('&'), "tilde-expand");
        Bind(meta, KeyToken.Meta('*'), "insert-completions");
        Bind(meta, KeyToken.Meta('-'), "digit-argument");
        Bind(meta, KeyToken.Meta('.'), "yank-last-arg");
        for (var d = '0'; d <= '9'; d++)
        {
            Bind(meta, KeyToken.Meta(d), "digit-argument");
        }

        Bind(meta, KeyToken.Meta('<'), "beginning-of-history");
        Bind(meta, KeyToken.Meta('='), "possible-completions");
        Bind(meta, KeyToken.Meta('>'), "end-of-history");
        Bind(meta, KeyToken.Meta('?'), "possible-completions");
        Bind(meta, KeyToken.Meta('b'), "backward-word");
        Bind(meta, KeyToken.Meta('c'), "capitalize-word");
        Bind(meta, KeyToken.Meta('d'), "kill-word");
        Bind(meta, KeyToken.Meta('f'), "forward-word");
        Bind(meta, KeyToken.Meta('l'), "downcase-word");
        Bind(meta, KeyToken.Meta('n'), "non-incremental-forward-search-history");
        Bind(meta, KeyToken.Meta('p'), "non-incremental-reverse-search-history");
        Bind(meta, KeyToken.Meta('r'), "revert-line");
        Bind(meta, KeyToken.Meta('t'), "transpose-words");
        Bind(meta, KeyToken.Meta('u'), "upcase-word");
        Bind(meta, KeyToken.Meta('x'), "execute-named-command");
        Bind(meta, KeyToken.Meta('y'), "yank-pop");
        Bind(meta, KeyToken.Meta('\\'), "delete-horizontal-space");
        Bind(meta, KeyToken.Meta('~'), "tilde-expand");
        Bind(meta, KeyToken.Meta('_'), "yank-last-arg");
        Bind(meta, KeyToken.FromSpecial(ConsoleKey.Backspace).WithMeta(), "backward-kill-word");
        for (var c = 'A'; c <= 'Z'; c++)
        {
            Bind(meta, KeyToken.Meta(c), "do-lowercase-version");
        }

        Bind(ctlx, KeyToken.Control('g'), "abort");
        Bind(ctlx, KeyToken.Control('r'), "re-read-init-file");
        Bind(ctlx, KeyToken.Control('u'), "undo");
        Bind(ctlx, KeyToken.Control('x'), "exchange-point-and-mark");
        Bind(ctlx, KeyToken.FromChar('('), "start-kbd-macro");
        Bind(ctlx, KeyToken.FromChar(')'), "end-kbd-macro");
        Bind(ctlx, KeyToken.FromChar('e'), "call-last-kbd-macro");
        Bind(ctlx, KeyToken.FromChar('E'), "call-last-kbd-macro");
        Bind(ctlx, KeyToken.FromSpecial(ConsoleKey.Backspace), "backward-kill-line");
        for (var c = 'A'; c <= 'Z'; c++)
        {
            Bind(ctlx, KeyToken.FromChar(c), "do-lowercase-version");
        }
    }

    private static void BindViInsert(Keymap map)
    {
        Bind(map, KeyToken.Control('d'), "vi-eof-maybe");
        Bind(map, KeyToken.Control('h'), "backward-delete-char");
        Bind(map, KeyToken.Control('i'), "complete");
        Bind(map, KeyToken.Control('j'), "accept-line");
        Bind(map, KeyToken.Control('m'), "accept-line");
        Bind(map, KeyToken.Control('n'), "menu-complete");
        Bind(map, KeyToken.Control('p'), "menu-complete-backward");
        Bind(map, KeyToken.Control('r'), "reverse-search-history");
        Bind(map, KeyToken.Control('s'), "forward-search-history");
        Bind(map, KeyToken.Control('t'), "transpose-chars");
        Bind(map, KeyToken.Control('u'), "unix-line-discard");
        Bind(map, KeyToken.Control('v'), "quoted-insert");
        Bind(map, KeyToken.Control('w'), "vi-unix-word-rubout");
        Bind(map, KeyToken.Control('y'), "yank");
        Bind(map, KeyToken.Escape, "vi-movement-mode");
        Bind(map, KeyToken.Control('_'), "vi-undo");
        Bind(map, KeyToken.FromSpecial(ConsoleKey.Backspace), "backward-delete-char");
    }

    private static void BindViCommand(Keymap map)
    {
        Bind(map, KeyToken.Control('d'), "vi-eof-maybe");
        Bind(map, KeyToken.Control('e'), "emacs-editing-mode");
        Bind(map, KeyToken.Control('g'), "abort");
        Bind(map, KeyToken.Control('h'), "backward-char");
        Bind(map, KeyToken.Control('j'), "accept-line");
        Bind(map, KeyToken.Control('k'), "kill-line");
        Bind(map, KeyToken.Control('l'), "clear-screen");
        Bind(map, KeyToken.Control('m'), "accept-line");
        Bind(map, KeyToken.Control('n'), "next-history");
        Bind(map, KeyToken.Control('p'), "previous-history");
        Bind(map, KeyToken.Control('q'), "quoted-insert");
        Bind(map, KeyToken.Control('r'), "reverse-search-history");
        Bind(map, KeyToken.Control('s'), "forward-search-history");
        Bind(map, KeyToken.Control('t'), "transpose-chars");
        Bind(map, KeyToken.Control('u'), "unix-line-discard");
        Bind(map, KeyToken.Control('v'), "quoted-insert");
        Bind(map, KeyToken.Control('w'), "vi-unix-word-rubout");
        Bind(map, KeyToken.Control('y'), "yank");
        Bind(map, KeyToken.Control('_'), "vi-undo");
        Bind(map, KeyToken.FromChar(' '), "forward-char");
        Bind(map, KeyToken.FromChar('#'), "insert-comment");
        Bind(map, KeyToken.FromChar('$'), "end-of-line");
        Bind(map, KeyToken.FromChar('%'), "vi-match");
        Bind(map, KeyToken.FromChar('&'), "vi-tilde-expand");
        Bind(map, KeyToken.FromChar('*'), "vi-complete");
        Bind(map, KeyToken.FromChar('+'), "next-history");
        Bind(map, KeyToken.FromChar(','), "vi-char-search");
        Bind(map, KeyToken.FromChar('-'), "previous-history");
        Bind(map, KeyToken.FromChar('.'), "vi-redo");
        Bind(map, KeyToken.FromChar('/'), "vi-search");
        Bind(map, KeyToken.FromChar('0'), "beginning-of-line");
        for (var d = '1'; d <= '9'; d++)
        {
            Bind(map, KeyToken.FromChar(d), "vi-arg-digit");
        }

        Bind(map, KeyToken.FromChar(';'), "vi-char-search");
        Bind(map, KeyToken.FromChar('='), "vi-complete");
        Bind(map, KeyToken.FromChar('?'), "vi-search");
        Bind(map, KeyToken.FromChar('A'), "vi-append-eol");
        Bind(map, KeyToken.FromChar('B'), "vi-prev-word");
        Bind(map, KeyToken.FromChar('C'), "vi-change-to");
        Bind(map, KeyToken.FromChar('D'), "vi-delete-to");
        Bind(map, KeyToken.FromChar('E'), "vi-end-word");
        Bind(map, KeyToken.FromChar('F'), "vi-char-search");
        Bind(map, KeyToken.FromChar('G'), "vi-fetch-history");
        Bind(map, KeyToken.FromChar('I'), "vi-insert-beg");
        Bind(map, KeyToken.FromChar('N'), "vi-search-again");
        Bind(map, KeyToken.FromChar('P'), "vi-put");
        Bind(map, KeyToken.FromChar('R'), "vi-replace");
        Bind(map, KeyToken.FromChar('S'), "vi-subst");
        Bind(map, KeyToken.FromChar('T'), "vi-char-search");
        Bind(map, KeyToken.FromChar('U'), "revert-line");
        Bind(map, KeyToken.FromChar('W'), "vi-next-word");
        Bind(map, KeyToken.FromChar('X'), "vi-rubout");
        Bind(map, KeyToken.FromChar('Y'), "vi-yank-to");
        Bind(map, KeyToken.FromChar('\\'), "vi-complete");
        Bind(map, KeyToken.FromChar('^'), "vi-first-print");
        Bind(map, KeyToken.FromChar('_'), "vi-yank-arg");
        Bind(map, KeyToken.FromChar('`'), "vi-goto-mark");
        Bind(map, KeyToken.FromChar('a'), "vi-append-mode");
        Bind(map, KeyToken.FromChar('b'), "vi-prev-word");
        Bind(map, KeyToken.FromChar('c'), "vi-change-to");
        Bind(map, KeyToken.FromChar('d'), "vi-delete-to");
        Bind(map, KeyToken.FromChar('e'), "vi-end-word");
        Bind(map, KeyToken.FromChar('f'), "vi-char-search");
        Bind(map, KeyToken.FromChar('h'), "backward-char");
        Bind(map, KeyToken.FromChar('i'), "vi-insertion-mode");
        Bind(map, KeyToken.FromChar('j'), "next-history");
        Bind(map, KeyToken.FromChar('k'), "previous-history");
        Bind(map, KeyToken.FromChar('l'), "forward-char");
        Bind(map, KeyToken.FromChar('m'), "vi-set-mark");
        Bind(map, KeyToken.FromChar('n'), "vi-search-again");
        Bind(map, KeyToken.FromChar('p'), "vi-put");
        Bind(map, KeyToken.FromChar('r'), "vi-change-char");
        Bind(map, KeyToken.FromChar('s'), "vi-subst");
        Bind(map, KeyToken.FromChar('t'), "vi-char-search");
        Bind(map, KeyToken.FromChar('u'), "vi-undo");
        Bind(map, KeyToken.FromChar('w'), "vi-next-word");
        Bind(map, KeyToken.FromChar('x'), "vi-delete");
        Bind(map, KeyToken.FromChar('y'), "vi-yank-to");
        Bind(map, KeyToken.FromChar('|'), "vi-column");
        Bind(map, KeyToken.FromChar('~'), "vi-change-case");
    }

    private static void BindSpecialKeys(Keymap map)
    {
        Bind(map, KeyToken.FromSpecial(ConsoleKey.LeftArrow), "backward-char");
        Bind(map, KeyToken.FromSpecial(ConsoleKey.RightArrow), "forward-char");
        Bind(map, KeyToken.FromSpecial(ConsoleKey.UpArrow), "previous-history");
        Bind(map, KeyToken.FromSpecial(ConsoleKey.DownArrow), "next-history");
        Bind(map, KeyToken.FromSpecial(ConsoleKey.Home), "beginning-of-line");
        Bind(map, KeyToken.FromSpecial(ConsoleKey.End), "end-of-line");
        Bind(map, KeyToken.FromSpecial(ConsoleKey.Delete), "delete-char");
        Bind(map, KeyToken.FromSpecial(ConsoleKey.PageUp), "history-search-backward");
        Bind(map, KeyToken.FromSpecial(ConsoleKey.PageDown), "history-search-forward");
    }

    private static void Bind(Keymap map, KeyToken token, string command)
    {
        map.Bind([token], new KeyBinding(command, null));
    }
    #endregion
}
