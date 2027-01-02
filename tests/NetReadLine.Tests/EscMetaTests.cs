using NetReadLine;
using Xunit;

namespace NetReadLine.Tests;

/// <summary>
/// Regression tests for Esc as the Meta prefix of digit-argument (FR-2 rule 2, FR-10 rule 1).
/// </summary>
public sealed class EscMetaTests
{
    /// <summary>Esc 3 x RET inserts three x characters, matching Alt+3 x.</summary>
    [Fact]
    public void EscDigit_RepeatsSelfInsertLikeAltDigit()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.Enqueue(Keys.Esc(), Keys.Char('3'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("xxx", editor.ReadLine(""));

        var (editorAlt, terminalAlt) = EditorHarness.Create();
        terminalAlt.Enqueue(Keys.Meta('3'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("xxx", editorAlt.ReadLine(""));
    }

    /// <summary>Esc 1 Esc 2 x RET inserts twelve x characters, matching M-1 M-2 x.</summary>
    [Fact]
    public void EscDigit_AccumulatesMultiDigitArgumentLikeAltDigits()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.Enqueue(Keys.Esc(), Keys.Char('1'), Keys.Esc(), Keys.Char('2'), Keys.Char('x'), Keys.Enter());
        Assert.Equal(new string('x', 12), editor.ReadLine(""));

        var (editorAlt, terminalAlt) = EditorHarness.Create();
        terminalAlt.Enqueue(Keys.Meta('1'), Keys.Meta('2'), Keys.Char('x'), Keys.Enter());
        Assert.Equal(new string('x', 12), editorAlt.ReadLine(""));
    }

    /// <summary>Esc - C-d on abcdef at end of line, then X, matches M-- C-d and the T-57 C-u - C-d row.</summary>
    [Fact]
    public void EscMinus_NegativeDeleteCharLikeAltMinus()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abcdef");
        terminal.Enqueue(Keys.Esc(), Keys.Char('-'), Keys.Ctrl('d'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("abcdeX", editor.ReadLine(""));

        var (editorAlt, terminalAlt) = EditorHarness.Create();
        terminalAlt.EnqueueText("abcdef");
        terminalAlt.Enqueue(Keys.Meta('-'), Keys.Ctrl('d'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("abcdeX", editorAlt.ReadLine(""));
    }

    /// <summary>abcdef, Home, Esc 3 C-d, RET returns def, matching the T-30 M-3 C-d row.</summary>
    [Fact]
    public void EscDigit_CountedDeleteCharLikeAltDigit()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abcdef");
        terminal.Enqueue(Keys.Home(), Keys.Esc(), Keys.Char('3'), Keys.Ctrl('d'), Keys.Enter());
        Assert.Equal("def", editor.ReadLine(""));
    }

    /// <summary>Vi insert-mode Esc still switches to command mode.</summary>
    [Fact]
    public void ViInsertEsc_StillEntersCommandMode()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("bc", editor.ReadLine(""));
    }

    /// <summary>Esc d is M-d, so consecutive Esc kills join like Alt kills.</summary>
    [Fact]
    public void EscMetaKill_ConsecutiveKillsMatchAltForm()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Home(), Keys.Esc(), Keys.Char('d'), Keys.Esc(), Keys.Char('d'), Keys.Ctrl('y'), Keys.Enter());
        Assert.Equal("one two three", editor.ReadLine(""));
    }

    /// <summary>Esc y is M-y, so yank-pop still runs after yank.</summary>
    [Fact]
    public void EscMetaYankPop_RunsAfterYankLikeAltForm()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Ctrl('u'));
        terminal.EnqueueText("xyz");
        terminal.Enqueue(Keys.Ctrl('u'), Keys.Ctrl('y'), Keys.Esc(), Keys.Char('y'), Keys.Enter());
        Assert.Equal("abc", editor.ReadLine(""));
    }
}
