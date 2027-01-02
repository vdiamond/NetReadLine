using System.Text;

namespace NetReadLine;

/// <summary>
/// The history list of a <see cref="ReadLineEditor"/>.
/// </summary>
public sealed class History
{
    /// <summary>
    /// Initializes a new instance of the <see cref="History"/> class.
    /// </summary>
    public History()
    {
        _entries = [];
        _originals = [];
    }

    /// <summary>Gets the number of history entries.</summary>
    public int Count => _entries.Count;

    /// <summary>Gets the history entries, oldest first.</summary>
    public IReadOnlyList<string> Entries => _entries;

    /// <summary>
    /// Gets or sets the maximum number of entries. <see langword="null"/> means no limit.
    /// Zero clears the list and saves no new entries. A value below zero means no limit.
    /// </summary>
    public int? MaxEntries
    {
        get => _maxEntries;
        set
        {
            _maxEntries = value;
            ApplyLimit();
            MaxEntriesChanged?.Invoke();
        }
    }

    /// <summary>Adds a line to the history list.</summary>
    /// <param name="line">The line to add.</param>
    public void Add(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (_maxEntries == 0)
        {
            return;
        }

        _entries.Add(line);
        _originals.Add(line);
        ApplyLimit();
    }

    /// <summary>Removes every history entry.</summary>
    public void Clear()
    {
        _entries.Clear();
        _originals.Clear();
    }

    /// <summary>Adds the non-empty lines of a UTF-8 file to history.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The number of entries added, or 0 if the file does not exist.</returns>
    public int LoadHistory(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!File.Exists(path))
        {
            return 0;
        }

        var added = 0;
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (line.Length == 0)
            {
                continue;
            }

            Add(line);
            // MaxEntries 0 saves no new entries, so those lines were not added (FR-6.8).
            if (_maxEntries != 0)
            {
                added++;
            }
        }

        return added;
    }

    /// <summary>Writes the history entries to a UTF-8 file, one per line, replacing the file.</summary>
    /// <param name="path">The file path.</param>
    public void SaveHistory(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var builder = new StringBuilder();
        foreach (var entry in _entries)
        {
            builder.Append(entry);
            builder.Append('\n');
        }

        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    #region internal
    internal event Action? MaxEntriesChanged;

    internal string GetOriginal(int index) => _originals[index];

    internal void SetEntry(int index, string text)
    {
        _entries[index] = text;
    }

    internal void RestoreOriginals()
    {
        for (var i = 0; i < _entries.Count; i++)
        {
            _entries[i] = _originals[i];
        }
    }

    internal void ReplaceLastAdded(string text)
    {
        if (_entries.Count == 0)
        {
            return;
        }

        _entries[^1] = text;
        _originals[^1] = text;
    }
    #endregion

    #region private
    private readonly List<string> _entries;
    private readonly List<string> _originals;
    private int? _maxEntries;

    private void ApplyLimit()
    {
        if (_maxEntries is null || _maxEntries < 0)
        {
            return;
        }

        if (_maxEntries == 0)
        {
            Clear();
            return;
        }

        while (_entries.Count > _maxEntries.Value)
        {
            _entries.RemoveAt(0);
            _originals.RemoveAt(0);
        }
    }
    #endregion
}
