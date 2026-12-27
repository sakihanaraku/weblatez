# weblatez

A lightweight Windows desktop renderer focused on **Markdown + LaTeX math**: write on the left, watch the formulas render live on the right, and export the whole document as a high-resolution PNG when you are done.

The interface uses only native Windows controls (menu bar, tool bar, status bar and system dialogs), with no custom title bar or fancy skin.

![weblatez screenshot](docs/screenshot.png)

## Features

- **Live preview**: the document re-renders automatically while you edit Markdown; no manual refresh needed.
- **Math formulas**: inline and display math rendered with KaTeX, as crisp as formulas on the web.
- **PNG export**: renders the whole document (formulas, tables, code blocks, quotes) into a single white-background PNG; 2x resolution by default (about 1800 pixels wide).
- **File handling**: New, Open, Save, Save As; drag `.md` / `.markdown` / `.tex` / `.txt` files onto the editor to open them; files are saved as UTF-8.
- **Error location**: a broken formula shows a red error box in place (with the original source and the KaTeX message) and does not affect the rest of the document.
- **Native window**: standard WinForms window, menu, tool bar, status bar, system title bar and system dialogs; the editor supports undo/redo and plain-text paste.
- **Works offline**: markdown-it, KaTeX and the fonts are bundled into `wwwroot/vendor` at build time, so the published app needs no CDN or network access.
- **Command-line export**: a `--export` headless mode for batch exports from scripts.

## Quick start

The repository does not ship build output. Publish it once, then run it:

1. Run `npm install` and then `npm run publish` to create `dist\` (see Build from source).
2. Double-click `dist\weblatez.exe` (or `run.bat` in the repository root).
3. Write Markdown / LaTeX on the left; the preview updates on the right.
4. Click **Export PNG** in the tool bar (or press `Ctrl+E`) and choose where to save the PNG of the whole document.

Requirements:

- Windows 10 / 11 (x64)
- Microsoft Edge WebView2 Runtime (included with Windows 11 and most Windows 10 installations; the app tells you if it is missing, and you can install it from <https://developer.microsoft.com/microsoft-edge/webview2/>)
- .NET 8 Desktop Runtime (`dist/` is a framework-dependent build. For a fully standalone executable, use the self-contained publish described in Build from source below)

## Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+N` | New blank document |
| `Ctrl+O` | Open a document |
| `Ctrl+S` | Save |
| `Ctrl+Shift+S` | Save As |
| `Ctrl+E` | Export PNG |
| `F5` | Re-render |
| `F9` | Hide / show the editor pane (read-only preview mode) |
| `Ctrl+Z` / `Ctrl+Y` | Undo / redo |
| `Ctrl+V` | Paste as plain text (no web fonts or colors) |

## Supported syntax

### Math

| Type | Syntax | Example |
| --- | --- | --- |
| Inline math | `$...$`, `\(...\)` | `$e^{i\pi}+1=0$` |
| Display math | `$$...$$`, `\[...\]` | `$$\int_0^1 x^2\,dx = \frac{1}{3}$$` |
| LaTeX environments | `\begin{...}...\end{...}` | `\begin{aligned}...\end{aligned}`, `align*`, `pmatrix`, `bmatrix`, `cases`, `gather`, ... |

