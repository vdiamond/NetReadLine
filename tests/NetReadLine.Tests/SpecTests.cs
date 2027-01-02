using System.Diagnostics;
using System.Reflection;
using System.Text;
using NetReadLine;
using Xunit;

namespace NetReadLine.Tests;

public sealed class SpecTests
{
    [Fact]
    public void T_1()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Enter());
        var result = editor.ReadLine("> ");
        Assert.Equal("abc", result);
        Assert.StartsWith("> ", terminal.Output);

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.Enqueue(Keys.Enter());
        Assert.Equal("", editor2.ReadLine("> "));
    }

    [Fact]
    public void T_2()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.Enqueue(Keys.Ctrl('d'));
        Assert.Null(editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.EnqueueText("ab");
        terminal2.Enqueue(Keys.Ctrl('a'), Keys.Ctrl('d'), Keys.Enter());
        Assert.Equal("b", editor2.ReadLine(""));
    }

    [Fact]
    public void T_3()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.Enqueue(Keys.Ctrl('q'), Keys.Enter(), Keys.Char('x'), Keys.Enter());
        Assert.Equal("\nx", editor.ReadLine(""));
    }

    [Fact]
    public void T_4()
    {
        var terminal = new FakeTerminal(interactive: false);
        terminal.PlainLines.Enqueue("hello");
        terminal.PlainLines.Enqueue(null);
        var editor = new ReadLineEditor(new ReadLineOptions { LoadInitFile = false }, terminal);
        Assert.Equal("hello", editor.ReadLine("p"));
        Assert.Equal(0, terminal.ReadKeyCalls);
        Assert.Null(editor.ReadLine("p"));

        var terminalTab = new FakeTerminal(interactive: false);
        terminalTab.PlainLines.Enqueue("a\tb");
        var editorTab = new ReadLineEditor(new ReadLineOptions { LoadInitFile = false }, terminalTab);
        Assert.Equal("a\tb", editorTab.ReadLine(""));

        var host = HostPath();
        var first = RunHost(host, "t4", "one\r\ntwo\nlast");
        Assert.Equal(["one", "two", "last", "NULL"], first);
        var second = RunHost(host, "t4", "one\r\n");
        Assert.Equal(["one", "NULL"], second);
    }

    [Fact]
    public void T_5()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Left(), Keys.Left(), Keys.Char('X'), Keys.Enter());
        Assert.Equal("aXbc", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.Enqueue(Keys.Home(), Keys.Char('Z'), Keys.End(), Keys.Char('Y'), Keys.Enter());
        // start from previous result is a new editor; type nothing first then Home Z End Y on empty? Spec: Home, Z, End, Y after first sequence.
        // Re-run combined as the spec continues from the edited line. Use one call:
        var (editor3, terminal3) = EditorHarness.Create();
        terminal3.EnqueueText("abc");
        terminal3.Enqueue(Keys.Left(), Keys.Left(), Keys.Char('X'));
        terminal3.Enqueue(Keys.Home(), Keys.Char('Z'), Keys.End(), Keys.Char('Y'), Keys.Enter());
        Assert.Equal("ZaXbcY", editor3.ReadLine(""));
        _ = editor2;
    }

    [Fact]
    public void T_6()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Esc(), Keys.Char('b'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("Xabc", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.EnqueueText("abc");
        terminal2.Enqueue(Keys.Meta('b'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("Xabc", editor2.ReadLine(""));
    }

    [Fact]
    public void T_7()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.Enqueue(Keys.Char('e'), Keys.Char('\u0301'), Keys.Backspace(), Keys.Char('x'), Keys.Enter());
        Assert.Equal("x", editor.ReadLine(""));
    }

    [Fact]
    public void T_8()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindMacro("\"\\e[Z\"", "A");
        editor.BindMacro("\"\\e\"", "B");
        terminal.HoldKeysForTimeout = true;
        terminal.Enqueue(Keys.Esc());
        terminal.Enqueue(Keys.Enter());
        Assert.Equal("B", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.BindMacro("\"\\e[Z\"", "A");
        editor2.BindMacro("\"\\e\"", "B");
        terminal2.Enqueue(Keys.Esc(), Keys.Char('['), Keys.Char('Z'), Keys.Enter());
        Assert.Equal("A", editor2.ReadLine(""));
    }

    [Fact]
    public void T_9()
    {
        var (editor, terminal) = EditorHarness.Create(width: 10, height: 24);
        terminal.EnqueueText("123456789012345");
        terminal.Enqueue(Keys.Enter());
        editor.ReadLine("> ");
        Assert.True(terminal.MaxCursorTop >= 1);
    }

    [Fact]
    public void T_10()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("ab");
        terminal.Enqueue(Keys.Ctrl('l'), Keys.Enter());
        editor.ReadLine("> ");
        Assert.True(terminal.Cleared);

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.EnqueueText("ab");
        terminal2.Enqueue(Keys.Meta('3'), Keys.Ctrl('l'), Keys.Enter());
        editor2.ReadLine("> ");
        Assert.False(terminal2.Cleared);
    }

    [Fact]
    public void T_11()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.SetVariable("show-mode-in-prompt", "on");
        terminal.Enqueue(Keys.Enter());
        editor.ReadLine("> ");
        Assert.Contains("@", terminal.Output);

        var (editor2, terminal2) = EditorHarness.Create(mode: EditingMode.Vi);
        editor2.SetVariable("show-mode-in-prompt", "on");
        terminal2.Enqueue(Keys.Enter());
        editor2.ReadLine("> ");
        Assert.Contains("(ins)", terminal2.Output);

        var (editor3, terminal3) = EditorHarness.Create(mode: EditingMode.Vi);
        editor3.SetVariable("show-mode-in-prompt", "on");
        terminal3.Enqueue(Keys.Esc(), Keys.Enter());
        editor3.ReadLine("> ");
        Assert.Contains("(cmd)", terminal3.Output);
    }

    [Fact]
    public void T_12()
    {
        var path = WriteTemp("set editing-mode vi\n");
        var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: path);
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("bc", editor.ReadLine(""));
    }

    [Fact]
    public void T_13()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.Enqueue(Keys.MetaCtrl('j'));
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Esc(), Keys.Ctrl('e'), Keys.Ctrl('a'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("Xabc", editor.ReadLine(""));
    }

    [Fact]
    public void T_14()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Ctrl('a'), Keys.Meta('f'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("oneX two three", editor.ReadLine(""));
    }

    [Fact]
    public void T_15()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abcd");
        terminal.Enqueue(Keys.Ctrl('a'), Keys.Ctrl(']'), Keys.Char('c'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("abXcd", editor.ReadLine(""));
    }

    [Fact]
    public void T_16()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abcd");
        terminal.Enqueue(Keys.Ctrl('b'), Keys.Ctrl('@'), Keys.Ctrl('a'), Keys.Ctrl('x'), Keys.Ctrl('x'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("abcXd", editor.ReadLine(""));
    }

    [Fact]
    public void T_17()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one");
        terminal.Enqueue(Keys.Enter());
        Assert.Equal("one", editor.ReadLine(""));
        terminal.EnqueueText("two");
        terminal.Enqueue(Keys.Enter());
        Assert.Equal("two", editor.ReadLine(""));

        terminal.Enqueue(Keys.Up(), Keys.Enter());
        Assert.Equal("two", editor.ReadLine(""));

        var (editorB, terminalB) = EditorHarness.Create();
        terminalB.EnqueueText("one");
        terminalB.Enqueue(Keys.Enter());
        editorB.ReadLine("");
        terminalB.EnqueueText("two");
        terminalB.Enqueue(Keys.Enter());
        editorB.ReadLine("");
        terminalB.Enqueue(Keys.Up(), Keys.Up(), Keys.Enter());
        Assert.Equal("one", editorB.ReadLine(""));

        var (editorC, terminalC) = EditorHarness.Create();
        terminalC.EnqueueText("one");
        terminalC.Enqueue(Keys.Enter());
        editorC.ReadLine("");
        terminalC.EnqueueText("two");
        terminalC.Enqueue(Keys.Enter());
        editorC.ReadLine("");
        terminalC.Enqueue(Keys.Up(), Keys.Up(), Keys.Down(), Keys.Enter());
        Assert.Equal("two", editorC.ReadLine(""));

        var (editorD, terminalD) = EditorHarness.Create();
        terminalD.EnqueueText("one");
        terminalD.Enqueue(Keys.Enter());
        editorD.ReadLine("");
        terminalD.EnqueueText("two");
        terminalD.Enqueue(Keys.Enter());
        editorD.ReadLine("");
        terminalD.EnqueueText("typed");
        terminalD.Enqueue(Keys.Up(), Keys.Down(), Keys.Enter());
        Assert.Equal("typed", editorD.ReadLine(""));
    }

    [Fact]
    public void T_18()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.SetVariable("history-size", "2");
        foreach (var line in new[] { "a", "b", "c" })
        {
            terminal.EnqueueText(line);
            terminal.Enqueue(Keys.Enter());
            editor.ReadLine("");
        }

        Assert.Equal(["b", "c"], editor.History.Entries);

        var (editor2, _) = EditorHarness.Create();
        editor2.SetVariable("history-size", "nope");
        Assert.Equal(500, editor2.History.MaxEntries);
    }

    [Fact]
    public void T_19()
    {
        var (editor, _) = EditorHarness.Create();
        editor.History.Add("one");
        editor.History.Add("two");
        var path = Path.Combine(Path.GetTempPath(), "nrl-hist-" + Guid.NewGuid().ToString("N"));
        editor.History.SaveHistory(path);
        editor.History.Clear();
        Assert.Equal(2, editor.History.LoadHistory(path));
        Assert.Equal(["one", "two"], editor.History.Entries);
        Assert.Equal(0, editor.History.LoadHistory(path + ".missing"));
        File.Delete(path);
        Assert.Throws<ArgumentNullException>(() => editor.History.LoadHistory(null!));
        Assert.Throws<ArgumentNullException>(() => editor.History.SaveHistory(null!));
    }

    [Fact]
    public void T_20()
    {
        string Insert(params KeyStroke[] keys)
        {
            var (ed, term) = EditorHarness.Create();
            ed.History.Add("git commit -m x");
            term.Enqueue(keys);
            term.Enqueue(Keys.Enter());
            return ed.ReadLine("")!;
        }

        Assert.Equal("x", Insert(Keys.Meta('.')));
        Assert.Equal("commit", Insert(Keys.Meta('1'), Keys.MetaCtrl('y')));
        Assert.Equal("-m", Insert(Keys.Meta('2'), Keys.MetaCtrl('y')));
        Assert.Equal("git", Insert(Keys.Meta('0'), Keys.MetaCtrl('y')));
        Assert.Equal("commit", Insert(Keys.MetaCtrl('y')));
        Assert.Equal("-m", Insert(Keys.Meta('-'), Keys.Meta('1'), Keys.MetaCtrl('y')));

        void BellLeaves(params KeyStroke[] keys)
        {
            var (ed, term) = EditorHarness.Create();
            ed.History.Add("git commit -m x");
            term.EnqueueText("abc");
            term.Enqueue(keys);
            term.Enqueue(Keys.Enter());
            Assert.Equal("abc", ed.ReadLine(""));
            Assert.True(term.BeepCount > 0);
        }

        BellLeaves(Keys.Meta('4'), Keys.MetaCtrl('y'));
        BellLeaves(Keys.Meta('9'), Keys.MetaCtrl('y'));
        BellLeaves(Keys.Meta('-'), Keys.Meta('5'), Keys.MetaCtrl('y'));

        var (empty, termEmpty) = EditorHarness.Create();
        termEmpty.EnqueueText("abc");
        termEmpty.Enqueue(Keys.MetaCtrl('y'), Keys.Enter());
        Assert.Equal("abc", empty.ReadLine(""));
        Assert.True(termEmpty.BeepCount > 0);
    }

    [Fact]
    public void T_21()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.History.Add("alpha");
        editor.History.Add("beta");
        terminal.Enqueue(Keys.Ctrl('r'), Keys.Char('l'), Keys.Enter());
        Assert.Equal("alpha", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.History.Add("alpha");
        editor2.History.Add("beta");
        terminal2.EnqueueText("keep");
        terminal2.Enqueue(Keys.Ctrl('r'), Keys.Char('a'), Keys.Ctrl('g'), Keys.Enter());
        Assert.Equal("keep", editor2.ReadLine(""));
    }

    [Fact]
    public void T_22()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.SetVariable("search-ignore-case", "on");
        editor.History.Add("Alpha");
        terminal.Enqueue(Keys.Ctrl('r'), Keys.Char('a'), Keys.Enter());
        Assert.Equal("Alpha", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.SetVariable("search-ignore-case", "off");
        editor2.History.Add("Alpha");
        terminal2.Enqueue(Keys.Ctrl('r'), Keys.Char('a'), Keys.Enter());
        Assert.Equal("Alpha", editor2.ReadLine(""));

        var (editor3, terminal3) = EditorHarness.Create();
        editor3.SetVariable("search-ignore-case", "off");
        editor3.History.Add("Alpha");
        terminal3.EnqueueText("keep");
        terminal3.Enqueue(Keys.Ctrl('r'), Keys.Char('z'), Keys.Enter());
        Assert.Equal("keep", editor3.ReadLine(""));
        Assert.True(terminal3.BeepCount > 0);
    }

    [Fact]
    public void T_23()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.History.Add("alpha");
        editor.History.Add("beta");
        terminal.Enqueue(Keys.Meta('p'), Keys.Char('e'), Keys.Char('t'), Keys.Enter(), Keys.Enter());
        Assert.Equal("beta", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.History.Add("alpha");
        editor2.History.Add("beta");
        terminal2.EnqueueText("be");
        terminal2.Enqueue(Keys.PageUp(), Keys.Enter());
        Assert.Equal("beta", editor2.ReadLine(""));
    }

    [Fact]
    public void T_24()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abdc");
        terminal.Enqueue(Keys.Left(), Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("abcd", editor.ReadLine(""));
    }

    [Fact]
    public void T_25()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("hello world");
        terminal.Enqueue(Keys.Ctrl('a'), Keys.Meta('c'), Keys.Enter());
        Assert.Equal("Hello world", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.EnqueueText("hello");
        terminal2.Enqueue(Keys.Ctrl('a'), Keys.Meta('u'), Keys.Enter());
        Assert.Equal("HELLO", editor2.ReadLine(""));

        var (editor3, terminal3) = EditorHarness.Create();
        terminal3.EnqueueText("HELLO");
        terminal3.Enqueue(Keys.Ctrl('a'), Keys.Meta('l'), Keys.Enter());
        Assert.Equal("hello", editor3.ReadLine(""));
    }

    [Fact]
    public void T_26()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindKey("\"\\C-xo\"", "overwrite-mode");
        terminal.Enqueue(Keys.Ctrl('x'), Keys.Char('o'));
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Home(), Keys.Char('X'), Keys.Enter());
        Assert.Equal("Xbc", editor.ReadLine(""));
    }

    [Fact]
    public void T_27()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Home(), Keys.Meta('d'), Keys.Meta('d'), Keys.Ctrl('y'), Keys.Enter());
        Assert.Equal("one two three", editor.ReadLine(""));
    }

    [Fact]
    public void T_28()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Ctrl('u'));
        terminal.EnqueueText("xyz");
        terminal.Enqueue(Keys.Ctrl('u'), Keys.Ctrl('y'), Keys.Meta('y'), Keys.Enter());
        Assert.Equal("abc", editor.ReadLine(""));
    }

    [Fact]
    public void T_29()
    {
        var (editor, terminal) = EditorHarness.Create();
        for (var i = 0; i < 11; i++)
        {
            terminal.EnqueueText("k" + i);
            terminal.Enqueue(Keys.Ctrl('u'));
        }

        terminal.Enqueue(Keys.Ctrl('y'));
        for (var i = 0; i < 10; i++)
        {
            terminal.Enqueue(Keys.Meta('y'));
        }

        terminal.Enqueue(Keys.Enter());
        Assert.Equal("k10", editor.ReadLine(""));
    }

    [Fact]
    public void T_30()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.Enqueue(Keys.Meta('3'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("xxx", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.EnqueueText("abcdef");
        terminal2.Enqueue(Keys.Home(), Keys.Meta('3'), Keys.Ctrl('d'), Keys.Enter());
        Assert.Equal("def", editor2.ReadLine(""));
    }

    [Fact]
    public void T_31()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.CompletionHandler = (_, _, _) => ["apple", "apricot"];
        terminal.EnqueueText("ap");
        terminal.Enqueue(Keys.Tab(), Keys.Tab(), Keys.Enter());
        Assert.Equal("ap", editor.ReadLine(""));
        Assert.Contains("apple", terminal.Output);
        Assert.Contains("apricot", terminal.Output);
    }

    [Fact]
    public void T_32()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.CompletionHandler = (_, _, _) => ["apple"];
        terminal.EnqueueText("app");
        terminal.Enqueue(Keys.Tab(), Keys.Enter());
        Assert.Equal("apple ", editor.ReadLine(""));
    }

    [Fact]
    public void T_33()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nrl-comp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "readme.txt"), "x");
        Directory.CreateDirectory(Path.Combine(dir, "docs"));
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(dir);
            var (editor, terminal) = EditorHarness.Create();
            terminal.EnqueueText("re");
            terminal.Enqueue(Keys.Tab(), Keys.Enter());
            Assert.Equal("readme.txt ", editor.ReadLine(""));

            var (editor2, terminal2) = EditorHarness.Create();
            terminal2.EnqueueText("do");
            terminal2.Enqueue(Keys.Tab(), Keys.Enter());
            var expected = OperatingSystem.IsWindows() ? "docs\\" : "docs/";
            Assert.Equal(expected, editor2.ReadLine(""));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void T_34()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.CompletionHandler = (_, _, _) => ["aa", "ab"];
        editor.BindKey("\"\\C-i\"", "menu-complete");
        terminal.Enqueue(Keys.Char('a'), Keys.Tab());
        terminal.Enqueue(Keys.Enter());
        // inspect after first tab by accepting immediately
        Assert.Equal("aa", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.CompletionHandler = (_, _, _) => ["aa", "ab"];
        editor2.BindKey("\"\\C-i\"", "menu-complete");
        terminal2.Enqueue(Keys.Char('a'), Keys.Tab(), Keys.Tab(), Keys.Enter());
        Assert.Equal("ab", editor2.ReadLine(""));

        var (editor3, terminal3) = EditorHarness.Create();
        editor3.CompletionHandler = (_, _, _) => ["aa", "ab"];
        editor3.BindKey("\"\\C-i\"", "menu-complete");
        terminal3.Enqueue(Keys.Char('a'), Keys.Tab(), Keys.Tab(), Keys.Tab(), Keys.Enter());
        Assert.Equal("a", editor3.ReadLine(""));
    }

    [Fact]
    public void T_35()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.Enqueue(Keys.Ctrl('x'), Keys.Char('('), Keys.Char('a'), Keys.Char('b'), Keys.Ctrl('x'), Keys.Char(')'));
        terminal.Enqueue(Keys.Ctrl('x'), Keys.Char('e'), Keys.Enter());
        Assert.Equal("abab", editor.ReadLine(""));
    }

    [Fact]
    public void T_36()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Ctrl('_'), Keys.Enter());
        Assert.Equal("", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.EnqueueText("abc");
        terminal2.Enqueue(Keys.Ctrl('w'), Keys.Meta('r'), Keys.Enter());
        Assert.Equal("abc", editor2.ReadLine(""));
    }

    [Fact]
    public void T_37()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two");
        terminal.Enqueue(Keys.Meta('x'));
        terminal.EnqueueText("backward-word");
        terminal.Enqueue(Keys.Enter(), Keys.Char('X'), Keys.Enter());
        Assert.Equal("one Xtwo", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.Enqueue(Keys.Meta('x'));
        terminal2.EnqueueText("no-such-command");
        terminal2.Enqueue(Keys.Enter(), Keys.Enter());
        editor2.ReadLine("");
        Assert.True(terminal2.BeepCount > 0);
    }

    [Fact]
    public void T_38()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("hello world");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('d'), Keys.Char('w'), Keys.Enter());
        Assert.Equal("world", editor.ReadLine(""));

        var (e1, t1) = EditorHarness.Create(mode: EditingMode.Vi);
        e1.History.Add("git commit -m x");
        t1.Enqueue(Keys.Esc(), Keys.Char('_'), Keys.Enter());
        Assert.Equal(" x", e1.ReadLine(""));

        var (e2, t2) = EditorHarness.Create(mode: EditingMode.Vi);
        e2.History.Add("git commit -m x");
        t2.Enqueue(Keys.Esc(), Keys.Char('2'), Keys.Char('_'), Keys.Enter());
        Assert.Equal(" commit", e2.ReadLine(""));

        var (e3, t3) = EditorHarness.Create(mode: EditingMode.Vi);
        e3.History.Add("git commit -m x");
        t3.Enqueue(Keys.Esc(), Keys.Char('3'), Keys.Char('_'), Keys.Enter());
        Assert.Equal(" -m", e3.ReadLine(""));
    }

    [Fact]
    public void T_39()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('x'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("c", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal2.EnqueueText("abc");
        terminal2.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('x'), Keys.Char('.'), Keys.Char('u'), Keys.Enter());
        Assert.Equal("bc", editor2.ReadLine(""));
    }

    [Fact]
    public void T_40()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nrl-t40-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var include = Path.Combine(dir, "inc.rc");
        File.WriteAllText(include, "set comment-begin XX\n");
        var init = Path.Combine(dir, "init.rc");
        File.WriteAllText(init, """
            set editing-mode vi
            "\C-t": "zz"
            $if mode=vi
            set bell-style none
            $endif
            $include INCLUDE_PATH
            set not-a-real-variable on
            """.Replace("INCLUDE_PATH", include));

        var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: init);
        terminal.Enqueue(Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("zz", editor.ReadLine(""));
        Assert.Equal(EditingMode.Vi, editor.EditingMode);
        Assert.Equal("none", editor.GetVariable("bell-style"));
        Assert.Equal("XX", editor.GetVariable("comment-begin"));
        Assert.False(editor.SetVariable("not-a-real-variable", "on"));

        var home = Path.Combine(Path.GetTempPath(), "nrl-home-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home);
        var inputrc = Path.Combine(home, "from-inputrc.rc");
        File.WriteAllText(inputrc, "set editing-mode vi\nset comment-begin IN\n");
        File.WriteAllText(Path.Combine(home, ".inputrc"), "set comment-begin HOME\n");
        var output = RunHostEnv(HostPath(), "t40-inputrc", "", new Dictionary<string, string>
        {
            ["HOME"] = home,
            ["INPUTRC"] = inputrc,
        });
        Assert.Contains("Vi", output);
        Assert.Contains("IN", File.ReadAllText(inputrc));

        var folderA = Path.Combine(dir, "A");
        var folderB = Path.Combine(dir, "B");
        Directory.CreateDirectory(folderA);
        Directory.CreateDirectory(folderB);
        File.WriteAllText(Path.Combine(folderA, "extra.rc"), "set bell-style audible\n");
        File.WriteAllText(Path.Combine(folderB, "extra.rc"), "set bell-style none\n");
        var initA = Path.Combine(folderA, "main.rc");
        File.WriteAllText(initA, "$include extra.rc\n");
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(folderB);
            var (ed, term) = EditorHarness.Create(loadInit: true, initFile: initA);
            term.Enqueue(Keys.Enter());
            ed.ReadLine("");
            Assert.Equal("none", ed.GetVariable("bell-style"));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
        }

        var home2 = Path.Combine(Path.GetTempPath(), "nrl-home2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home2);
        File.WriteAllText(Path.Combine(home2, "x.rc"), "set comment-begin HH\n");
        File.WriteAllText(Path.Combine(home2, ".inputrc"), "$include ~/x.rc\n");
        var homeOut = RunHostEnv(HostPath(), "t40-home", "", new Dictionary<string, string> { ["HOME"] = home2 });
        Assert.Contains("HH", homeOut);
    }

    [Fact]
    public void T_41()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.History.Add("one");
        editor.History.Add("two");
        editor.History.Add("three");
        terminal.EnqueueText("draft");
        terminal.Enqueue(Keys.Meta('<'), Keys.Down(), Keys.Meta('>'), Keys.Up(), Keys.End());
        terminal.EnqueueText("-edited");
        terminal.Enqueue(Keys.Enter());
        Assert.Equal("three-edited", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create(mode: EditingMode.Vi);
        editor2.History.Add("one");
        editor2.History.Add("two");
        editor2.History.Add("three");
        terminal2.Enqueue(Keys.Up(), Keys.Esc(), Keys.Char('0'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("hree", editor2.ReadLine(""));
    }

    [Fact]
    public void T_42()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.History.Add("start");
        editor.History.Add("one-beta");
        editor.History.Add("two");
        editor.History.Add("three-beta");
        terminal.Enqueue(Keys.Ctrl('r'));
        terminal.EnqueueText("beta");
        terminal.Enqueue(Keys.End());
        terminal.EnqueueText("X");
        terminal.Enqueue(Keys.Enter());
        Assert.Equal("three-betaX", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.History.Add("start");
        editor2.History.Add("one-beta");
        editor2.History.Add("two");
        editor2.History.Add("three-beta");
        terminal2.Enqueue(Keys.Meta('<'), Keys.Ctrl('s'));
        terminal2.EnqueueText("beta");
        terminal2.Enqueue(Keys.Ctrl('s'), Keys.End());
        terminal2.EnqueueText("Y");
        terminal2.Enqueue(Keys.Enter());
        Assert.Equal("three-betaY", editor2.ReadLine(""));
    }

    [Fact]
    public void T_43()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.History.Add("start");
        editor.History.Add("one-beta");
        editor.History.Add("two");
        editor.History.Add("three-beta");
        terminal.Enqueue(Keys.Meta('p'));
        terminal.EnqueueText("beta");
        terminal.Enqueue(Keys.Enter(), Keys.End());
        terminal.EnqueueText("X");
        terminal.Enqueue(Keys.Enter());
        Assert.Equal("three-betaX", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.History.Add("start");
        editor2.History.Add("one-beta");
        editor2.History.Add("two");
        editor2.History.Add("three-beta");
        terminal2.Enqueue(Keys.Meta('<'), Keys.Meta('n'));
        terminal2.EnqueueText("beta");
        terminal2.Enqueue(Keys.Enter(), Keys.End());
        terminal2.EnqueueText("Y");
        terminal2.Enqueue(Keys.Enter());
        Assert.Equal("one-betaY", editor2.ReadLine(""));
    }

    [Fact]
    public void T_44()
    {
        var src = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "NetReadLine"));
        foreach (var file in Directory.GetFiles(src, "*.cs"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("TreatControlCAsInput", text);
            Assert.DoesNotContain("CancelKeyPress", text);
        }

        Assert.False(Console.TreatControlCAsInput);

        void Check(Action action)
        {
            action();
            Assert.False(Console.TreatControlCAsInput);
        }

        Check(() =>
        {
            var (editor, terminal) = EditorHarness.Create();
            terminal.Enqueue(Keys.Enter());
            editor.ReadLine("");
        });
        Check(() =>
        {
            var (editor, terminal) = EditorHarness.Create();
            editor.History.Add("alpha");
            terminal.Enqueue(Keys.Ctrl('r'), Keys.Char('a'), Keys.Enter());
            editor.ReadLine("");
        });
        Check(() =>
        {
            var (editor, terminal) = EditorHarness.Create();
            editor.History.Add("alpha");
            terminal.Enqueue(Keys.Meta('p'), Keys.Char('a'), Keys.Enter(), Keys.Enter());
            editor.ReadLine("");
        });
        Check(() =>
        {
            var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
            terminal.Enqueue(Keys.Enter());
            editor.ReadLine("");
        });
        Check(() =>
        {
            var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
            terminal.Enqueue(Keys.Esc(), Keys.Enter());
            editor.ReadLine("");
        });
        Check(() =>
        {
            var terminal = new FakeTerminal(interactive: false);
            terminal.PlainLines.Enqueue("x");
            var editor = new ReadLineEditor(new ReadLineOptions { LoadInitFile = false }, terminal);
            editor.ReadLine("");
        });
    }

    [Fact]
    public void T_45()
    {
        foreach (var text in new[] { "!!", "!1", "echo !$" })
        {
            var (editor, terminal) = EditorHarness.Create();
            editor.History.Add("ls");
            terminal.EnqueueText(text);
            terminal.Enqueue(Keys.Enter());
            Assert.Equal(text, editor.ReadLine(""));
            Assert.Equal(text, editor.History.Entries[^1]);
        }
    }

    [Fact]
    public void T_46()
    {
        var (editor, terminal) = EditorHarness.Create();
        Assert.True(editor.AddToHistory);
        terminal.EnqueueText("one");
        terminal.Enqueue(Keys.Enter());
        editor.ReadLine("");
        terminal.Enqueue(Keys.Enter());
        editor.ReadLine("");
        terminal.Enqueue(Keys.Ctrl('d'));
        Assert.Null(editor.ReadLine(""));
        Assert.Equal(["one"], editor.History.Entries);

        editor.AddToHistory = false;
        terminal.EnqueueText("two");
        terminal.Enqueue(Keys.Enter());
        Assert.Equal("two", editor.ReadLine(""));
        Assert.Equal(["one"], editor.History.Entries);
    }

    [Fact]
    public void T_47()
    {
        var home = Path.Combine(Path.GetTempPath(), "nrl-t47-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home);
        var branches = new List<string>();
        var etcExists = File.Exists("/etc/inputrc");

        File.WriteAllText(Path.Combine(home, ".inputrc"), "set comment-begin USER\n");
        var both = RunHostEnv(HostPath(), "t47", "", new Dictionary<string, string> { ["HOME"] = home, ["INPUTRC"] = "" });
        Assert.Contains("USER", both);
        branches.Add(etcExists ? "both-exist-user-wins" : "user-only");

        File.Delete(Path.Combine(home, ".inputrc"));
        var missing = RunHostEnv(HostPath(), "t47", "", new Dictionary<string, string> { ["HOME"] = home, ["INPUTRC"] = "" });
        if (etcExists)
        {
            Assert.DoesNotContain("USER", missing);
            branches.Add("user-missing-etc-read");
        }
        else
        {
            branches.Add("neither-exists");
        }

        File.WriteAllText(Path.Combine(home, ".inputrc"), "set comment-begin USER\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(home, ".inputrc"), UnixFileMode.None);
            try
            {
                var unreadable = RunHostEnv(HostPath(), "t47", "", new Dictionary<string, string> { ["HOME"] = home, ["INPUTRC"] = "" });
                if (etcExists)
                {
                    Assert.DoesNotContain("USER", unreadable);
                    branches.Add("user-unreadable-etc-read");
                }
            }
            finally
            {
                File.SetUnixFileMode(Path.Combine(home, ".inputrc"), UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }

        Assert.NotEmpty(branches);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "nrl-t47-branches.txt"), string.Join(",", branches) + ";etc=" + etcExists);
    }

    [Fact]
    public void T_48()
    {
        var type = typeof(ReadLineEditor);
        Assert.Equal("NetReadLine.ReadLineEditor", type.FullName);
        var read = type.GetMethod("ReadLine", [typeof(string)]);
        Assert.NotNull(read);
        Assert.Equal(typeof(string), read!.ReturnType);
        Assert.Null(type.GetMethod("ReadLineAsync"));
        var editor = new ReadLineEditor(new ReadLineOptions { LoadInitFile = false }, new FakeTerminal());
        foreach (var name in new[] { "export-completions", "bracketed-paste-begin", "skip-csi-sequence", "dump-functions", "dump-macros" })
        {
            Assert.Throws<ArgumentException>(() => editor.BindKey("\"x\"", name));
        }
    }

    [Fact]
    public void T_49()
    {
        var terminal = new TimingTerminal();
        var editor = new ReadLineEditor(new ReadLineOptions { LoadInitFile = false }, terminal);
        var unit = "abcdefgh漢 ";
        var line = string.Concat(Enumerable.Repeat(unit, 100));
        Assert.Equal(1000, line.Length);
        terminal.EnqueueText(line);
        var cycle = new KeyStroke[]
        {
            Keys.Home(), Keys.Right(), Keys.Ctrl('f'), Keys.Char('x'), Keys.Backspace(),
            Keys.End(), Keys.Left(), Keys.Ctrl('b'), Keys.Char('y'), Keys.Backspace(),
        };
        for (var i = 0; i < 10; i++)
        {
            terminal.Enqueue(cycle);
        }

        for (var i = 0; i < 100; i++)
        {
            terminal.Enqueue(cycle);
        }

        terminal.Enqueue(Keys.Enter());
        var result = editor.ReadLine("> ");
        Assert.Equal(line, result);
        var times = terminal.Times.OrderBy(t => t).ToArray();
        Assert.Equal(1000, times.Length);
        var p95 = times[949];
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "nrl-t49-p95.txt"), p95.ToString("F3"));
        Assert.True(p95 < 10.0, $"p95 was {p95} ms");
    }

    [Fact]
    public void T_50()
    {
        string? seenLine = null;
        var start = -1;
        var end = -1;
        var (editor, terminal) = EditorHarness.Create();
        editor.CompletionHandler = (line, wordStart, wordEnd) =>
        {
            seenLine = line;
            start = wordStart;
            end = wordEnd;
            return ["漢語"];
        };
        terminal.EnqueueText("😀 café");
        terminal.Enqueue(Keys.Tab(), Keys.Enter());
        Assert.Equal("😀 漢語 ", editor.ReadLine(""));
        Assert.Equal("😀 café", seenLine);
        Assert.Equal(3, start);
        Assert.Equal(7, end);
        Assert.Equal("café", seenLine![start..end]);

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.CompletionHandler = (line, wordStart, wordEnd) =>
        {
            start = wordStart;
            end = wordEnd;
            return [line[wordStart..wordEnd]];
        };
        terminal2.Enqueue(Keys.Char('e'), Keys.Char('\u0301'), Keys.Tab(), Keys.Enter());
        editor2.ReadLine("");
        Assert.Equal(0, start);
        Assert.Equal(2, end);

        var (editor3, terminal3) = EditorHarness.Create();
        editor3.CompletionHandler = (_, wordStart, wordEnd) =>
        {
            start = wordStart;
            end = wordEnd;
            return [];
        };
        terminal3.Enqueue(Keys.Tab(), Keys.Enter());
        editor3.ReadLine("");
        Assert.Equal(0, start);
        Assert.Equal(0, end);
    }

    [Fact]
    public void T_51()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-t51-" + Guid.NewGuid().ToString("N") + ".rc");
        var (editor, terminal) = EditorHarness.Create(loadInit: true, mode: EditingMode.Vi, initFile: path);
        Assert.Equal(EditingMode.Vi, editor.EditingMode);
        File.WriteAllText(path, "set editing-mode emacs\n\"\\C-t\": \"file\"\n");
        terminal.Enqueue(Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("file", editor.ReadLine("> "));
        Assert.StartsWith("> ", terminal.Output);
        Assert.Equal(EditingMode.Emacs, editor.EditingMode);

        File.WriteAllText(path, "set editing-mode vi\n\"\\C-t\": \"changed\"\n");
        terminal.Enqueue(Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("file", editor.ReadLine("> "));
        Assert.Equal(EditingMode.Emacs, editor.EditingMode);
    }

    [Fact]
    public void T_52()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-t52-" + Guid.NewGuid().ToString("N") + ".rc");
        File.WriteAllText(path, """
            set editing-mode vi
            set bell-style none
            set show-mode-in-prompt on
            "\C-t": "file"
            "\C-g": "fileg"
            """);

        var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: path);
        editor.BindMacro("\"\\C-t\"", "first");
        editor.BindMacro("\"\\C-t\"", "before");
        editor.SetVariable("bell-style", "audible");
        editor.EditingMode = EditingMode.Emacs;
        terminal.Enqueue(Keys.Ctrl('t'), Keys.Ctrl('g'), Keys.Enter());
        // The init file sets vi mode first, so its C-g macro is bound only in vi-insert.
        Assert.Equal("before", editor.ReadLine("> "));
        Assert.Equal(EditingMode.Emacs, editor.EditingMode);
        Assert.Equal("audible", editor.GetVariable("bell-style"));
        Assert.Equal("on", editor.GetVariable("show-mode-in-prompt"));

        var (editor2, terminal2) = EditorHarness.Create(loadInit: true, initFile: path);
        terminal2.Enqueue(Keys.Ctrl('g'), Keys.Enter());
        Assert.Equal("fileg", editor2.ReadLine("> "));
        Assert.Equal(EditingMode.Vi, editor2.EditingMode);
        editor2.EditingMode = EditingMode.Emacs;
        editor2.BindMacro("\"\\C-t\"", "after");
        editor2.SetVariable("bell-style", "audible");
        terminal2.Enqueue(Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("after", editor2.ReadLine("> "));
        Assert.Equal(EditingMode.Emacs, editor2.EditingMode);
    }

    [Fact]
    public void T_53()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-t53-" + Guid.NewGuid().ToString("N") + ".rc");
        File.WriteAllText(path, """
            set editing-mode vi
            set bell-style none
            set show-mode-in-prompt on
            "\C-t": "file"
            "\C-g": "fileg"
            """);
        var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: path);
        editor.BindMacro("\"\\C-t\"", "first");
        editor.BindMacro("\"\\C-t\"", "before");
        editor.SetVariable("bell-style", "audible");
        editor.EditingMode = EditingMode.Emacs;
        terminal.Enqueue(Keys.Enter());
        editor.ReadLine("> ");
        editor.BindMacro("\"\\C-xo\"", "later");

        File.WriteAllText(path, """
            set editing-mode vi
            set bell-style none
            "\C-t": "file2"
            "\C-xo": "file3"
            "\C-g": "fileg2"
            """);
        terminal.Enqueue(Keys.Ctrl('x'), Keys.Ctrl('r'), Keys.Ctrl('t'), Keys.Ctrl('x'), Keys.Char('o'), Keys.Ctrl('g'), Keys.Enter());
        // Re-read binds the file's C-g macro in vi-insert, so Emacs mode keeps abort on C-g.
        Assert.Equal("beforelater", editor.ReadLine("> "));
        Assert.Equal("audible", editor.GetVariable("bell-style"));
        terminal.Enqueue(Keys.Enter());
        editor.ReadLine("> ");
        Assert.Equal(EditingMode.Emacs, editor.EditingMode);

        File.WriteAllText(path, """
            set editing-mode vi
            set bell-style none
            "\C-t": "file2"
            "\C-xo": "file3"
            "\C-g": "fileg3"
            """);
        editor.ReadInitFile();
        Assert.Equal("audible", editor.GetVariable("bell-style"));
        terminal.Enqueue(Keys.Ctrl('g'), Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("before", editor.ReadLine("> "));
        editor.EditingMode = EditingMode.Vi;
        terminal.Enqueue(Keys.Ctrl('g'), Keys.Enter());
        Assert.Equal("fileg3", editor.ReadLine("> "));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.BindMacro("\"\\C-t\"", "code");
        terminal2.Enqueue(Keys.Ctrl('t'), Keys.Enter());
        Assert.Equal("code", editor2.ReadLine(""));
    }

    [Fact]
    public void B1_ViCommandBindingDoesNotAffectEmacs()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-b1-emacs-" + Guid.NewGuid().ToString("N") + ".rc");
        File.WriteAllText(path, "set keymap vi-command\n\"x\": \"CMD\"\n");
        var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: path);
        terminal.Enqueue(Keys.Char('x'), Keys.Enter());
        Assert.Equal("x", editor.ReadLine(""));
    }

    [Fact]
    public void B1_EmacsBindingDoesNotAffectViInsert()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-b1-viins-" + Guid.NewGuid().ToString("N") + ".rc");
        File.WriteAllText(path, "set keymap emacs\n\"x\": \"CMD\"\nset editing-mode vi\n");
        var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: path);
        terminal.Enqueue(Keys.Char('x'), Keys.Enter());
        Assert.Equal("x", editor.ReadLine(""));
    }

    [Fact]
    public void B1_ViCommandBindingWorksInViCommandMode()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-b1-vicmd-" + Guid.NewGuid().ToString("N") + ".rc");
        File.WriteAllText(path, "set editing-mode vi\nset keymap vi-command\n\"x\": beginning-of-line\n");
        var (editor, terminal) = EditorHarness.Create(loadInit: true, initFile: path);
        terminal.EnqueueText("abc");
        terminal.Enqueue(Keys.Esc(), Keys.Char('x'), Keys.Char('i'), Keys.Char('Z'), Keys.Enter());
        Assert.Equal("Zabc", editor.ReadLine(""));
    }

    [Fact]
    public void B2_RedirectedOutputKeepsInteractiveEditing()
    {
        var host = HostPath();
        var psi = new ProcessStartInfo
        {
            FileName = "python3",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add("""
            import os, pty, subprocess, sys, time
            host = sys.argv[1]
            master, slave = pty.openpty()
            proc = subprocess.Popen(
                ["dotnet", "exec", host, "b2"],
                stdin=slave,
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
            )
            os.close(slave)
            time.sleep(0.5)
            os.write(master, b"ab\x1b[DX\r")
            try:
                out, err = proc.communicate(timeout=10)
            except subprocess.TimeoutExpired:
                proc.kill()
                out, err = proc.communicate()
            sys.stdout.buffer.write(out)
            sys.stderr.buffer.write(err)
            """);
        psi.ArgumentList.Add(host);
        using var process = Process.Start(psi)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(15000);
        Assert.Contains("RESULT:aXb", output.Replace("\r", ""));
    }

    [Fact]
    public void T_54()
    {
        var (e1, t1) = EditorHarness.Create();
        e1.History.Add("cd /tmp;ls");
        t1.Enqueue(Keys.Meta('.'), Keys.Enter());
        Assert.Equal("ls", e1.ReadLine(""));

        var (e2, t2) = EditorHarness.Create(mode: EditingMode.Vi);
        e2.History.Add("cd /tmp;ls");
        t2.Enqueue(Keys.Esc(), Keys.Char('_'), Keys.Enter());
        Assert.Equal(" ls", e2.ReadLine(""));

        var (e3, t3) = EditorHarness.Create();
        e3.History.Add("echo \"a b\" > out.txt");
        t3.Enqueue(Keys.Meta('1'), Keys.MetaCtrl('y'), Keys.Enter());
        Assert.Equal("\"a b\"", e3.ReadLine(""));

        var (e4, t4) = EditorHarness.Create();
        e4.History.Add("echo \"a b\" > out.txt");
        t4.Enqueue(Keys.Meta('.'), Keys.Enter());
        Assert.Equal("out.txt", e4.ReadLine(""));

        var (e5, t5) = EditorHarness.Create();
        e5.History.Add("make && make install");
        t5.Enqueue(Keys.Meta('1'), Keys.MetaCtrl('y'), Keys.Enter());
        Assert.Equal("&&", e5.ReadLine(""));
    }

    [Fact]
    public void T_55()
    {
        Assert.Equal("to two three", ViChange("one two three", Keys.Char('0'), Keys.Char('c'), Keys.Char('w'), Keys.Char('t'), Keys.Char('o'), Keys.Esc()));
        Assert.Equal("to two three", ViChange("one two three", Keys.Char('0'), Keys.Char('c'), Keys.Char('W'), Keys.Char('t'), Keys.Char('o'), Keys.Esc()));
        Assert.Equal("two three", ViLine("one two three", Keys.Char('0'), Keys.Char('d'), Keys.Char('w')));
        Assert.Equal("X three", ViChange("one two three", Keys.Char('0'), Keys.Char('c'), Keys.Char('2'), Keys.Char('w'), Keys.Char('X'), Keys.Esc()));
        Assert.Equal("X   two", ViChange("one   two", Keys.Char('0'), Keys.Char('c'), Keys.Char('w'), Keys.Char('X'), Keys.Esc()));
        Assert.Equal("oneXtwo", ViChange("one two", Keys.Char('0'), Keys.Char('l'), Keys.Char('l'), Keys.Char('l'), Keys.Char('c'), Keys.Char('w'), Keys.Char('X'), Keys.Esc()));
        Assert.Equal("to to three", ViChange("one two three", Keys.Char('0'), Keys.Char('c'), Keys.Char('w'), Keys.Char('t'), Keys.Char('o'), Keys.Esc(), Keys.Char('w'), Keys.Char('.')));
        Assert.Equal("oneX  two", ViChange("one   two", Keys.Char('0'), Keys.Char('l'), Keys.Char('l'), Keys.Char('l'), Keys.Char('c'), Keys.Char('w'), Keys.Char('X'), Keys.Esc()));
        Assert.Equal("oneX  two", ViChange("one   two", Keys.Char('0'), Keys.Char('l'), Keys.Char('l'), Keys.Char('l'), Keys.Char('c'), Keys.Char('W'), Keys.Char('X'), Keys.Esc()));
        Assert.Equal("oneX three", ViChange("one   two three", Keys.Char('0'), Keys.Char('l'), Keys.Char('l'), Keys.Char('l'), Keys.Char('c'), Keys.Char('2'), Keys.Char('w'), Keys.Char('X'), Keys.Esc()));
        Assert.Equal("oneX three", ViChange("one   two three", Keys.Char('0'), Keys.Char('l'), Keys.Char('l'), Keys.Char('l'), Keys.Char('c'), Keys.Char('2'), Keys.Char('W'), Keys.Char('X'), Keys.Esc()));
        Assert.Equal("oneX", ViChange("one   ", Keys.Char('0'), Keys.Char('l'), Keys.Char('l'), Keys.Char('l'), Keys.Char('c'), Keys.Char('w'), Keys.Char('X'), Keys.Esc()));
        Assert.Equal("oneX", ViChange("one   ", Keys.Char('0'), Keys.Char('l'), Keys.Char('l'), Keys.Char('l'), Keys.Char('c'), Keys.Char('W'), Keys.Char('X'), Keys.Esc()));
    }

    [Fact]
    public void T_56()
    {
        const string line = "one two three four five six seven";
        Assert.Equal("three four five six seven", ViLine(line, Keys.Char('0'), Keys.Char('d'), Keys.Char('2'), Keys.Char('w')));
        Assert.Equal("seven", ViLine(line, Keys.Char('0'), Keys.Char('2'), Keys.Char('d'), Keys.Char('3'), Keys.Char('w')));
        Assert.Equal("X five six seven", ViChange(line, Keys.Char('0'), Keys.Char('2'), Keys.Char('c'), Keys.Char('2'), Keys.Char('w'), Keys.Char('X'), Keys.Esc()));
        Assert.Equal("five six seven", ViLine(line, Keys.Char('0'), Keys.Char('2'), Keys.Char('d'), Keys.Char('w'), Keys.Char('.')));
        Assert.Equal("ne two three four five six seven", ViLine(line, Keys.Char('0'), Keys.Char('l'), Keys.Char('d'), Keys.Char('0')));

        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText(line);
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('d'), Keys.Char('2'), Keys.Char('x'), Keys.Enter());
        Assert.Equal(line, editor.ReadLine(""));
        Assert.True(terminal.BeepCount > 0);
    }

    [Fact]
    public void T_57()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.BindKey("\"\\C-t\"", "universal-argument");
        terminal.Enqueue(Keys.Ctrl('t'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("xxxx", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.BindKey("\"\\C-t\"", "universal-argument");
        terminal2.Enqueue(Keys.Ctrl('t'), Keys.Char('-'), Keys.Char('x'), Keys.Enter());
        Assert.Equal("", editor2.ReadLine(""));

        var (editor3, terminal3) = EditorHarness.Create();
        editor3.BindKey("\"\\C-t\"", "universal-argument");
        terminal3.EnqueueText("abcdef");
        terminal3.Enqueue(Keys.Ctrl('t'), Keys.Char('-'), Keys.Ctrl('d'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("abcdeX", editor3.ReadLine(""));

        var (editor4, terminal4) = EditorHarness.Create();
        editor4.BindKey("\"\\C-t\"", "universal-argument");
        terminal4.EnqueueText("abcdef");
        terminal4.Enqueue(Keys.Ctrl('t'), Keys.Char('-'), Keys.Char('2'), Keys.Ctrl('d'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("abcdX", editor4.ReadLine(""));

        var (editor5, terminal5) = EditorHarness.Create();
        editor5.BindKey("\"\\C-t\"", "universal-argument");
        terminal5.EnqueueText("abcdef");
        terminal5.Enqueue(Keys.Ctrl('t'), Keys.Char('-'), Keys.Ctrl('f'), Keys.Char('X'), Keys.Enter());
        Assert.Equal("abcdeXf", editor5.ReadLine(""));
    }

    [Fact]
    public void T_58()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.History.Add("one");
        editor.History.Add("two");
        editor.History.Add("three");
        terminal.Enqueue(Keys.Meta('-'), Keys.Up(), Keys.Enter());
        Assert.Equal("", editor.ReadLine(""));
        Assert.True(terminal.BeepCount > 0);

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.History.Add("one");
        editor2.History.Add("two");
        editor2.History.Add("three");
        terminal2.Enqueue(Keys.Meta('-'), Keys.Down(), Keys.Down(), Keys.Enter());
        Assert.Equal("", editor2.ReadLine(""));

        var (editor3, terminal3) = EditorHarness.Create();
        editor3.History.Add("one");
        editor3.History.Add("two");
        editor3.History.Add("three");
        terminal3.Enqueue(Keys.Up(), Keys.Up(), Keys.Meta('-'), Keys.Up(), Keys.Enter());
        Assert.Equal("three", editor3.ReadLine(""));
    }

    [Fact]
    public void T_59()
    {
        var (editor, terminal) = EditorHarness.Create();
        editor.SetVariable("completion-prefix-display-length", "3");
        editor.CompletionHandler = (_, _, _) => [".hidden1", ".hidden2"];
        terminal.EnqueueText(".h");
        terminal.Enqueue(Keys.Meta('?'), Keys.Enter());
        Assert.Equal(".h", editor.ReadLine(""));
        Assert.Contains("...1", terminal.Output);
        Assert.Contains("...2", terminal.Output);

        var (editor2, terminal2) = EditorHarness.Create();
        editor2.SetVariable("completion-prefix-display-length", "3");
        editor2.CompletionHandler = (_, _, _) => ["abcd", "abcd.one", "abcd.two"];
        terminal2.EnqueueText("a");
        terminal2.Enqueue(Keys.Meta('?'), Keys.Enter());
        Assert.Equal("a", editor2.ReadLine(""));
        Assert.Contains("abcd", terminal2.Output);
        Assert.Contains("___.one", terminal2.Output);
        Assert.Contains("___.two", terminal2.Output);

        var (editor3, terminal3) = EditorHarness.Create();
        editor3.SetVariable("completion-prefix-display-length", "3");
        editor3.CompletionHandler = (_, _, _) => ["apple", "apricot"];
        terminal3.EnqueueText("a");
        terminal3.Enqueue(Keys.Meta('?'), Keys.Enter());
        Assert.Equal("a", editor3.ReadLine(""));
        Assert.Contains("apple", terminal3.Output);
        Assert.Contains("apricot", terminal3.Output);
        Assert.DoesNotContain("...ple", terminal3.Output);
    }

    [Fact]
    public void T_60()
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText("abcdefghij");
        terminal.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('3'), Keys.Char('x'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("ghij", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal2.EnqueueText("abcdefghij");
        terminal2.Enqueue(Keys.Esc(), Keys.Char('0'), Keys.Char('3'), Keys.Char('x'), Keys.Char('2'), Keys.Char('.'), Keys.Char('0'), Keys.Char('.'), Keys.Enter());
        Assert.Equal("hij", editor2.ReadLine(""));
    }

    [Fact]
    public void T_61()
    {
        var (editor, terminal) = EditorHarness.Create();
        terminal.EnqueueText("one two three");
        terminal.Enqueue(Keys.Home(), Keys.Meta('2'), Keys.Meta('d'), Keys.Ctrl('_'), Keys.Enter());
        Assert.Equal("one two three", editor.ReadLine(""));

        var (editor2, terminal2) = EditorHarness.Create();
        terminal2.EnqueueText("one two three");
        terminal2.Enqueue(Keys.Home(), Keys.Meta('d'), Keys.Meta('d'), Keys.Ctrl('_'), Keys.Enter());
        Assert.Equal(" two three", editor2.ReadLine(""));
    }

    [Fact]
    public void T_62()
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-t62-" + Guid.NewGuid().ToString("N") + ".hist");
        File.WriteAllLines(path, ["a", "b", "c"]);
        try
        {
            var history = new History { MaxEntries = 2 };
            Assert.Equal(3, history.LoadHistory(path));
            Assert.Equal(["b", "c"], history.Entries);

            var history2 = new History { MaxEntries = 0 };
            Assert.Equal(0, history2.LoadHistory(path));
            Assert.Equal(0, history2.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    #region private
    private static string ViLine(string text, params KeyStroke[] keys)
    {
        var (editor, terminal) = EditorHarness.Create(mode: EditingMode.Vi);
        terminal.EnqueueText(text);
        terminal.Enqueue(Keys.Esc());
        terminal.Enqueue(keys);
        terminal.Enqueue(Keys.Enter());
        return editor.ReadLine("")!;
    }

    private static string ViChange(string text, params KeyStroke[] keys)
    {
        return ViLine(text, keys);
    }

    private static string WriteTemp(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), "nrl-" + Guid.NewGuid().ToString("N") + ".rc");
        File.WriteAllText(path, content);
        return path;
    }

    private static string HostPath()
    {
        var config = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}")
            ? "Release"
            : "Debug";
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "NetReadLine.Tests.Host", "bin", config, "net10.0", "NetReadLine.Tests.Host.dll"));
    }

    private static string[] RunHost(string host, string command, string stdin)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            ArgumentList = { "exec", host, command },
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(psi)!;
        process.StandardInput.Write(stdin);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(15000);
        return output.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string RunHostEnv(string host, string command, string stdin, Dictionary<string, string> env)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            ArgumentList = { "exec", host, command },
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var pair in env)
        {
            psi.Environment[pair.Key] = pair.Value;
        }

        using var process = Process.Start(psi)!;
        process.StandardInput.Write(stdin.Length == 0 ? "\n" : stdin);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(15000);
        return output;
    }
    #endregion
}

