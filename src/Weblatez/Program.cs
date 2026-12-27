using System.Globalization;
using System.Runtime.InteropServices;

namespace Weblatez;

internal static class Program
{
    private const int AttachParentProcess = -1;

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [STAThread]
    private static int Main(string[] args)
    {
        // A WinExe has no console of its own. When invoked with arguments from a
        // terminal, attach to the parent console so CLI output is visible.
        if (args.Length > 0)
        {
            AttachConsole(AttachParentProcess);
        }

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
            Console.Error.WriteLine("未知参数：" + initialFile);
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
            Console.Error.WriteLine("用法：weblatez.exe --export <input.md> <output.png> [--scale <倍率>]");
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
                    Console.Error.WriteLine("--scale 必须是大于 0 且不超过 4 的数字。");
                    return 2;
                }
                i++;
            }
            else
            {
                Console.Error.WriteLine("未知参数：" + args[i]);
                return 2;
            }
        }

        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine("找不到输入文件：" + inputPath);
            return 2;
        }

        string markdown;
        try
        {
            markdown = File.ReadAllText(inputPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("无法读取输入文件：" + ex.Message);
            return 2;
        }

        using var form = new HeadlessExportForm(markdown, outputPath, scale);
        Application.Run(form);

        if (form.ExitCode != 0)
        {
            Console.Error.WriteLine("导出失败：" + (form.ErrorMessage ?? "未知错误"));
            return form.ExitCode;
        }

        var result = form.Result;
        Console.WriteLine(result != null
            ? $"已导出 PNG：{result.Path}（{result.WidthPx} × {result.HeightPx} 像素，倍率 {result.Scale:0.##}）"
            : "已导出 PNG。");
        return 0;
    }

    private static void ShowHelp()
    {
        Console.WriteLine("weblatez 1.0.0 - Markdown + LaTeX 公式渲染器");
        Console.WriteLine();
        Console.WriteLine("用法：");
        Console.WriteLine("  weblatez.exe [文档.md]                         打开图形界面（可附带要打开的文档）");
        Console.WriteLine("  weblatez.exe --export <input.md> <output.png> [--scale 2]");
        Console.WriteLine("                                                 无界面导出整篇文档为 PNG，默认 2 倍分辨率");
        Console.WriteLine("  weblatez.exe --help                            显示本帮助");
        Console.WriteLine();
        Console.WriteLine("图形界面快捷键：Ctrl+N 新建，Ctrl+O 打开，Ctrl+S 保存，Ctrl+E 导出 PNG，");
        Console.WriteLine("                F5 重新渲染，F9 隐藏/显示编辑区。");
    }
}