- Content inside code blocks (```` ``` ````) and inline code (`` `...` ``) is left alone and never parsed as math.
- An inline `$` next to whitespace is not treated as a delimiter, so prices such as `$5 and $10` and an escaped `\$` are not mistaken for math.
- Formulas are rendered by **KaTeX**, which supports a subset of LaTeX commands; cross-reference commands such as `\label`, `\eqref` and `\ref` are not supported (use `\tag` to number formulas manually).
- A broken formula shows an error box in the preview, for example:

  ![Formula error example](docs/export-error-sample.png)

### Markdown

Headings, paragraphs, bold/italic, ordered/unordered lists, quotes, links, images, GFM tables, inline code, fenced code blocks and horizontal rules, that is, everything `markdown-it` supports by default.

- Raw HTML tags are shown as plain text (`html: false`); no scripts or embedded tags are executed.
- Clicking an `http(s)://` or `mailto:` link opens it in the system default browser instead of navigating the preview.
- Remote images in a document load normally; during export the app waits up to 5 seconds for images to finish loading.

## PNG export

- The export covers the **whole document** (not just the visible area): the app temporarily switches the preview to a white 900 CSS pixel wide page (with margins), captures the full page with Chromium, and then restores the normal preview layout.
- The default scale is **2x**, about **1800 pixels wide**, which keeps text and formulas sharp; pass `--scale` on the command line with a value greater than 0 and no more than 4 (1 to 3 is typical).
- Chromium has a maximum screenshot size, so the app caps the longest side at **16000 pixels**; a very long document automatically gets a lower scale and the status bar / command line says so, instead of producing a broken image.
- The exported image matches the preview: heading levels, tables, code blocks, quotes and formula error boxes are all preserved.
- After you click `Export PNG` in the interface, the status bar shows the actual pixel size and the saved path.

Sample export (1800 x 2594):

![Sample exported PNG](docs/export-sample.png)

## Command line

```bat
:: Open the GUI (optionally with a document)
dist\weblatez.exe
dist\weblatez.exe D:\notes\math.md

:: Export the whole document to PNG without a window (2x by default)
dist\weblatez.exe --export D:\notes\math.md D:\notes\math.png

:: Choose a scale (greater than 0 and no more than 4)
dist\weblatez.exe --export D:\notes\math.md D:\notes\math@3x.png --scale 3

:: Show help
dist\weblatez.exe --help
```

- On success the exit code is `0`, and the PNG path and actual pixel size are printed to standard output.
- On a bad argument or a failed export the exit code is non-zero and the error goes to standard error.
- A missing output directory is created automatically.

## Build from source

You need the .NET 8 SDK and Node.js 18+.

```bat
npm install
npm run vendor      :: copy the markdown-it / KaTeX browser files into src\Weblatez\wwwroot\vendor
npm test            :: run the 18 renderer unit tests
dotnet build src\Weblatez\Weblatez.csproj -c Release
npm run publish     :: publish to dist\
run.bat             :: start dist\weblatez.exe
```

For a single-file build that does not depend on the .NET runtime (output in `dist-portable\`, about 65 MB):

```bat
dotnet publish src\Weblatez\Weblatez.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist-portable
```

> The single-file build extracts runtime files on first launch; if the system temporary directory is not writable (some managed environments), use the framework-dependent build in `dist\`.

## Project structure

```text
weblatez/
├─ dist/                         published app, generated by `npm run publish` (not tracked)
├─ run.bat                       starts dist\weblatez.exe
├─ docs/                         screenshots used by the README
├─ package.json                  npm scripts and the markdown-it / KaTeX dependencies
├─ scripts/
│  ├─ copy-vendor.js             copies the browser dependencies into wwwroot\vendor
│  └─ make-icon.ps1              generates the application icon (optional)
├─ tests/
│  └─ renderer.test.js           Node unit tests for the rendering core
└─ src/Weblatez/
   ├─ Weblatez.csproj
   ├─ Program.cs                 entry point: GUI / --export / --help
   ├─ MainForm.cs                native WinForms main window, file, edit and export logic
   ├─ HeadlessExportForm.cs      off-screen window used by the command-line exporter
   ├─ WebViewBootstrap.cs        WebView2 setup, local asset serving, sandbox fallback
   ├─ PngExportService.cs        DevTools screenshot and PNG writing
   ├─ Assets/app.ico
   └─ wwwroot/
      ├─ index.html              preview page skeleton
      ├─ app.js                  host communication, render entry point, export layout
      ├─ renderer.js             Markdown + LaTeX rendering core (browser / Node)
      ├─ styles.css              document and export styles
      ├─ sample.md               sample document shown at startup
      └─ vendor/                 markdown-it, KaTeX, fonts and licenses, generated by `npm run vendor` (not tracked)
```

## Implementation notes

- **Rendering core**: `renderer.js` registers `math_block` and `math_inline` rules with markdown-it, supporting `$...$`, `\(...\)`, `$$...$$`, `\[...\]` and `\begin{env}...\end{env}`; code blocks and inline code are consumed by markdown-it first, so the math rules never touch code.
- **Preview page**: WebView2 serves files straight from `wwwroot` through `WebResourceRequested`, and the page runs on the private origin `https://weblatez.example`, so it works offline with no local port and no virtual-host folder mapping.
- **PNG export**: the JavaScript side switches to the export styles and returns the document rectangle; the host captures the full page with `Page.captureScreenshot` (`captureBeyondViewport`); finally the preview styles are restored.
- **Sandbox fallback**: WebView2 starts with the normal Chromium sandbox. If the host environment cannot create sandboxed renderer processes (some managed or automated sessions), the renderer crashes before loading; the app detects this, recreates the WebView control and retries with `--no-sandbox`, with no manual setup.
- **Window**: the main form uses TableLayoutPanel + MenuStrip + ToolStrip + SplitContainer (RichTextBox + WebView2) + StatusStrip, all standard system controls.

## Known limitations

- Text files are read and written as UTF-8 (`File.ReadAllText` detects a BOM); GBK/GB18030 encodings are not detected automatically.
- Math support follows KaTeX and is not a full LaTeX compiler; document-level commands, macro definition files, TikZ and similar are not supported.
- The export is a single long image with no pagination; above 16000 pixels in height the scale is reduced automatically.
- Very wide formula blocks scroll horizontally in the preview; during export the page is laid out at 900px width, so formulas wider than the page are clipped.
- `dist/` is a framework-dependent build and needs the .NET 8 Desktop Runtime; for a runtime-free build use the single-file publish command above.

## Third-party components

- [markdown-it](https://github.com/markdown-it/markdown-it) 14.4.1 - MIT
- [KaTeX](https://katex.org/) 0.16.47 - MIT
- Microsoft Edge WebView2 - the runtime is a system component shipped with Windows; the published app also bundles the `Microsoft.Web.WebView2` SDK assemblies, whose license terms ship with that NuGet package

The corresponding license files are copied into `src/Weblatez/wwwroot/vendor/` by `npm run vendor`.

## License

weblatez is released under the [MIT License](LICENSE).
