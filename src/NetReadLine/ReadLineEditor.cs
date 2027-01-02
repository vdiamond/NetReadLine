namespace NetReadLine;

/// <summary>
/// Reads a line from the terminal with GNU Readline 8.3 style editing.
/// </summary>
public sealed class ReadLineEditor
{
    /// <summary>
    /// Initializes a new editor that uses the system console.
    /// </summary>
    public ReadLineEditor()
        : this(new ReadLineOptions(), new ConsoleTerminal())
    {
    }

    /// <summary>
    /// Initializes a new editor that uses the system console and the given options.
    /// </summary>
    /// <param name="options">The constructor options.</param>
    public ReadLineEditor(ReadLineOptions options)
        : this(options, new ConsoleTerminal())
    {
    }

    /// <summary>
    /// Initializes a new editor that uses the given options and terminal.
    /// </summary>
    /// <param name="options">The constructor options.</param>
    /// <param name="terminal">The terminal used for all input and output.</param>
    public ReadLineEditor(ReadLineOptions options, ITerminal terminal)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(terminal);
        _options = options;
        _terminal = terminal;
        _history = new History();
        _variables = new EditorVariables();
        _keymaps = DefaultBindings.Create();
        _engine = new EditorEngine(this);
        AddToHistory = true;
        _editingMode = options.EditingMode;
        _variables.EditingMode = options.EditingMode == EditingMode.Vi ? "vi" : "emacs";
        _variables.Keymap = options.EditingMode == EditingMode.Vi ? "vi-insert" : "emacs";
        _history.MaxEntriesChanged += OnHistoryMaxEntriesChanged;
    }

    /// <summary>
    /// Reads a line after writing <paramref name="prompt"/>.
    /// </summary>
    /// <param name="prompt">The prompt, or <see langword="null"/> or empty to write nothing.</param>
    /// <returns>The accepted line, or <see langword="null"/> at end of input.</returns>
    public string? ReadLine(string? prompt)
    {
        return _engine.ReadLine(prompt);
    }

    /// <summary>Gets the history list kept by this editor.</summary>
    public History History => _history;

    /// <summary>Gets or sets the editing mode.</summary>
    public EditingMode EditingMode
    {
        get => _editingMode;
        set
        {
            _editingMode = value;
            _variables.EditingMode = value == EditingMode.Vi ? "vi" : "emacs";
            Record(new CodeSetting(CodeSettingKind.EditingMode, null, null, value, null));
        }
    }

    /// <summary>Gets or sets a value indicating whether accepted non-empty lines are added to history. The default is <see langword="true"/>.</summary>
    public bool AddToHistory { get; set; }

    /// <summary>Gets or sets the completion callback. When <see langword="null"/>, file-name completion is used.</summary>
    public CompletionHandler? CompletionHandler { get; set; }

    /// <summary>
    /// Binds a key sequence to a command name in the keymap of the current editing mode.
    /// Emacs mode binds into <c>emacs</c>, or into the internal <c>emacs-meta</c> keymap when the sequence starts with Meta.
    /// Vi mode binds into <c>vi-insert</c>. Other keymaps are not changed.
    /// </summary>
    /// <param name="keySequence">The key sequence in <c>inputrc</c> syntax.</param>
    /// <param name="commandName">The Readline command name.</param>
    public void BindKey(string keySequence, string commandName)
    {
        ArgumentNullException.ThrowIfNull(keySequence);
        ArgumentNullException.ThrowIfNull(commandName);
        if (!CommandNames.IsBindable(commandName))
        {
            throw new ArgumentException($"Unknown or out-of-scope command '{commandName}'.", nameof(commandName));
        }

        var sequence = ParseBindSequence(keySequence);
        var command = CommandNames.Canonical(commandName);
        ApplyBind(sequence, new KeyBinding(command, null), EditingMode);
        Record(new CodeSetting(CodeSettingKind.BindKey, sequence, command, EditingMode, null));
    }

    /// <summary>
    /// Binds a key sequence to a macro string in the keymap of the current editing mode.
    /// Emacs mode binds into <c>emacs</c>, or into the internal <c>emacs-meta</c> keymap when the sequence starts with Meta.
    /// Vi mode binds into <c>vi-insert</c>. Other keymaps are not changed.
    /// </summary>
    /// <param name="keySequence">The key sequence in <c>inputrc</c> syntax.</param>
    /// <param name="text">The macro text.</param>
    public void BindMacro(string keySequence, string text)
    {
        ArgumentNullException.ThrowIfNull(keySequence);
        ArgumentNullException.ThrowIfNull(text);
        var sequence = ParseBindSequence(keySequence);
        ApplyBind(sequence, new KeyBinding(null, text), EditingMode);
        Record(new CodeSetting(CodeSettingKind.BindMacro, sequence, text, EditingMode, null));
    }

    /// <summary>Sets a Readline variable.</summary>
    /// <param name="name">The variable name.</param>
    /// <param name="value">The variable value.</param>
    /// <returns><see langword="true"/> if the variable was set; otherwise <see langword="false"/>.</returns>
    public bool SetVariable(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        if (!_variables.TrySet(name, value, _history, mode => _editingMode = mode))
        {
            return false;
        }

        Record(new CodeSetting(CodeSettingKind.SetVariable, null, name, EditingMode, value));
        return true;
    }

    /// <summary>Gets the current value of a supported variable.</summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The value, or <see langword="null"/> if the name is unknown.</returns>
    public string? GetVariable(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _variables.Get(name);
    }

    /// <summary>Reads an init file immediately and re-applies recorded code settings.</summary>
    /// <param name="path">The file path, or <see langword="null"/> to use the FR-17 search order.</param>
    public void ReadInitFile(string? path = null)
    {
        _engine.ReadInitFile(path, automatic: false);
    }

    #region internal
    internal ReadLineOptions Options => _options;

    internal ITerminal Terminal => _terminal;

    internal EditorVariables Variables => _variables;

    internal Dictionary<string, Keymap> Keymaps => _keymaps;

    internal bool InitFileRead { get; set; }

    internal EditingMode ConstructorMode => _options.EditingMode;

    internal void SetEditingModeSilent(EditingMode mode)
    {
        _editingMode = mode;
        _variables.EditingMode = mode == EditingMode.Vi ? "vi" : "emacs";
    }

    internal void ResetBindingsAndVariables()
    {
        _keymaps.Clear();
        foreach (var pair in DefaultBindings.Create())
        {
            _keymaps[pair.Key] = pair.Value;
        }

        var previousHistorySize = _variables.HistorySize;
        _variables.ResetToDefaults();
        // FR-17.12: a re-read keeps the history limit that is already in effect.
        _variables.HistorySize = _history.MaxEntries ?? previousHistorySize;
        SetEditingModeSilent(_options.EditingMode);
        _variables.KeymapWasSet = false;
        _variables.Keymap = _options.EditingMode == EditingMode.Vi ? "vi-insert" : "emacs";
    }

    internal void ReapplyCodeSettings()
    {
        _applyingCodeSettings = true;
        try
        {
            foreach (var setting in _codeSettings)
            {
                switch (setting.Kind)
                {
                    case CodeSettingKind.BindKey:
                        ApplyBind(setting.Sequence!, new KeyBinding(setting.Text, null), setting.Mode);
                        break;
                    case CodeSettingKind.BindMacro:
                        ApplyBind(setting.Sequence!, new KeyBinding(null, setting.Text), setting.Mode);
                        break;
                    case CodeSettingKind.SetVariable:
                        _variables.TrySet(setting.Text!, setting.Value!, _history, mode => _editingMode = mode);
                        break;
                    case CodeSettingKind.EditingMode:
                        SetEditingModeSilent(setting.Mode);
                        break;
                    case CodeSettingKind.MaxEntries:
                        _history.MaxEntries = setting.MaxEntries;
                        break;
                }
            }
        }
        finally
        {
            _applyingCodeSettings = false;
        }
    }

    internal Keymap CurrentKeymap(bool viCommand)
    {
        if (_editingMode == EditingMode.Vi)
        {
            return viCommand ? _keymaps["vi-command"] : _keymaps["vi-insert"];
        }

        return _keymaps["emacs"];
    }
    #endregion

    #region private
    private readonly ReadLineOptions _options;
    private readonly ITerminal _terminal;
    private readonly History _history;
    private readonly EditorVariables _variables;
    private readonly Dictionary<string, Keymap> _keymaps;
    private readonly EditorEngine _engine;
    private readonly List<CodeSetting> _codeSettings = [];
    private EditingMode _editingMode;
    private bool _applyingCodeSettings;

    private void Record(CodeSetting setting)
    {
        if (_applyingCodeSettings)
        {
            return;
        }

        _codeSettings.Add(setting);
    }

    private void OnHistoryMaxEntriesChanged()
    {
        if (_history.MaxEntries is int limit)
        {
            _variables.HistorySize = limit;
        }
        else if (_variables.HistorySize is null or >= 0)
        {
            _variables.HistorySize = null;
        }

        if (_applyingCodeSettings)
        {
            return;
        }

        Record(new CodeSetting(CodeSettingKind.MaxEntries, null, null, EditingMode, null) { MaxEntries = _history.MaxEntries });
    }

    private static IReadOnlyList<KeyToken> ParseBindSequence(string keySequence)
    {
        var sequence = KeyParser.Parse(keySequence);
        if (sequence.Count == 0)
        {
            throw new ArgumentException("The key sequence contains no keys.", nameof(keySequence));
        }

        return sequence;
    }

    private void ApplyBind(IReadOnlyList<KeyToken> sequence, KeyBinding binding, EditingMode mode)
    {
        // §6.3: BindKey and BindMacro change only the keymap of the mode at bind time.
        Keymap target;
        if (mode == EditingMode.Emacs)
        {
            target = sequence.Count > 0 && sequence[0].Kind is KeyTokenKind.Meta or KeyTokenKind.MetaControl or KeyTokenKind.MetaSpecial
                ? _keymaps["emacs-meta"]
                : _keymaps["emacs"];
        }
        else
        {
            target = _keymaps["vi-insert"];
        }

        target.Bind(sequence, binding);
    }

    private enum CodeSettingKind
    {
        BindKey,
        BindMacro,
        SetVariable,
        EditingMode,
        MaxEntries,
    }

    private sealed class CodeSetting
    {
        public CodeSetting(CodeSettingKind kind, IReadOnlyList<KeyToken>? sequence, string? text, EditingMode mode, string? value)
        {
            Kind = kind;
            Sequence = sequence;
            Text = text;
            Mode = mode;
            Value = value;
        }

        public CodeSettingKind Kind { get; }
        public IReadOnlyList<KeyToken>? Sequence { get; }
        public string? Text { get; }
        public EditingMode Mode { get; }
        public string? Value { get; }
        public int? MaxEntries { get; init; }
    }
    #endregion
}
