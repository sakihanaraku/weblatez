using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Weblatez;

/// <summary>Raised when the WebView2 renderer process crashes before the preview loads.</summary>
public sealed class RendererCrashedException : Exception
{
    public RendererCrashedException(string message) : base(message)
    {
    }
}

/// <summary>
/// Shared WebView2 setup for the interactive window and the command-line exporter.
/// Preview assets are served from a private https://weblatez.example origin by
/// answering resource requests directly from disk, so the app works fully offline.
/// </summary>
public static class WebViewBootstrap
{
    public const string AppHost = "weblatez.example";
    public const string AppUrl = "https://" + AppHost + "/index.html";

    public static string WwwRoot => Path.Combine(AppContext.BaseDirectory, "wwwroot");

    /// <summary>
    /// Initializes WebView2. Normally the Chromium sandbox stays enabled. If the
    /// host environment cannot create sandboxed renderers, callers catch
    /// <see cref="RendererCrashedException"/> and retry with disableSandbox=true.
    /// </summary>
    public static async Task InitializeAsync(WebView2 webView, bool disableSandbox = false)
    {
        var wwwRoot = WwwRoot;
        if (!File.Exists(Path.Combine(wwwRoot, "index.html")))
        {
            throw new DirectoryNotFoundException("Preview assets directory not found: " + wwwRoot);
        }

        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Weblatez",
            disableSandbox ? "WebView2-NoSandbox" : "WebView2");
        Directory.CreateDirectory(userDataFolder);

        var options = disableSandbox ? new CoreWebView2EnvironmentOptions("--no-sandbox") : null;
        var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, options);
        await webView.EnsureCoreWebView2Async(environment);

        var core = webView.CoreWebView2;
        AttachStaticFiles(core, wwwRoot);

        var settings = core.Settings;
        settings.AreDefaultContextMenusEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.AreDevToolsEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsBuiltInErrorPageEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsSwipeNavigationEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPinchZoomEnabled = false;
    }

    /// <summary>
    /// Serves the preview files from a private https origin by answering WebView2
    /// resource requests from disk. This avoids relying on virtual-host folder
    /// mapping or a local web server.
    /// </summary>
    private static void AttachStaticFiles(CoreWebView2 core, string wwwRoot)
    {
        var rootFull = Path.GetFullPath(wwwRoot);
        var rootPrefix = rootFull.EndsWith(Path.DirectorySeparatorChar)
            ? rootFull
            : rootFull + Path.DirectorySeparatorChar;

        core.AddWebResourceRequestedFilter(
            "https://" + AppHost + "/*",
            CoreWebView2WebResourceContext.All);

        core.WebResourceRequested += (_, e) =>
        {
            try
            {
                if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri) ||
                    !string.Equals(uri.Host, AppHost, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                var relative = Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/');
                if (string.IsNullOrEmpty(relative))
                {
                    relative = "index.html";
                }

                var fullPath = Path.GetFullPath(Path.Combine(rootFull, relative.Replace('/', Path.DirectorySeparatorChar)));
                if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
                {
                    e.Response = core.Environment.CreateWebResourceResponse(
                        null, 404, "Not Found", "Content-Type: text/plain; charset=utf-8\r\n");
                    return;
                }

                var bytes = File.ReadAllBytes(fullPath);
                var headers = "Content-Type: " + GetMimeType(fullPath) + "\r\nCache-Control: no-store\r\n";
                e.Response = core.Environment.CreateWebResourceResponse(
                    new MemoryStream(bytes, writable: false), 200, "OK", headers);
            }
            catch
            {
                try
                {
                    e.Response = core.Environment.CreateWebResourceResponse(
                        null, 500, "Internal Server Error", "Content-Type: text/plain; charset=utf-8\r\n");
                }
                catch
                {
                    // The WebView may be shutting down.
                }
            }
        };
    }

    private static string GetMimeType(string path)
    {
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".html" or ".htm" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" or ".mjs" => "application/javascript; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".md" or ".markdown" or ".txt" => "text/markdown; charset=utf-8",
            ".woff2" => "font/woff2",
            ".woff" => "font/woff",
            ".ttf" => "font/ttf",
            ".otf" => "font/otf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".svg" => "image/svg+xml",
            ".ico" => "image/x-icon",
            _ => "application/octet-stream"
        };
    }

    public static async Task LoadDocumentAsync(WebView2 webView, string markdown)
    {
        var core = webView.CoreWebView2;
        string? navigationError = null;
        var crashSignal = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            // The WinForms wrapper may abort its initial about:blank navigation
            // when ours starts; only remember real failures for the app page.
            if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.ConnectionAborted)
            {
                navigationError = e.WebErrorStatus.ToString();
            }
        }

        void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
        {
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited ||
                e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
            {
                crashSignal.TrySetResult(e.Reason.ToString());
            }
        }

        core.NavigationCompleted += OnCompleted;
        core.ProcessFailed += OnProcessFailed;
        try
        {
            core.Navigate(AppUrl);
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);

            while (true)
            {
                if (crashSignal.Task.IsCompleted)
                {
                    throw new RendererCrashedException("The preview renderer process exited unexpectedly (" + crashSignal.Task.Result + ").");
                }

                Task<string>? scriptTask = null;
                try
                {
                    scriptTask = core.ExecuteScriptAsync("!!(window.Weblatez && window.Weblatez.setMarkdown)");
                }
                catch (Exception)
                {
                    // The WebView may be between documents; try again shortly.
                }

                if (scriptTask != null)
                {
                    // A crashed renderer can leave ExecuteScriptAsync pending forever.
                    // Race it against the crash signal so we can fail fast and retry.
                    var finished = await Task.WhenAny(scriptTask, crashSignal.Task);
                    if (finished == crashSignal.Task)
                    {
                        _ = scriptTask.ContinueWith(
                            t => { _ = t.Exception; },
                            CancellationToken.None,
                            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                            TaskScheduler.Default);
                        throw new RendererCrashedException("The preview renderer process exited unexpectedly (" + crashSignal.Task.Result + ").");
                    }

                    var raw = string.Empty;
                    try
                    {
                        raw = await scriptTask;
                    }
                    catch (Exception)
                    {
                        // The old document can go away mid-navigation; keep polling.
                    }

                    if (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase))
                    {
                        break;
                    }
                }

                if (navigationError != null)
                {
                    throw new InvalidOperationException("Failed to load the preview page (" + navigationError + ").");
                }
                if (DateTime.UtcNow >= deadline)
                {
                    throw new TimeoutException("Timed out while loading the preview page.");
                }
                await Task.Delay(50);
            }
        }
        finally
        {
            core.NavigationCompleted -= OnCompleted;
            core.ProcessFailed -= OnProcessFailed;
        }

        await SetMarkdownAsync(core, markdown);
    }

    public static async Task SetMarkdownAsync(CoreWebView2 core, string markdown)
    {
        var argument = JsonSerializer.Serialize(markdown ?? string.Empty);
        await core.ExecuteScriptAsync("window.Weblatez.setMarkdown(" + argument + ")");
    }
}
