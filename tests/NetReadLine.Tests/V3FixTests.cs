using NetReadLine;
using Xunit;

namespace NetReadLine.Tests;

public sealed class V3FixTests
{
    [Fact]
    public void V3Fix1_ViChangeTo_CwKeepsTrailingSpaceAndRedoRepeats()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('c'), Keys.Char('w'));
        terminal.EnqueueText("to");
        terminal.Enqueue(Keys.Esc(), Keys.Char('w'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("to to three", editor.ReadLine(""));
    }

    [Fact]
    public void V3Fix2_ViOperatorCount_MultipliesAndAppliesToChangeAndYank()
    {
        const string line = "one two three four five six seven";
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText(line);
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('2'), Keys.Char('c'), Keys.Char('2'), Keys.Char('w'), Keys.Char('X'), Keys.Esc(), Keys.Enter());
        Assert.Equal("X five six seven", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal2.EnqueueText(line);
        terminal2.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('2'), Keys.Char('y'), Keys.Char('3'), Keys.Char('w'), Keys.Char('P'), Keys.Enter());
        Assert.Equal("one two three four five six one two three four five six seven", editor2.ReadLine(""));

        var (editor3, terminal3) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal3.EnqueueText(line);
        terminal3.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('y'), Keys.Char('2'), Keys.Char('x'), Keys.Enter());
        Assert.Equal(line, editor3.ReadLine(""));
        Assert.True(terminal3.BeepCount > 0);
    }

    [Fact]
    public void V3Fix3_UniversalArgument_MinusAfterDigitEndsArgument()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindKey("\"\\C-t\"", "universal-argument");
        terminal.EnqueueText("ab");
        terminal.Enqueue(Keys.Ctrl('t'), Keys.Char('2'), Keys.Char('-'), Keys.Enter());
        Assert.Equal("ab--", editor.ReadLine(""));
    }

    [Fact]
    public void V3Fix4_CompletionPrefixDisplayLength_FileNamesAndLimitBelowThree()
    {
        var root = Directory.GetCurrentDirectory();
        var folder = "nrlv3" + Guid.NewGuid().ToString("N")[..8];
        var dir = Path.Combine(root, folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "abcd1"), "x");
        File.WriteAllText(Path.Combine(dir, "abcd2"), "x");
        File.WriteAllText(Path.Combine(dir, "ab1"), "x");
        File.WriteAllText(Path.Combine(dir, "ab2"), "x");
        try
        {
            var (editor, terminal) = EditorHarness.Create();
            editor.SetVariable("completion-prefix-display-length", "1");
            terminal.EnqueueText(folder + "/abcd");
            terminal.Enqueue(Keys.Meta('?'), Keys.Enter());
            Assert.Equal(folder + "/abcd", editor.ReadLine(""));
            Assert.Contains(folder + "/...1", terminal.Output);
            Assert.Contains(folder + "/...2", terminal.Output);

            var (editor2, terminal2) = EditorHarness.Create();
            editor2.SetVariable("completion-prefix-display-length", "1");
            terminal2.EnqueueText(folder + "/ab");
            terminal2.Enqueue(Keys.Meta('?'), Keys.Enter());
            Assert.Equal(folder + "/ab", editor2.ReadLine(""));
            Assert.Contains(folder + "/ab1", terminal2.Output);
            Assert.Contains(folder + "/ab2", terminal2.Output);
            Assert.DoesNotContain(folder + "/...1", terminal2.Output);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void V3Fix5_CountedKill_IsOneUndoStepIncludingBackwardKill()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Meta('2'), Keys.MetaBackspace(), Keys.Ctrl('_'), Keys.Enter());
        Assert.Equal("one two three", editor.ReadLine(""));
    }

    [Fact]
    public void V3Fix6_BindKeyAndBindMacro_StayInCurrentModeKeymap()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindKey("\"\\C-t\"", "unix-line-discard");
        editor.BindMacro("\"\\C-o\"", "emacs-macro");
        editor.BindMacro("\"\\M-z\"", "meta-macro");
        terminal.Enqueue(Keys.MetaCtrl('j'), Keys.Ctrl('t'), Keys.Ctrl('o'), Keys.Enter());
        Assert.Equal("", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.BindMacro("\"\\C-o\"", "emacs-macro");
        terminal2.Enqueue(Keys.MetaCtrl('j'), Keys.Esc(), Keys.Ctrl('o'), Keys.Enter());
        Assert.Equal("", editor2.ReadLine(""));

        var (editor3, terminal3) = EditorHarness.Create(mode: EditingMode.Vi);
        editor3.BindKey("\"\\C-t\"", "unix-line-discard");
        editor3.BindMacro("\"\\C-o\"", "vi-macro");
        terminal3.Enqueue(Keys.Ctrl('o'), Keys.Enter());
        Assert.Equal("vi-macro", editor3.ReadLine(""));

        var (editor4, terminal4) = EditorHarness.Create(mode: EditingMode.Vi);
        editor4.BindMacro("\"\\C-o\"", "vi-macro");
        terminal4.Enqueue(Keys.Esc(), Keys.Ctrl('o'), Keys.Enter());
        Assert.Equal("", editor4.ReadLine(""));

        var (editor5, terminal5) = EditorHarness.Create();
        editor5.BindMacro("\"\\M-z\"", "meta-macro");
        terminal5.Enqueue(Keys.Meta('z'), Keys.Enter());
        Assert.Equal("meta-macro", editor5.ReadLine(""));
        terminal5.Enqueue(Keys.MetaCtrl('j'), Keys.Meta('z'), Keys.Enter());
        Assert.Equal("", editor5.ReadLine(""));
    }

    [Fact]
    public void V3Fix7_MalformedBindSequences_ThrowAndLeaveExistingBindings()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindMacro("\"\\C-t\"", "keep");
        foreach (var bad in new[] { "", "\"abc", "NoSuchKey", "\"\"" })
        {
            Assert.Throws<ArgumentException>(() => editor.BindKey(bad, "abort"));
            Assert.Throws<ArgumentException>(() => editor.BindMacro(bad, "nope"));
        }

        Assert.Throws<ArgumentNullException>(() => editor.BindKey(null!, "abort"));
        Assert.Throws<ArgumentNullException>(() => editor.BindMacro("\"\\C-t\"", null!));
        terminal.Enqueue(Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("keep", editor.ReadLine(""));
    }

    [Fact]
    public void V3Fix8_BindReplay_UsesKeymapOfModeAtBindTime()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-v3fix8-" + Guid.NewGuid().ToString("N") + ".rc");
        File.WriteAllText(path, "set editing-mode vi\n");
        try
        {
            var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: path);
            editor.BindMacro("\"\\C-t\"", "from-emacs");
            terminal.Enqueue(Keys.Ctrl('t'), Keys.Enter());
            Assert.Equal("", editor.ReadLine("> "));
            Assert.Equal(EditingMode.Vi, editor.EditingMode);
            editor.EditingMode = EditingMode.Emacs;
            terminal.Enqueue(Keys.Ctrl('t'), Keys.Enter());
            Assert.Equal("from-emacs", editor.ReadLine("> "));

            File.WriteAllText(path, "set editing-mode emacs\n");
            var (editor2, terminal2) = EditorHarness.Create(loadInit: true, mode: EditingMode.Vi, initFile: path);
            editor2.BindMacro("\"\\C-t\"", "from-vi");
            terminal2.Enqueue(Keys.Ctrl('t'), Keys.Enter());
            Assert.Equal("", editor2.ReadLine("> "));
            Assert.Equal(EditingMode.Emacs, editor2.EditingMode);
            editor2.EditingMode = EditingMode.Vi;
            terminal2.Enqueue(Keys.Ctrl('t'), Keys.Enter());
            Assert.Equal("from-vi", editor2.ReadLine("> "));

            var (editor3, terminal3) = EditorHarness.Create(loadInit: true, initFile: path);
            editor3.BindMacro("\"\\C-t\"", "from-emacs");
            terminal3.Enqueue(Keys.Enter());
            editor3.ReadLine("> ");
            File.WriteAllText(path, "set editing-mode vi\nset bell-style none\n");
            editor3.ReadInitFile();
            Assert.Equal(EditingMode.Vi, editor3.EditingMode);
            terminal3.Enqueue(Keys.Ctrl('t'), Keys.Enter());
            Assert.Equal("", editor3.ReadLine("> "));
            editor3.EditingMode = EditingMode.Emacs;
            terminal3.Enqueue(Keys.Ctrl('t'), Keys.Enter());
            Assert.Equal("from-emacs", editor3.ReadLine("> "));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void V3Fix9_NullCompletionHandler_IsNoMatches()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.CompletionHandler = (_, _, _) => null!;
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Tab(), Keys.Enter());
        Assert.Equal("abc", editor.ReadLine(""));
        Assert.True(terminal.BeepCount > 0);

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.CompletionHandler = (_, _, _) => null!;
        terminal2.EnqueueText("abc");
        terminal2.Enqueue(Keys.Meta('?'), Keys.Enter());
        Assert.Equal("abc", editor2.ReadLine(""));
        Assert.True(terminal2.BeepCount > 0);
    }

    [Fact]
    public void V3Fix10_PrintLastKbdMacro_WritesInputrcFormWithoutQuotes()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindKey("\"\\C-t\"", "print-last-kbd-macro");
        terminal.Enqueue(Keys.Ctrl('x'), Keys.Char('('));
        terminal.EnqueueText("a\\");
        terminal.Enqueue(Keys.Char('"'), Keys.Meta('f'), Keys.Esc(), Keys.Char('b'), Keys.Ctrl('a'));
        terminal.Enqueue(new KeyStroke('\u007f', ConsoleKey.None, 0));
        terminal.Enqueue(Keys.Ctrl('x'), Keys.Char(')'), Keys.Ctrl('t'), Keys.Enter());
        editor.ReadLine("");
        var output = terminal.Output.Replace("\r", "");
        Assert.Contains("a\\\\\\\"\\M-f\\eb\\C-a\\C-?", output);
        Assert.DoesNotContain("\"a\\\\\\\"\\M-f", output);
    }

    [Fact]
    public void V3Fix11_ReRead_KeepsHistorySizeVariableAndLimit()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-v3fix11-" + Guid.NewGuid().ToString("N") + ".rc");
        File.WriteAllText(path, "set history-size 2\n");
        try
        {
            var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: path);
            terminal.Enqueue(Keys.Enter());
            editor.ReadLine("> ");
            Assert.Equal(2, editor.History.MaxEntries);
            Assert.Equal("2", editor.GetVariable("history-size"));

            File.WriteAllText(path, "set bell-style none\n");
            editor.ReadInitFile();
            Assert.Equal(2, editor.History.MaxEntries);
            Assert.Equal("2", editor.GetVariable("history-size"));

            var (editor2, terminal2) = EditorHarness.Create(loadInit: true, initFile: path);
            editor2.History.MaxEntries = 3;
            terminal2.Enqueue(Keys.Enter());
            editor2.ReadLine("> ");
            File.WriteAllText(path, "set bell-style audible\n");
            editor2.ReadInitFile();
            Assert.Equal(3, editor2.History.MaxEntries);
            Assert.Equal("3", editor2.GetVariable("history-size"));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
