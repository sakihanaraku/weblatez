using Microsoft.Web.WebView2.WinForms;

namespace Weblatez;

/// <summary>
/// Off-screen window used by "weblatez.exe --export input.md output.png".
/// It reuses the exact same rendering and screenshot pipeline as the GUI.
/// </summary>
public sealed class HeadlessExportForm : Form
{
    private WebView2 _webView = new();
    private readonly string _markdown;
    private readonly string _outputPath;
    private readonly double _scale;

    public int ExitCode { get; private set; } = 1;
    public string? ErrorMessage { get; private set; }
    public ExportResult? Result { get; private set; }

    public HeadlessExportForm(string markdown, string outputPath, double scale)
    {
        _markdown = markdown;
        _outputPath = outputPath;
        _scale = scale;

        Text = "weblatez export";
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-32000, -32000);
        Size = new Size(1280, 900);
        MinimizeBox = false;
        MaximizeBox = false;

        ConfigureWebView();
        Controls.Add(_webView);

        Shown += async (_, _) => await RunAsync();
    }

    private void ConfigureWebView()
    {
        _webView.Dock = DockStyle.Fill;
        _webView.DefaultBackgroundColor = Color.White;
        _webView.AllowExternalDrop = false;
    }

    private void RecreateWebView()
    {
        Controls.Remove(_webView);
        _webView.Dispose();
        _webView = new WebView2();
        ConfigureWebView();
        Controls.Add(_webView);
    }

    private async Task RunAsync()
    {
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                var disableSandbox = attempt > 0;
                try
                {
                    await WebViewBootstrap.InitializeAsync(_webView, disableSandbox);
                    await WebViewBootstrap.LoadDocumentAsync(_webView, _markdown);
                    break;
                }
                catch (RendererCrashedException) when (!disableSandbox)
                {
                    RecreateWebView();
                }
            }

            Result = await PngExportService.ExportAsync(_webView.CoreWebView2, _scale, _outputPath);
            ExitCode = 0;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            ExitCode = 1;
        }
        finally
        {
            Close();
        }
    }
}
