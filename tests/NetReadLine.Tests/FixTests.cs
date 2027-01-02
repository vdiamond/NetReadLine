using NetReadLine;
using Xunit;

namespace NetReadLine.Tests;

public sealed class FixTests
{
    [Fact]
    public void Fix1_MetaBackspace_AltBackspaceKillsWord()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two");
        terminal.Enqueue(Keys.MetaBackspace(), Keys.Enter());
        Assert.Equal("one ", editor.ReadLine(""));
    }

    [Fact]
    public void Fix1_MetaBackspace_EscThenBackspaceKillsWord()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two");
        terminal.Enqueue(Keys.Esc(), Keys.Backspace(), Keys.Enter());
        Assert.Equal("one ", editor.ReadLine(""));
    }

    [Fact]
    public void Fix1_MetaBackspace_MetaDeleteIsNotUnmodifiedDelete()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Home(), Keys.MetaDelete(), Keys.Enter());
        // Meta+Delete has no default binding, so the line stays unchanged and the bell rings.
        Assert.Equal("abc", editor.ReadLine(""));
        Assert.True(terminal.BeepCount > 0);
    }

    [Fact]
    public void Fix2_UniversalArgument_DigitsReplaceTimesFour()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindKey("\"\\C-u\"", "universal-argument");
        terminal.Enqueue(Keys.Ctrl('u'), Keys.Char('3'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("xxx", editor.ReadLine(""));
    }

    [Fact]
    public void Fix2_UniversalArgument_NoDigitsMultipliesByFour()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindKey("\"\\C-u\"", "universal-argument");
        terminal.Enqueue(Keys.Ctrl('u'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("xxxx", editor.ReadLine(""));
    }

    [Fact]
    public void Fix2_UniversalArgument_LeadingMinusMakesNegative()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindKey("\"\\C-u\"", "universal-argument");
        terminal.EnqueueText("abcd");
        terminal.Enqueue(Keys.Home(), Keys.Ctrl('u'), Keys.Char('-'), Keys.Char('2'), Keys.Delete(), Keys.Enter());
        // The minus and digit are argument keys, not inserted text. Negative delete-char at the start leaves the line.
        Assert.Equal("abcd", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.BindKey("\"\\C-u\"", "universal-argument");
        terminal2.EnqueueText("abcd");
        terminal2.Enqueue(Keys.Ctrl('u'), Keys.Char('-'), Keys.Ctrl('k'), Keys.Enter());
        Assert.Equal("", editor2.ReadLine(""));
    }

    [Fact]
    public void Fix3_NumericArgs_KillWordHonoursCount()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Home(), Keys.Meta('2'), Keys.Meta('d'), Keys.Enter());
        Assert.Equal(" three", editor.ReadLine(""));
    }

    [Fact]
    public void Fix3_NumericArgs_BackwardKillWordHonoursCount()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Meta('2'), Keys.MetaBackspace(), Keys.Enter());
        Assert.Equal("one ", editor.ReadLine(""));
    }

    [Fact]
    public void Fix3_NumericArgs_PreviousAndNextHistoryHonourCount()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.History.Add("one");
        editor.History.Add("two");
        editor.History.Add("three");
        terminal.Enqueue(Keys.Meta('2'), Keys.Up(), Keys.Enter());
        Assert.Equal("two", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.History.Add("one");
        editor2.History.Add("two");
        editor2.History.Add("three");
        terminal2.Enqueue(Keys.Meta('3'), Keys.Up(), Keys.Meta('2'), Keys.Down(), Keys.Enter());
        Assert.Equal("three", editor2.ReadLine(""));
    }

    [Fact]
    public void Fix3_NumericArgs_NegativeHistoryCountReverses()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.History.Add("one");
        editor.History.Add("two");
        editor.History.Add("three");
        terminal.EnqueueText("draft");
        terminal.Enqueue(Keys.Up(), Keys.Meta('-'), Keys.Up(), Keys.Enter());
        Assert.Equal("draft", editor.ReadLine(""));
    }

    [Fact]
    public void Fix3_NumericArgs_UnixWordRuboutHonoursCount()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Meta('2'), Keys.Ctrl('w'), Keys.Enter());
        Assert.Equal("one ", editor.ReadLine(""));
    }

    [Fact]
    public void Fix4_ViRedo_RepeatsDeleteAndHonoursCount()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("abcd");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('x'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("cd", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal2.EnqueueText("abcd");
        terminal2.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('x'), Keys.Char('2'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("d", editor2.ReadLine(""));
    }

    [Fact]
    public void Fix4_ViRedo_RepeatsInsertedText()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("ab");
        terminal.Enqueue(Keys.Esc(), Keys.Char('A'), Keys.Char('X'), Keys.Esc(), Keys.Char('.'), Keys.Enter());
        Assert.Equal("abXX", editor.ReadLine(""));
    }

    [Fact]
    public void Fix4_ViRedo_RepeatsChangeIncludingInsertedText()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("abcd");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('c'), Keys.Char('l'), Keys.Char('Z'), Keys.Esc(), Keys.Char('l'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("ZZcd", editor.ReadLine(""));
    }

    [Fact]
    public void Fix4_ViRedo_RepeatsChangeCharPutAndReplace()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("abcd");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('r'), Keys.Char('Z'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("ZZcd", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal2.EnqueueText("abcd");
        terminal2.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('x'), Keys.Char('P'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("aabcd", editor2.ReadLine(""));
    }

    [Fact]
    public void B1_ViDeleteDot_InvalidMotionBellsAndDoesNotCrash()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("one two");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('d'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("one two", editor.ReadLine(""));
        Assert.True(terminal.BeepCount > 0);
    }

    [Fact]
    public void B1_ViDeleteDDot_RepeatsDeleteToEolWithoutCrash()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("one two");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('l'), Keys.Char('D'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("", editor.ReadLine(""));
    }

    [Fact]
    public void Fix15_ViDeleteChangeToEol_D_C_dD()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("one two");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('D'), Keys.Enter());
        Assert.Equal("", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal2.EnqueueText("one two");
        terminal2.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('C'), Keys.Char('X'), Keys.Esc(), Keys.Enter());
        Assert.Equal("X", editor2.ReadLine(""));

        var (editor3, terminal3) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal3.EnqueueText("one two");
        terminal3.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('d'), Keys.Char('D'), Keys.Enter());
        Assert.Equal("", editor3.ReadLine(""));

        var (editor4, terminal4) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal4.EnqueueText("abcd");
        terminal4.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('l'), Keys.Char('C'), Keys.Char('Z'), Keys.Esc(), Keys.Char('.'), Keys.Enter());
        Assert.Equal("aZ", editor4.ReadLine(""));
    }

    [Fact]
    public void Fix15_ViRedo_RepeatsCwIncludingInsertedText()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('c'), Keys.Char('w'));
        terminal.EnqueueText("to");
        terminal.Enqueue(Keys.Esc(), Keys.Char('w'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("to to three", editor.ReadLine(""));
    }

    [Fact]
    public void Fix5_SkipCompletedText_DoesNotDuplicateSuffix()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.SetVariable("skip-completed-text", "on");
        editor.CompletionHandler = (_, _, _) => ["abcdef"];
        terminal.EnqueueText("abcdef");
        terminal.Enqueue(Keys.Left(), Keys.Left(), Keys.Left(), Keys.Tab(), Keys.Enter());
        Assert.Equal("abcdef ", editor.ReadLine(""));
    }

    [Fact]
    public void Fix6_CompletionPrefixDisplayLength_ShowsEllipsis()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.SetVariable("completion-prefix-display-length", "3");
        editor.CompletionHandler = (_, _, _) => ["prefix-apple", "prefix-apricot"];
        terminal.EnqueueText("prefix-ap");
        terminal.Enqueue(Keys.Tab(), Keys.Tab(), Keys.Enter());
        Assert.Equal("prefix-ap", editor.ReadLine(""));
        Assert.Contains("...ple", terminal.Output);
        Assert.Contains("...ricot", terminal.Output);
        Assert.DoesNotContain("prefix-apple", terminal.Output);
    }

    [Fact]
    public void Fix7_BindReplay_DoesNotOverrideInitEditingMode()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-fix7-" + Guid.NewGuid().ToString("N") + ".rc");
        File.WriteAllText(path, "set editing-mode vi\n");
        var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: path);
        editor.BindMacro("\"\\C-t\"", "zz");
        terminal.Enqueue(Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("", editor.ReadLine("> "));
        Assert.Equal(EditingMode.Vi, editor.EditingMode);
        editor.EditingMode = EditingMode.Emacs;
        terminal.Enqueue(Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("zz", editor.ReadLine("> "));
        Assert.Equal(EditingMode.Emacs, editor.EditingMode);
    }

    [Fact]
    public void Fix8_LoadHistory_MaxEntriesZeroReturnsZero()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-fix8-" + Guid.NewGuid().ToString("N") + ".hist");
        File.WriteAllLines(path, ["one", "two"]);
        try
        {
            var history = new History { MaxEntries = 0 };
            Assert.Equal(0, history.LoadHistory(path));
            Assert.Equal(0, history.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
