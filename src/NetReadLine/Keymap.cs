namespace NetReadLine;

internal sealed class Keymap
{
    public Keymap()
    {
        _root = new KeymapNode();
    }

    public void Bind(IReadOnlyList<KeyToken> sequence, KeyBinding binding)
    {
        if (sequence.Count == 0)
        {
            return;
        }

        var node = _root;
        for (var i = 0; i < sequence.Count; i++)
        {
            var token = sequence[i];
            if (!node.Children.TryGetValue(token, out var child))
            {
                child = new KeymapNode();
                node.Children[token] = child;
            }

            node = child;
        }

        node.Binding = binding;
    }

    public void Unbind(IReadOnlyList<KeyToken> sequence)
    {
        Bind(sequence, KeyBinding.Unbound);
    }

    public KeymapNode Root => _root;

    public Keymap Clone()
    {
        var copy = new Keymap();
        CopyNode(_root, copy._root);
        return copy;
    }

    public IEnumerable<(IReadOnlyList<KeyToken> Sequence, KeyBinding Binding)> Enumerate()
    {
        var path = new List<KeyToken>();
        foreach (var item in Enumerate(_root, path))
        {
            yield return item;
        }
    }

    #region private
    private readonly KeymapNode _root;

    private static void CopyNode(KeymapNode source, KeymapNode dest)
    {
        dest.Binding = source.Binding;
        foreach (var pair in source.Children)
        {
            var child = new KeymapNode();
            dest.Children[pair.Key] = child;
            CopyNode(pair.Value, child);
        }
    }

    private static IEnumerable<(IReadOnlyList<KeyToken> Sequence, KeyBinding Binding)> Enumerate(KeymapNode node, List<KeyToken> path)
    {
        if (node.Binding is not null)
        {
            yield return (path.ToArray(), node.Binding);
        }

        foreach (var pair in node.Children)
        {
            path.Add(pair.Key);
            foreach (var item in Enumerate(pair.Value, path))
            {
                yield return item;
            }

            path.RemoveAt(path.Count - 1);
        }
    }
    #endregion
}

internal sealed class KeymapNode
{
    public Dictionary<KeyToken, KeymapNode> Children { get; } = [];

    public KeyBinding? Binding { get; set; }
}

internal sealed class KeyBinding
{
    public static KeyBinding Unbound { get; } = new(null, null);

    public KeyBinding(string? command, string? macro)
    {
        Command = command;
        Macro = macro;
    }

    public string? Command { get; }

    public string? Macro { get; }

    public bool IsUnbound => Command is null && Macro is null;
}
