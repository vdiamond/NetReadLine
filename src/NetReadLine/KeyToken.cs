namespace NetReadLine;

internal readonly record struct KeyToken(KeyTokenKind Kind, char Char, ConsoleKey Special)
{
    public static KeyToken FromChar(char c) => new(KeyTokenKind.Character, c, ConsoleKey.None);

    public static KeyToken Control(char c) => new(KeyTokenKind.Control, char.ToLowerInvariant(c), ConsoleKey.None);

    public static KeyToken Meta(char c) => new(KeyTokenKind.Meta, c, ConsoleKey.None);

    public static KeyToken MetaControl(char c) => new(KeyTokenKind.MetaControl, char.ToLowerInvariant(c), ConsoleKey.None);

    public static KeyToken FromSpecial(ConsoleKey key) => new(KeyTokenKind.Special, '\0', key);

    public static KeyToken MetaSpecial(ConsoleKey key) => new(KeyTokenKind.MetaSpecial, '\0', key);

    public static KeyToken Escape { get; } = Control('[');

    public KeyToken WithMeta()
    {
        return Kind switch
        {
            KeyTokenKind.Character => Meta(Char),
            KeyTokenKind.Control => MetaControl(Char),
            KeyTokenKind.Meta => this,
            KeyTokenKind.MetaControl => this,
            KeyTokenKind.Special => MetaSpecial(Special),
            KeyTokenKind.MetaSpecial => this,
            _ => this,
        };
    }

    public static KeyToken FromStroke(KeyStroke stroke)
    {
        var alt = stroke.Modifiers.HasFlag(ConsoleModifiers.Alt);
        var ctrl = stroke.Modifiers.HasFlag(ConsoleModifiers.Control);

        if (stroke.Key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow or ConsoleKey.UpArrow or ConsoleKey.DownArrow
            or ConsoleKey.Home or ConsoleKey.End or ConsoleKey.Delete or ConsoleKey.PageUp or ConsoleKey.PageDown
            or ConsoleKey.Backspace)
        {
            // Keep Alt so Meta+Backspace stays distinct from Backspace (FR-2, FR-9).
            return alt ? MetaSpecial(stroke.Key) : FromSpecial(stroke.Key);
        }

        if (stroke.Key == ConsoleKey.Enter || stroke.Character is '\r' or '\n')
        {
            var enter = Control('j');
            return alt ? enter.WithMeta() : enter;
        }

        if (stroke.Key == ConsoleKey.Tab || stroke.Character == '\t')
        {
            var tab = Control('i');
            return alt ? tab.WithMeta() : tab;
        }

        if (stroke.Key == ConsoleKey.Escape || stroke.Character == '\u001b')
        {
            return alt ? Escape.WithMeta() : Escape;
        }

        if (stroke.Key == ConsoleKey.Spacebar && ctrl)
        {
            var nul = Control('@');
            return alt ? nul.WithMeta() : nul;
        }

        if (ctrl && stroke.Character != '\0')
        {
            var letter = stroke.Character;
            if (letter is >= '\u0001' and <= '\u001a')
            {
                letter = (char)(letter + 96);
            }
            else if (letter is >= '\u001c' and <= '\u001f')
            {
                letter = (char)(letter + 64);
            }

            var token = Control(letter);
            return alt ? token.WithMeta() : token;
        }

        if (ctrl && stroke.Key is >= ConsoleKey.A and <= ConsoleKey.Z)
        {
            var token = Control((char)('a' + (stroke.Key - ConsoleKey.A)));
            return alt ? token.WithMeta() : token;
        }

        var ch = stroke.Character;
        if (ch == '\0' && stroke.Key is >= ConsoleKey.A and <= ConsoleKey.Z)
        {
            ch = stroke.Modifiers.HasFlag(ConsoleModifiers.Shift)
                ? (char)('A' + (stroke.Key - ConsoleKey.A))
                : (char)('a' + (stroke.Key - ConsoleKey.A));
        }

        if (alt)
        {
            return Meta(ch);
        }

        return FromChar(ch);
    }
}

internal enum KeyTokenKind
{
    Character,
    Control,
    Meta,
    MetaControl,
    Special,
    MetaSpecial,
}