internal sealed class TimingTerminal : ITerminal
{
    public bool IsInteractive => true;
    public int Width => 80;
    public int Height => 40;
    public int CursorLeft { get; private set; }
    public int CursorTop { get; private set; }
    public List<double> Times { get; } = [];

    public void Enqueue(params KeyStroke[] keys)
    {
        foreach (var key in keys)
        {
            _keys.Enqueue(key);
        }
    }

    public void EnqueueText(string text)
    {
        foreach (var ch in text)
        {
            Enqueue(Keys.Char(ch));
        }
    }

    public KeyStroke ReadKey()
    {
        if (_watch.IsRunning)
        {
            _watch.Stop();
            if (_delivered >= 1101 && _delivered <= 2100)
            {
                Times.Add(_watch.Elapsed.TotalMilliseconds);
            }
        }

        Thread.Sleep(1);
        var key = _keys.Dequeue();
        _delivered++;
        _watch.Restart();
        return key;
    }

    public bool KeyAvailable(int timeoutMilliseconds) => _keys.Count > 0;

    public string? ReadPlainLine() => null;

    public void Write(string text)
    {
        foreach (var ch in text)
        {
            if (ch == '\n')
            {
                CursorLeft = 0;
                CursorTop++;
            }
            else
            {
                CursorLeft++;
                if (CursorLeft >= Width)
                {
                    CursorLeft = 0;
                    CursorTop++;
                }
            }
        }
    }

    public void SetCursor(int left, int top)
    {
        CursorLeft = left;
        CursorTop = top;
    }

    public void ClearScreen()
    {
        CursorLeft = 0;
        CursorTop = 0;
    }

    public void ClearScrollback() => ClearScreen();

    public void Beep()
    {
    }

    #region private
    private readonly Queue<KeyStroke> _keys = new();
    private readonly Stopwatch _watch = new();
    private int _delivered;
    #endregion
}
