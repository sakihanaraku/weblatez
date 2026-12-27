using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Weblatez;

public sealed class MainForm : Form
{
    private const string AppName = "weblatez";
    private const string FileFilter =
        "Markdown / LaTeX text (*.md;*.markdown;*.tex;*.txt)|*.md;*.markdown;*.tex;*.txt|All files (*.*)|*.*";

    private readonly string? _initialFile;

    private readonly TableLayoutPanel _root = new();
    private readonly MenuStrip _menu = new();
    private readonly ToolStrip _toolBar = new();
    private readonly StatusStrip _status = new();
    private readonly ToolStripStatusLabel _statusMessage = new();
    private readonly ToolStripStatusLabel _statusStats = new();
    private readonly ToolStripStatusLabel _statusCaret = new();
    private readonly ToolStripStatusLabel _statusLength = new();

    private readonly ToolStripButton _btnNew = new();
    private readonly ToolStripButton _btnOpen = new();
    private readonly ToolStripButton _btnSave = new();
    private readonly ToolStripButton _btnExport = new();
    private readonly ToolStripButton _btnRefresh = new();
    private ToolStripMenuItem _toggleEditorItem = new();

    private readonly SplitContainer _split = new();
    private readonly RichTextBox _editor = new();
    private readonly ContextMenuStrip _editorMenu = new();
    private WebView2 _webView = new();
    private readonly System.Windows.Forms.Timer _renderTimer = new() { Interval = 220 };

    private string? _currentPath;
    private bool _dirty;
    private bool _suppressEditorEvents;
    private bool _webReady;
    private bool _isExporting;

    public MainForm(string? initialFile = null)
    {
        _initialFile = initialFile;

        Text = AppName;
        Font = new Font("Microsoft YaHei UI", 9f);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1240, 800);
        MinimumSize = new Size(900, 600);
        AllowDrop = true;
        KeyPreview = true;

        try
        {
            var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (icon != null)
            {
                Icon = icon;
            }
        }
        catch
        {
            // Keep the default icon if extraction fails.
        }

        BuildMenu();
        BuildToolBar();
        BuildStatusBar();
        BuildContent();
        BuildLayout();

