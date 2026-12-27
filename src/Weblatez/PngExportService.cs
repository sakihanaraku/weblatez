using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Weblatez;

public sealed record ExportResult(string Path, int WidthPx, int HeightPx, double Scale, bool ScaleCapped);

/// <summary>
/// Renders the preview page into a PNG using the WebView2 DevTools protocol.
/// The page switches into a clean fixed-width "export mode" while capturing,
/// then is restored by the JavaScript side.
/// </summary>
public static class PngExportService
{
    private const int MaxDimension = 16000;

    public static async Task<ExportResult> ExportAsync(CoreWebView2 core, double requestedScale, string outputPath)
    {
        if (requestedScale <= 0)
        {
            requestedScale = 2.0;
        }

        try
        {
            await core.ExecuteScriptAsync("window.Weblatez.beginExportLayout()");

            // Wait briefly for web fonts and images to finish loading. Never
            // block indefinitely on a slow remote image; capture what we have.
            var readyDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
            while (true)
            {
                var ready = false;
                try
                {
                    ready = string.Equals(
                        await core.ExecuteScriptAsync("window.Weblatez.isExportReady()"),
                        "true",
                        StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception)
                {
                    // Keep polling until the deadline; the next call reports failure.
                }
                if (ready || DateTime.UtcNow >= readyDeadline)
                {
                    break;
                }
                await Task.Delay(50);
            }

            var scaleLiteral = requestedScale.ToString("0.###", CultureInfo.InvariantCulture);
            var rectJson = await core.ExecuteScriptAsync($"window.Weblatez.getExportRect({scaleLiteral})");

            if (string.IsNullOrWhiteSpace(rectJson) || rectJson == "null")
            {
                throw new InvalidOperationException("Could not enter the export layout; the preview page may not be ready yet.");
            }

            double x, y, width, height, jsScale;
            using (var rectDoc = JsonDocument.Parse(rectJson))
            {
                var root = rectDoc.RootElement;
                x = root.GetProperty("x").GetDouble();
                y = root.GetProperty("y").GetDouble();
                width = root.GetProperty("width").GetDouble();
                height = root.GetProperty("height").GetDouble();
                jsScale = root.GetProperty("scale").GetDouble();
            }

            if (width <= 0 || height <= 0)
            {
                throw new InvalidOperationException("The document has an invalid content size and cannot be exported.");
            }

            var scale = Math.Min(jsScale, Math.Min(MaxDimension / width, MaxDimension / height));
            if (scale <= 0)
            {
                throw new InvalidOperationException("The document is too long to export at the current size.");
            }

            var parameters = JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["format"] = "png",
                ["clip"] = new Dictionary<string, object?>
                {
                    ["x"] = x,
                    ["y"] = y,
                    ["width"] = width,
                    ["height"] = height,
                    ["scale"] = scale
                },
                ["captureBeyondViewport"] = true,
                ["fromSurface"] = true
            });

            var shotJson = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", parameters);
            string? base64;
            using (var shotDoc = JsonDocument.Parse(shotJson))
            {
                if (!shotDoc.RootElement.TryGetProperty("data", out var dataElement))
                {
                    throw new InvalidOperationException("The browser returned no screenshot data.");
                }
                base64 = dataElement.GetString();
            }

            if (string.IsNullOrEmpty(base64))
            {
                throw new InvalidOperationException("The browser returned empty screenshot data.");
            }

            var bytes = Convert.FromBase64String(base64);
            if (bytes.Length < 24 || bytes[0] != 0x89 || bytes[1] != 0x50 || bytes[2] != 0x4E || bytes[3] != 0x47)
            {
                throw new InvalidOperationException("The data returned by the browser is not a valid PNG image.");
            }

            var actualWidth = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
            var actualHeight = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));

            var fullPath = Path.GetFullPath(outputPath);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
            await File.WriteAllBytesAsync(fullPath, bytes);

            var capped = jsScale < requestedScale - 0.0001 || scale < requestedScale - 0.0001;
            return new ExportResult(fullPath, actualWidth, actualHeight, scale, capped);
        }
        finally
        {
            try
            {
                await core.ExecuteScriptAsync("window.Weblatez.endExport()");
            }
            catch
            {
                // The page may already be gone (e.g. window closed during export).
            }
        }
    }
}
