namespace NetReadLine;

/// <summary>
/// A single key read from an <see cref="ITerminal"/>.
/// </summary>
/// <param name="Character">The character produced by the key, or <c>'\0'</c> when the key has no character.</param>
/// <param name="Key">The console key that was pressed.</param>
/// <param name="Modifiers">The modifier keys that were held.</param>
public readonly record struct KeyStroke(char Character, ConsoleKey Key, ConsoleModifiers Modifiers);