        _renderTimer.Tick += RenderTimer_Tick;
        Load += MainForm_Load;
        FormClosing += MainForm_FormClosing;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
    }

    // ------------------------------------------------------------------ UI ----

    private void BuildMenu()
    {
        _menu.Dock = DockStyle.Fill;
        _menu.AutoSize = true;

        var fileMenu = new ToolStripMenuItem("&File");
        fileMenu.DropDownItems.Add(CreateMenuItem("&New", Keys.Control | Keys.N, (_, _) => NewDocument()));
        fileMenu.DropDownItems.Add(CreateMenuItem("&Open...", Keys.Control | Keys.O, (_, _) => OpenDocument()));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuItem("&Save", Keys.Control | Keys.S, (_, _) => SaveDocument()));
        fileMenu.DropDownItems.Add(CreateMenuItem("Save &As...", Keys.Control | Keys.Shift | Keys.S, (_, _) => SaveDocumentAs()));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuItem("&Export PNG...", Keys.Control | Keys.E, async (_, _) => await ExportPngAsync()));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(CreateMenuItem("E&xit", Keys.None, (_, _) => Close()));

        var editMenu = new ToolStripMenuItem("&Edit");
        var undoItem = CreateMenuItem("&Undo", Keys.Control | Keys.Z, (_, _) =>
        {
            if (_editor.CanUndo)
            {
                _editor.Undo();
            }
        });
        var redoItem = CreateMenuItem("&Redo", Keys.Control | Keys.Y, (_, _) =>
        {
            if (_editor.CanRedo)
            {
                _editor.Redo();
            }
        });
        var cutItem = CreateMenuItem("Cu&t", Keys.Control | Keys.X, (_, _) => _editor.Cut());
        var copyItem = CreateMenuItem("&Copy", Keys.Control | Keys.C, (_, _) => _editor.Copy());
        var pasteItem = CreateMenuItem("&Paste", Keys.Control | Keys.V, (_, _) => PastePlainText());
        var selectAllItem = CreateMenuItem("Select &All", Keys.Control | Keys.A, (_, _) => _editor.SelectAll());

        editMenu.DropDownOpening += (_, _) =>
        {
            var editable = !_editor.ReadOnly;
            undoItem.Enabled = editable && _editor.CanUndo;
            redoItem.Enabled = editable && _editor.CanRedo;
            cutItem.Enabled = editable && _editor.SelectionLength > 0;
            copyItem.Enabled = _editor.SelectionLength > 0;
            pasteItem.Enabled = editable && ClipboardContainsText();
            selectAllItem.Enabled = _editor.TextLength > 0;
        };
        editMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            undoItem, redoItem, new ToolStripSeparator(), cutItem, copyItem, pasteItem, new ToolStripSeparator(), selectAllItem
        });

        var viewMenu = new ToolStripMenuItem("&View");
        viewMenu.DropDownItems.Add(CreateMenuItem("&Re-render", Keys.F5, async (_, _) => await RefreshPreviewAsync()));
        _toggleEditorItem = new ToolStripMenuItem("&Hide Editor") { ShortcutKeys = Keys.F9 };
        _toggleEditorItem.Click += (_, _) => ToggleEditor();
        viewMenu.DropDownOpening += (_, _) =>
        {
            _toggleEditorItem.Checked = _split.Panel1Collapsed;
            _toggleEditorItem.Text = _split.Panel1Collapsed ? "&Show Editor" : "&Hide Editor";
        };
        viewMenu.DropDownItems.Add(_toggleEditorItem);

        var helpMenu = new ToolStripMenuItem("&Help");
        helpMenu.DropDownItems.Add(CreateMenuItem("&Syntax Help", Keys.None, (_, _) => ShowSyntaxHelp()));
        helpMenu.DropDownItems.Add(CreateMenuItem("&About weblatez", Keys.None, (_, _) => ShowAbout()));

        _menu.Items.AddRange(new ToolStripItem[] { fileMenu, editMenu, viewMenu, helpMenu });
    }

    private static ToolStripMenuItem CreateMenuItem(string text, Keys shortcut, EventHandler handler)
    {
        var item = new ToolStripMenuItem(text);
        if (shortcut != Keys.None)
        {
            item.ShortcutKeys = shortcut;
        }
        item.Click += handler;
        return item;
    }

    private void BuildToolBar()
    {
        _toolBar.Dock = DockStyle.Fill;
        _toolBar.GripStyle = ToolStripGripStyle.Hidden;
        _toolBar.AutoSize = true;
        _toolBar.Padding = new Padding(4, 2, 4, 2);

        ConfigureButton(_btnNew, "New", "New blank document (Ctrl+N)", (_, _) => NewDocument());
        ConfigureButton(_btnOpen, "Open", "Open a Markdown / LaTeX document (Ctrl+O)", (_, _) => OpenDocument());
        ConfigureButton(_btnSave, "Save", "Save the document (Ctrl+S)", (_, _) => SaveDocument());
        ConfigureButton(_btnExport, "Export PNG", "Export the whole document as a PNG image (Ctrl+E)", async (_, _) => await ExportPngAsync());
        ConfigureButton(_btnRefresh, "Refresh", "Re-render the preview (F5)", async (_, _) => await RefreshPreviewAsync());

        _toolBar.Items.AddRange(new ToolStripItem[]
        {
            _btnNew, _btnOpen, _btnSave, new ToolStripSeparator(), _btnExport, new ToolStripSeparator(), _btnRefresh
        });
    }

    private static void ConfigureButton(ToolStripButton button, string text, string tooltip, EventHandler handler)
    {
        button.Text = text;
        button.ToolTipText = tooltip;
        button.DisplayStyle = ToolStripItemDisplayStyle.Text;
        button.AutoSize = true;
        button.Padding = new Padding(4, 1, 4, 1);
        button.Click += handler;
    }

    private void BuildStatusBar()
    {
        _status.Dock = DockStyle.Fill;
        _status.SizingGrip = true;

        _statusMessage.Spring = true;
        _statusMessage.TextAlign = ContentAlignment.MiddleLeft;
        _statusMessage.Text = "Ready";

        ConfigureStatusLabel(_statusStats, "Math 0");
        ConfigureStatusLabel(_statusCaret, "Ln 1, Col 1");
        ConfigureStatusLabel(_statusLength, "0 chars");

        _status.Items.AddRange(new ToolStripItem[] { _statusMessage, _statusStats, _statusCaret, _statusLength });
    }

    private static void ConfigureStatusLabel(ToolStripStatusLabel label, string text)
    {
        label.Text = text;
        label.BorderSides = ToolStripStatusLabelBorderSides.Left;
        label.BorderStyle = Border3DStyle.Etched;
        label.Padding = new Padding(4, 0, 2, 0);
    }

    private void BuildContent()
    {
        _split.Dock = DockStyle.Fill;
        _split.Orientation = Orientation.Vertical;
        _split.SplitterWidth = 5;
        _split.BackColor = SystemColors.Control;
        _split.Panel1.BackColor = SystemColors.Window;
        _split.Panel2.BackColor = Color.White;

        _editor.Multiline = true;
        _editor.Dock = DockStyle.Fill;
        _editor.BorderStyle = BorderStyle.Fixed3D;
        _editor.ScrollBars = RichTextBoxScrollBars.Both;
        _editor.WordWrap = false;
        _editor.AcceptsTab = true;
        _editor.DetectUrls = false;
        _editor.AutoWordSelection = false;
        _editor.Font = new Font("Consolas", 11f);
        _editor.BackColor = SystemColors.Window;
        _editor.ForeColor = SystemColors.WindowText;
        _editor.HideSelection = false;
        _editor.AllowDrop = true;
        _editor.ContextMenuStrip = _editorMenu;
        _editor.TextChanged += Editor_TextChanged;
        _editor.SelectionChanged += (_, _) => UpdateCaretStatus();
        _editor.KeyDown += Editor_KeyDown;
        _editor.DragEnter += OnDragEnter;
        _editor.DragDrop += OnDragDrop;
        _split.Panel1.Controls.Add(_editor);
        BuildEditorContextMenu();

        _webView.Dock = DockStyle.Fill;
        _webView.DefaultBackgroundColor = Color.White;
        _webView.AllowExternalDrop = false;
        _split.Panel2.Controls.Add(_webView);
    }

    private void BuildEditorContextMenu()
    {
        var undoItem = new ToolStripMenuItem("Undo");
        undoItem.Click += (_, _) =>
        {
            if (_editor.CanUndo)
            {
                _editor.Undo();
            }
        };
        var redoItem = new ToolStripMenuItem("Redo");
        redoItem.Click += (_, _) =>
        {
            if (_editor.CanRedo)
            {
                _editor.Redo();
            }
        };
        var cutItem = new ToolStripMenuItem("Cut");
        cutItem.Click += (_, _) => _editor.Cut();
        var copyItem = new ToolStripMenuItem("Copy");
        copyItem.Click += (_, _) => _editor.Copy();
        var pasteItem = new ToolStripMenuItem("Paste");
        pasteItem.Click += (_, _) => PastePlainText();
        var selectAllItem = new ToolStripMenuItem("Select All");
        selectAllItem.Click += (_, _) => _editor.SelectAll();

        _editorMenu.Items.AddRange(new ToolStripItem[]
        {
            undoItem, redoItem, new ToolStripSeparator(), cutItem, copyItem, pasteItem, new ToolStripSeparator(), selectAllItem
        });
        _editorMenu.Opening += (_, _) =>
        {
            var editable = !_editor.ReadOnly;
            undoItem.Enabled = editable && _editor.CanUndo;
            redoItem.Enabled = editable && _editor.CanRedo;
            cutItem.Enabled = editable && _editor.SelectionLength > 0;
            copyItem.Enabled = _editor.SelectionLength > 0;
            pasteItem.Enabled = editable && ClipboardContainsText();
            selectAllItem.Enabled = _editor.TextLength > 0;
        };
    }

    private void RecreateWebView()
    {
        _split.Panel2.Controls.Remove(_webView);
        _webView.Dispose();
        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Color.White,
            AllowExternalDrop = false
        };
        _split.Panel2.Controls.Add(_webView);
    }

    private void BuildLayout()
    {
        _root.Dock = DockStyle.Fill;
        _root.ColumnCount = 1;
        _root.RowCount = 4;
        _root.Margin = Padding.Empty;
        _root.Padding = Padding.Empty;
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _root.Controls.Add(_menu, 0, 0);
        _root.Controls.Add(_toolBar, 0, 1);
        _root.Controls.Add(_split, 0, 2);
        _root.Controls.Add(_status, 0, 3);

        Controls.Add(_root);
        MainMenuStrip = _menu;
    }

    // ------------------------------------------------------------- Startup ----

    private void MainForm_Load(object? sender, EventArgs e)
    {
        try
        {
            var width = _split.Width;
            var panel1Min = Math.Min(240, Math.Max(100, width / 4));
            var panel2Min = Math.Min(320, Math.Max(100, width / 3));
            if (panel1Min + panel2Min + _split.SplitterWidth <= width)
            {
                _split.Panel1MinSize = panel1Min;
                _split.Panel2MinSize = panel2Min;
                var maxDistance = width - panel2Min - _split.SplitterWidth;
                _split.SplitterDistance = Math.Max(panel1Min, Math.Min((int)(width * 0.46), maxDistance));
            }
        }
        catch (ArgumentOutOfRangeException)
        {
            // Keep the default splitter position on unusual window sizes.
        }

        LoadInitialDocument();
        UpdateCaretStatus();
        UpdateLengthStatus();
        _ = InitializeWebViewAsync();
    }

    private void LoadInitialDocument()
    {
        if (!string.IsNullOrWhiteSpace(_initialFile))
        {
            if (File.Exists(_initialFile))
            {
                LoadFile(_initialFile);
                return;
            }
            MessageBox.Show(this, "File not found:\n" + _initialFile, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        LoadSample();
    }

    private void LoadSample()
    {
        string sample;
        try
        {
            sample = File.ReadAllText(Path.Combine(WebViewBootstrap.WwwRoot, "sample.md"));
        }
        catch
        {
            sample = "# weblatez\n\nType Markdown and LaTeX math, for example $E = mc^2$.\n";
        }
        LoadTextIntoEditor(sample, null);
        SetStatus("Ready");
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            SetStatus("Initializing the preview engine…");

            // First try with the normal Chromium sandbox. Some locked-down or
            // automated Windows sessions cannot start sandboxed renderers; in
            // that case recreate the control and fall back to --no-sandbox.
            for (var attempt = 0; ; attempt++)
            {
                var disableSandbox = attempt > 0;
                try
                {
                    if (disableSandbox)
                    {
                        SetStatus("Initializing the preview engine in compatibility mode…");
                    }

                    await WebViewBootstrap.InitializeAsync(_webView, disableSandbox);
                    var core = _webView.CoreWebView2;
                    core.WebMessageReceived += Core_WebMessageReceived;
                    core.NavigationStarting += Core_NavigationStarting;
                    core.NewWindowRequested += Core_NewWindowRequested;

                    await WebViewBootstrap.LoadDocumentAsync(_webView, _editor.Text);
                    break;
                }
                catch (RendererCrashedException) when (!disableSandbox)
                {
                    RecreateWebView();
                }
            }

            _webReady = true;
            if (!IsDisposed && !_isExporting)
            {
                SetStatus("Ready");
            }
        }
        catch (Exception ex)
        {
            _webReady = false;
            if (IsDisposed)
            {
                return;
            }
            SetStatus("Preview engine initialization failed");
            var message = "Could not initialize the preview engine:\n\n" + ex.Message +
                          "\n\nMake sure Microsoft Edge WebView2 Runtime is installed.\n" +
                          "Download: https://developer.microsoft.com/microsoft-edge/webview2/";
            MessageBox.Show(this, message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ----------------------------------------------------- WebView2 bridge ----

    private void Core_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("type", out var typeElement))
            {
                return;
            }

            switch (typeElement.GetString())
            {
                case "rendered":
                    var mathCount = root.TryGetProperty("mathCount", out var mc) && mc.ValueKind == JsonValueKind.Number ? mc.GetInt32() : 0;
                    var errorCount = root.TryGetProperty("errorCount", out var ec) && ec.ValueKind == JsonValueKind.Number ? ec.GetInt32() : 0;
                    UpdateStats(mathCount, errorCount);
                    if (!_isExporting)
                    {
                        SetStatus(errorCount > 0
                            ? $"Rendered, {errorCount} LaTeX error{(errorCount == 1 ? string.Empty : "s")} found"
                            : "Rendered");
                    }
                    break;

                case "openExternal":
                    if (root.TryGetProperty("url", out var urlElement) &&
                        urlElement.GetString() is string url)
                    {
                        OpenExternalUrl(url);
                    }
                    break;
            }
        }
        catch
        {
            // Ignore malformed messages from the preview page.
        }
    }

    private void Core_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) &&
            string.Equals(uri.Host, WebViewBootstrap.AppHost, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        e.Cancel = true;
        if (uri != null && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            OpenExternalUrl(uri.AbsoluteUri);
        }
    }

    private void Core_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        OpenExternalUrl(e.Uri);
    }

    private static void OpenExternalUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return;
        }
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeMailto)
        {
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell failures (e.g. no default browser).
        }
    }

    // ------------------------------------------------------------- Editing ----

    private void Editor_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_editor.ReadOnly)
        {
            return;
        }
        if ((e.Control && !e.Shift && !e.Alt && e.KeyCode == Keys.V) ||
            (e.Shift && !e.Control && !e.Alt && e.KeyCode == Keys.Insert))
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            PastePlainText();
        }
    }

    private void PastePlainText()
    {
        if (_editor.ReadOnly || !ClipboardContainsText())
        {
            return;
        }
        try
        {
            _editor.Paste(DataFormats.GetFormat(DataFormats.UnicodeText));
        }
        catch
        {
            // Ignore clipboard access failures.
        }
    }

    private void Editor_TextChanged(object? sender, EventArgs e)
    {
        if (_suppressEditorEvents)
        {
            return;
        }

        _dirty = true;
        UpdateTitle();
        UpdateLengthStatus();
        UpdateCaretStatus();

        if (!_webReady || _isExporting)
        {
            return;
        }

        _renderTimer.Stop();
        _renderTimer.Start();
        SetStatus("Editing…");
    }

    private async void RenderTimer_Tick(object? sender, EventArgs e)
    {
        _renderTimer.Stop();
        await RenderPreviewAsync(true);
    }

    private async Task<bool> RenderPreviewAsync(bool updateStatus)
    {
        if (!_webReady || _isExporting || _webView.CoreWebView2 == null)
        {
            return false;
        }

        try
        {
            await WebViewBootstrap.SetMarkdownAsync(_webView.CoreWebView2, _editor.Text);
            if (updateStatus && !_isExporting)
            {
                SetStatus("Rendered");
            }
            return true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                SetStatus("Render failed: " + ex.Message);
            }
            return false;
        }
    }

    private async Task RefreshPreviewAsync()
    {
        if (_isExporting)
        {
            return;
        }
        if (!_webReady)
        {
            SetStatus("The preview engine is not ready yet");
            return;
        }
        _renderTimer.Stop();
        await RenderPreviewAsync(true);
    }

    private void UpdateTitle()
    {
        var name = _currentPath != null ? Path.GetFileName(_currentPath) : "Untitled";
        Text = $"{name}{(_dirty ? " *" : string.Empty)} - {AppName}";
    }

    private void UpdateCaretStatus()
    {
        if (_editor.IsDisposed)
        {
            return;
        }
        var position = _editor.SelectionStart;
        var line = _editor.GetLineFromCharIndex(position);
        var lineStart = _editor.GetFirstCharIndexFromLine(line);
        var column = lineStart >= 0 ? position - lineStart + 1 : 1;
        _statusCaret.Text = $"Ln {line + 1}, Col {column}";
    }

    private void UpdateLengthStatus()
    {
        _statusLength.Text = $"{_editor.TextLength} chars";
    }

    private void UpdateStats(int mathCount, int errorCount)
    {
        _statusStats.Text = errorCount > 0 ? $"Math {mathCount}, {errorCount} error{(errorCount == 1 ? string.Empty : "s")}" : $"Math {mathCount}";
        _statusStats.ForeColor = errorCount > 0 ? Color.Firebrick : SystemColors.ControlText;
    }

    private void SetStatus(string text)
    {
        _statusMessage.Text = text;
        _statusMessage.ToolTipText = text.Length > 60 ? text : string.Empty;
    }

    private void ToggleEditor()
    {
        if (_isExporting)
        {
            return;
        }
        _split.Panel1Collapsed = !_split.Panel1Collapsed;
        SetStatus(_split.Panel1Collapsed ? "Editor hidden (press F9 to show it)" : "Editor shown");
        if (!_split.Panel1Collapsed)
        {
            _editor.Focus();
        }
    }

    // --------------------------------------------------------------- Files ----

    private void NewDocument()
    {
        if (_isExporting || !ConfirmDiscardChanges())
        {
            return;
        }
        LoadTextIntoEditor(string.Empty, null);
        SetStatus("New blank document created");
        _editor.Focus();
    }

    private void OpenDocument()
    {
        if (_isExporting || !ConfirmDiscardChanges())
        {
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "Open Document",
            Filter = FileFilter,
            CheckFileExists = true,
            Multiselect = false,
            RestoreDirectory = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            LoadFile(dialog.FileName);
        }
    }

    private void LoadFile(string path)
    {
        try
        {
            var text = File.ReadAllText(path);
            LoadTextIntoEditor(text, Path.GetFullPath(path));
            SetStatus("Opened: " + _currentPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not open file:\n\n" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadTextIntoEditor(string text, string? path)
    {
        _suppressEditorEvents = true;
        try
        {
            _editor.Text = text;
            _editor.Select(0, 0);
            _editor.ClearUndo();
            _editor.ScrollToCaret();
        }
        finally
        {
            _suppressEditorEvents = false;
        }

        _currentPath = path;
        _dirty = false;
        UpdateTitle();
        UpdateCaretStatus();
        UpdateLengthStatus();

        if (_webReady && !_isExporting)
        {
            _renderTimer.Stop();
            _ = RenderPreviewAsync(true);
        }
    }

    private bool SaveDocument()
    {
        if (_isExporting)
        {
            return false;
        }
        if (_currentPath == null)
        {
            return SaveDocumentAs();
        }
        return WriteToFile(_currentPath);
    }

    private bool SaveDocumentAs()
    {
        if (_isExporting)
        {
            return false;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Save Document",
            Filter = "Markdown document (*.md)|*.md|LaTeX text (*.tex)|*.tex|Text file (*.txt)|*.txt|All files (*.*)|*.*",
            DefaultExt = "md",
            AddExtension = true,
            OverwritePrompt = true,
            RestoreDirectory = true,
            FileName = _currentPath != null ? Path.GetFileName(_currentPath) : "Untitled.md"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return false;
        }
        return WriteToFile(dialog.FileName);
    }

    private bool WriteToFile(string path)
    {
        try
        {
            File.WriteAllText(path, _editor.Text, new UTF8Encoding(false));
            _currentPath = Path.GetFullPath(path);
            _dirty = false;
            UpdateTitle();
            SetStatus("Saved: " + _currentPath);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not save file:\n\n" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private bool ConfirmDiscardChanges()
    {
        if (!_dirty)
        {
            return true;
        }

        var result = MessageBox.Show(
            this,
            "The document has been modified. Save changes?",
            AppName,
            MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button1);

        if (result == DialogResult.Cancel)
        {
            return false;
        }
        if (result == DialogResult.Yes)
        {
            return SaveDocument();
        }
        return true;
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_isExporting)
        {
            e.Cancel = true;
            return;
        }
        if (!ConfirmDiscardChanges())
        {
            e.Cancel = true;
        }
    }

    private static bool ClipboardContainsText()
    {
        try
        {
            return Clipboard.ContainsText();
        }
        catch
        {
            return false;
        }
    }

    // ------------------------------------------------------------ Drag/drop ----

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        e.Effect = !_isExporting && e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (_isExporting || e.Data == null)
        {
            return;
        }
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
        {
            return;
        }

        var path = files[0];
        if (!File.Exists(path) || !ConfirmDiscardChanges())
        {
            return;
        }
        LoadFile(path);
    }

    // -------------------------------------------------------------- Export ----

    private async Task ExportPngAsync()
    {
        if (_isExporting)
        {
            return;
        }
        if (!_webReady || _webView.CoreWebView2 == null)
        {
            MessageBox.Show(this, "The preview engine is not ready yet. Please try again in a moment.", AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _renderTimer.Stop();
        if (!await RenderPreviewAsync(false))
        {
            return;
        }

        var baseName = _currentPath != null ? Path.GetFileNameWithoutExtension(_currentPath) : "Untitled";
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "Untitled";
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Export PNG",
            Filter = "PNG image (*.png)|*.png",
            DefaultExt = "png",
            AddExtension = true,
            OverwritePrompt = true,
            RestoreDirectory = true,
            FileName = baseName + ".png"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _isExporting = true;
        SetBusy(true);
        SetStatus("Exporting PNG…");
        try
        {
            var result = await PngExportService.ExportAsync(_webView.CoreWebView2, 2.0, dialog.FileName);
            var message = $"Exported PNG: {result.WidthPx} × {result.HeightPx} px";
            if (result.ScaleCapped)
            {
                message += " (document too long; export scale reduced automatically)";
            }
            SetStatus(message + " · " + result.Path);
        }
        catch (Exception ex)
        {
            SetStatus("Export failed");
            MessageBox.Show(this, "Failed to export PNG:\n\n" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _isExporting = false;
            if (!IsDisposed)
            {
                SetBusy(false);
            }
        }
    }

    private void SetBusy(bool busy)
    {
        _menu.Enabled = !busy;
        _toolBar.Enabled = !busy;
        _editor.ReadOnly = busy;
        UseWaitCursor = busy;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _renderTimer.Dispose();
            _editorMenu.Dispose();
        }
        base.Dispose(disposing);
    }

    // ---------------------------------------------------------------- Help ----

    private void ShowSyntaxHelp()
    {
        const string text =
            "Math syntax:\n" +
            "  Inline math: $...$ or \\(...\\)\n" +
            "  Display math: $$...$$, \\[...\\], \\begin{equation}...\\end{equation}\n" +
            "  Multi-line environments: \\begin{aligned}, \\begin{align}, \\begin{pmatrix}, \\begin{cases}, ...\n\n" +
            "Markdown: headings, lists, quotes, tables, code blocks, links, images and other common syntax.\n\n" +
            "Notes:\n" +
            "  - Content inside code blocks and inline code is never parsed as math.\n" +
            "  - Raw HTML tags are shown as plain text.\n" +
            "  - Math is rendered by KaTeX, which supports a subset of LaTeX commands (for example \\label and \\ref are not supported).\n" +
            "  - A math error is shown in place in the preview and does not affect the rest of the document.\n\n" +
            "Shortcuts: Ctrl+N New, Ctrl+O Open, Ctrl+S Save, Ctrl+E Export PNG,\n" +
            "           F5 Re-render, F9 Hide/Show editor.";
        MessageBox.Show(this, text, "Syntax Help - " + AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowAbout()
    {
        const string text =
            "weblatez 0.0.1a\n\n" +
            "A small Markdown + LaTeX math renderer that can export a whole document as a PNG image.\n\n" +
            "Rendering: markdown-it (MIT), KaTeX (MIT)\n" +
            "Preview engine: Microsoft Edge WebView2\n" +
            "Windowing: Windows Forms (.NET 8)";
        MessageBox.Show(this, text, "About " + AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
