using System.Text;
using NetReadLine;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("usage: host <command> [args]");
            return 2;
        }

        return args[0] switch
        {
            "t4" => RunT4(),
            "t40-inputrc" => RunT40InputRc(args),
            "t40-home" => RunT40Home(args),
            "t47" => RunT47(args),
            "b2" => RunB2(),
            _ => 2,
        };
    }

    private static int RunT4()
    {
        var editor = new ReadLineEditor(new ReadLineOptions { LoadInitFile = false });
        while (true)
        {
            var line = editor.ReadLine(null);
            if (line is null)
            {
                Console.Out.WriteLine("NULL");
                break;
            }

            Console.Out.WriteLine(line);
        }

        return 0;
    }

    private static int RunT40InputRc(string[] args)
    {
        var editor = new ReadLineEditor(new ReadLineOptions { LoadInitFile = true });
        var line = editor.ReadLine("");
        Console.Out.WriteLine(editor.EditingMode);
        Console.Out.WriteLine(editor.GetVariable("bell-style"));
        Console.Out.WriteLine(line);
        return 0;
    }

    private static int RunT40Home(string[] args)
    {
        var editor = new ReadLineEditor(new ReadLineOptions { LoadInitFile = true });
        _ = editor.ReadLine("");
        Console.Out.WriteLine(editor.GetVariable("bell-style"));
        Console.Out.WriteLine(editor.GetVariable("comment-begin"));
        return 0;
    }

    private static int RunB2()
    {
        var editor = new ReadLineEditor(new ReadLineOptions { LoadInitFile = false });
        var line = editor.ReadLine("");
        Console.Out.WriteLine("RESULT:" + line);
        return 0;
    }

    private static int RunT47(string[] args)
    {
        var editor = new ReadLineEditor(new ReadLineOptions { LoadInitFile = true });
        var line = editor.ReadLine("");
        Console.Out.WriteLine(editor.GetVariable("comment-begin"));
        Console.Out.WriteLine(line ?? "NULL");
        return 0;
    }
}
