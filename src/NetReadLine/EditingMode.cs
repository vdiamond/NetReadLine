namespace NetReadLine;

/// <summary>
/// The editing mode used by a <see cref="ReadLineEditor"/>.
/// </summary>
public enum EditingMode
{
    /// <summary>Emacs-style editing. This is the default.</summary>
    Emacs,

    /// <summary>Vi-style editing with insert and command modes.</summary>
    Vi,
}
