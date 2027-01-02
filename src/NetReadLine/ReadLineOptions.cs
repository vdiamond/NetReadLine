namespace NetReadLine;

/// <summary>
/// Options applied by a <see cref="ReadLineEditor"/> constructor.
/// </summary>
public sealed class ReadLineOptions
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReadLineOptions"/> class.
    /// </summary>
    public ReadLineOptions()
    {
        LoadInitFile = true;
        EditingMode = EditingMode.Emacs;
    }

    /// <summary>Gets or sets the application name used by <c>$if</c> tests in an init file.</summary>
    public string? ApplicationName { get; set; }

    /// <summary>Gets or sets the init file path. When set, this file is read instead of the default search order.</summary>
    public string? InitFilePath { get; set; }

    /// <summary>Gets or sets a value indicating whether the init file is read. The default is <see langword="true"/>.</summary>
    public bool LoadInitFile { get; set; }

    /// <summary>Gets or sets the terminal name used by <c>$if term=</c> tests.</summary>
    public string? TerminalName { get; set; }

    /// <summary>Gets or sets the editing mode applied by the constructor. The default is <see cref="EditingMode.Emacs"/>.</summary>
    public EditingMode EditingMode { get; set; }
}
