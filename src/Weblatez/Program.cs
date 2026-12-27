using System.Globalization;
using System.Runtime.InteropServices;

namespace Weblatez;

internal static class Program
{
    private const int AttachParentProcess = -1;

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll")]
    private static extern ushort SetThreadUILanguage(ushort langId);

    [STAThread]
    private static int Main(string[] args)
    {
        // A WinExe has no console of its own. When invoked with arguments from a
        // terminal, attach to the parent console so CLI output is visible.
        if (args.Length > 0)
        {
            AttachConsole(AttachParentProcess);
        }

        // Keep the system-provided file dialogs in English regardless of the
        // Windows display language. Message box buttons still follow the system language.
        SetThreadUILanguage(0x0409);

        ApplicationConfiguration.Initialize();

        if (args.Length > 0 && (args[0] == "--help" || args[0] == "-h" || args[0] == "/?"))
        {
            ShowHelp();
            return 0;
        }

        if (args.Length > 0 && string.Equals(args[0], "--export", StringComparison.OrdinalIgnoreCase))
        {
            return RunExport(args);
        }

        var initialFile = args.Length > 0 ? args[0] : null;
        if (initialFile != null && initialFile.StartsWith("-", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Unknown argument: " + initialFile);
            ShowHelp();
            return 2;
        }

        Application.Run(new MainForm(initialFile));
        return 0;
    }

    private static int RunExport(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: weblatez.exe --export <input.md> <output.png> [--scale <factor>]");
            return 2;
        }

        var inputPath = Path.GetFullPath(args[1]);
        var outputPath = Path.GetFullPath(args[2]);
        var scale = 2.0;

        for (var i = 3; i < args.Length; i++)
        {
            if (args[i] == "--scale" && i + 1 < args.Length)
            {
                if (!double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out scale) ||
                    scale <= 0 || scale > 4)
                {
                    Console.Error.WriteLine("--scale must be a number greater than 0 and no more than 4.");
                    return 2;
                }
                i++;
            }
            else
            {
                Console.Error.WriteLine("Unknown argument: " + args[i]);
                return 2;
            }
        }

        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine("Input file not found: " + inputPath);
            return 2;
        }

        string markdown;
        try
        {
            markdown = File.ReadAllText(inputPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Could not read the input file: " + ex.Message);
            return 2;
        }

        using var form = new HeadlessExportForm(markdown, outputPath, scale);
        Application.Run(form);

        if (form.ExitCode != 0)
        {
            Console.Error.WriteLine("Export failed: " + (form.ErrorMessage ?? "unknown error"));
            return form.ExitCode;
        }

        var result = form.Result;
        Console.WriteLine(result != null
            ? $"Exported PNG: {result.Path} ({result.WidthPx} × {result.HeightPx} px, scale {result.Scale:0.##})"
            : "Exported PNG.");
        return 0;
    }

    private static void ShowHelp()
    {
        Console.WriteLine("weblatez 0.0.1a - Markdown + LaTeX math renderer");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  weblatez.exe [document.md]                      Open the GUI (optionally with a document)");
        Console.WriteLine("  weblatez.exe --export <input.md> <output.png> [--scale 2]");
        Console.WriteLine("                                                 Export the whole document to PNG without a window (default 2x)");
        Console.WriteLine("  weblatez.exe --help                            Show this help");
        Console.WriteLine();
        Console.WriteLine("GUI shortcuts: Ctrl+N New, Ctrl+O Open, Ctrl+S Save, Ctrl+E Export PNG,");
        Console.WriteLine("                F5 Re-render, F9 Hide/Show editor.");
    }
}
