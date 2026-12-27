# weblatez

一个专注于 **Markdown + LaTeX 数学公式** 的轻量 Windows 桌面渲染器：左边写文档，右边实时预览公式，完成后可把整篇文档导出为高分辨率 PNG。

界面只使用 Windows 原生窗口、菜单栏、工具栏和状态栏，不做自定义标题栏或花哨皮肤。

![weblatez 界面截图](docs/screenshot.png)

## 功能

- **实时预览**：编辑 Markdown 时自动重新渲染，无需手动刷新。
- **数学公式**：支持行内与独立公式，使用 KaTeX 渲染，清晰度与网页公式一致。
- **PNG 导出**：把整篇文档（含公式、表格、代码块、引用）渲染成一张白底 PNG；默认 2 倍分辨率（约 1800 像素宽）。
- **文件操作**：新建、打开、保存、另存为；支持把 `.md` / `.markdown` / `.tex` / `.txt` 文件拖到编辑区打开；保存为 UTF-8。
- **错误定位**：公式写错时只在原位置显示红色错误框（含原始写法和 KaTeX 报错），不影响文档其他部分。
- **原生窗口**：标准 WinForms 窗口、菜单、工具栏、状态栏、系统标题栏与系统对话框；编辑区支持撤销/重做和纯文本粘贴。
- **离线可用**：markdown-it、KaTeX 与字体全部内置在 `wwwroot/vendor`，不依赖 CDN 或联网。
- **命令行导出**：附带 `--export` 无界面批量导出模式，方便脚本调用。

## 快速开始

仓库里已包含构建好的 `dist/`，直接运行即可：

1. 双击 `dist\weblatez.exe`（或根目录的 `run.bat`）。
2. 左侧编辑 Markdown / LaTeX，右侧实时预览。
3. 点击工具栏 **导出 PNG**（或按 `Ctrl+E`），选择保存位置，即可得到整篇文档的 PNG。

运行环境：

- Windows 10 / 11（x64）
- Microsoft Edge WebView2 Runtime（Windows 11 及大多数 Windows 10 已自带；缺失时程序会提示，可从 <https://developer.microsoft.com/microsoft-edge/webview2/> 安装）
- .NET 8 Desktop Runtime（`dist/` 为框架依赖发布；本机已具备。若需要完全独立的可执行文件，可按下方“从源码构建”使用自包含发布）

## 快捷键

| 快捷键 | 功能 |
| --- | --- |
| `Ctrl+N` | 新建空白文档 |
| `Ctrl+O` | 打开文档 |
| `Ctrl+S` | 保存 |
| `Ctrl+Shift+S` | 另存为 |
| `Ctrl+E` | 导出 PNG |
| `F5` | 重新渲染 |
| `F9` | 隐藏 / 显示左侧编辑区（只读预览模式） |
| `Ctrl+Z` / `Ctrl+Y` | 撤销 / 重做 |
| `Ctrl+V` | 纯文本粘贴（不会带入网页字体和颜色） |

## 支持的写法

### 数学公式

| 类型 | 写法 | 示例 |
| --- | --- | --- |
| 行内公式 | `$...$`、`\(...\)` | `$e^{i\pi}+1=0$` |
| 独立公式 | `$$...$$`、`\[...\]` | `$$\int_0^1 x^2\,dx = \frac{1}{3}$$` |
| LaTeX 环境 | `\begin{...}...\end{...}` | `\begin{aligned}...\end{aligned}`、`align*`、`pmatrix`、`bmatrix`、`cases`、`gather` 等 |

- 代码块（```` ``` ````）和行内代码（`` `...` ``）中的内容保持原样，不会被当作公式解析。
- 行内公式的 `$` 紧邻空白时不解析；像 `$5 and $10` 这样的价格写法、以及 `\$` 转义都不会误判为公式。
- 公式由 **KaTeX** 渲染，支持其命令子集；`\label`、`\eqref`、`\ref` 等交叉引用命令不支持（可用 `\tag` 手动编号）。
- 公式写错时预览会显示错误框，例如：

  ![公式错误提示示例](docs/export-error-sample.png)

### Markdown

标题、段落、粗体/斜体、有序/无序列表、引用、链接、图片、GFM 表格、行内代码、围栏代码块、分隔线等 `markdown-it` 默认支持的语法。

- 原始 HTML 标签按普通文本显示（`html: false`），不会执行脚本或嵌入标签。
- 点击 `http(s)://` 或 `mailto:` 链接会用系统默认浏览器打开，不会让预览区跳转。
- 文档中的远程图片可以正常加载；导出时会最多等待 5 秒让图片加载完成。

## PNG 导出说明

- 导出的是**整篇文档**（不是当前可见区域）：程序临时把预览切换为 900 CSS 像素宽的白色页面（四周留白），用 Chromium 截取整页后恢复原预览布局。
- 默认导出倍率为 **2 倍**，即约 **1800 像素宽**，公式和文字清晰；可在命令行用 `--scale` 指定大于 0 且不超过 4 的倍率（常用 1～3）。
- Chromium 单张截图有尺寸上限，程序把最大边限制在 **16000 像素**；超长文档会自动降低倍率并在状态栏/命令行提示，不会生成损坏的图片。
- 导出内容与预览一致：标题层级、表格、代码块、引用、公式错误框都会保留。
- 界面中点击“导出 PNG”后，状态栏会显示实际像素尺寸和保存路径。

示例导出图（1800 × 2538）：

![示例导出 PNG](docs/export-sample.png)

## 命令行用法

```bat
:: 打开图形界面（可附带要打开的文档）
dist\weblatez.exe
dist\weblatez.exe D:\notes\math.md

:: 无界面导出整篇文档为 PNG（默认 2 倍）
dist\weblatez.exe --export D:\notes\math.md D:\notes\math.png

:: 指定倍率（大于 0 且不超过 4）
dist\weblatez.exe --export D:\notes\math.md D:\notes\math@3x.png --scale 3

:: 查看帮助
dist\weblatez.exe --help
```

- 成功时退出码为 `0`，并在标准输出打印 PNG 路径和实际像素尺寸。
- 参数错误或导出失败时退出码非 `0`，错误信息写到标准错误。
- 输出目录不存在时会自动创建。

## 从源码构建

需要：.NET 8 SDK、Node.js 18+。

```bat
npm install
npm run vendor      :: 把 markdown-it / KaTeX 浏览器文件复制到 src\Weblatez\wwwroot\vendor
npm test            :: 运行 18 项渲染单元测试
dotnet build src\Weblatez\Weblatez.csproj -c Release
npm run publish     :: 发布到 dist\
run.bat             :: 启动 dist\weblatez.exe
```

若需要不依赖 .NET 运行时的单文件版本，可执行（输出到 `dist-portable\`，体积约 65 MB）：

```bat
dotnet publish src\Weblatez\Weblatez.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist-portable
```

> 单文件版首次启动时会解压运行时文件；如果系统临时目录不可写（部分受控环境），请使用 `dist\` 的框架依赖版本。

## 项目结构

```text
weblatez/
├─ dist/                         已发布的程序（weblatez.exe + wwwroot 等）
├─ run.bat                       启动 dist\weblatez.exe
├─ docs/                         README 用截图
├─ package.json                  npm 脚本与 markdown-it / KaTeX 依赖
├─ scripts/
│  ├─ copy-vendor.js             复制浏览器端依赖到 wwwroot\vendor
│  └─ make-icon.ps1              生成应用图标（可选）
├─ tests/
│  └─ renderer.test.js           Node 单元测试（渲染核心）
└─ src/Weblatez/
   ├─ Weblatez.csproj
   ├─ Program.cs                 入口：图形界面 / --export / --help
   ├─ MainForm.cs                原生 WinForms 主窗口与文件、编辑、导出逻辑
   ├─ HeadlessExportForm.cs      命令行导出用的离屏窗口
   ├─ WebViewBootstrap.cs        WebView2 初始化、本地资源服务、沙箱回退
   ├─ PngExportService.cs        DevTools 截图并写出 PNG
   ├─ Assets/app.ico
   └─ wwwroot/
      ├─ index.html              预览页面骨架
      ├─ app.js                  与宿主通信、渲染入口、导出布局
      ├─ renderer.js             Markdown + LaTeX 渲染核心（浏览器 / Node 通用）
      ├─ styles.css              简洁文档样式与导出样式
      ├─ sample.md               启动时显示的示例文档
      └─ vendor/                 markdown-it、KaTeX、字体及许可证
```

## 实现要点

- **渲染核心**：`renderer.js` 给 markdown-it 注册了 `math_block` 与 `math_inline` 规则，支持 `$...$`、`\(...\)`、`$$...$$`、`\[...\]` 以及 `\begin{env}...\end{env}`；代码块和行内代码由 markdown-it 先行消费，因此公式规则不会误伤代码。
- **预览页面**：WebView2 通过 `WebResourceRequested` 从 `wwwroot` 直接提供文件，页面运行在私有源 `https://weblatez.example`，离线、无需本地端口，也不依赖虚拟主机目录映射。
- **PNG 导出**：JS 切换到导出样式并返回文档区域；宿主通过 `Page.captureScreenshot`（`captureBeyondViewport`）截取整页；最后恢复预览样式。
- **沙箱回退**：默认以正常 Chromium 沙箱启动 WebView2。如果宿主环境无法创建沙箱渲染进程（例如某些受控/自动化会话），渲染进程会在加载前崩溃；程序检测到后会自动重建 WebView 控件并以 `--no-sandbox` 重试，用户无需手动设置。
- **窗口**：主窗体使用 TableLayoutPanel + MenuStrip + ToolStrip + SplitContainer（RichTextBox + WebView2）+ StatusStrip，全部为系统标准控件。

## 已知限制

- 文本文件按 UTF-8 读写（`File.ReadAllText` 会自动识别 BOM）；不自动识别 GBK/GB18030 编码。
- 数学公式支持范围以 KaTeX 为准，不是完整 LaTeX 编译器；不支持文档级命令、宏定义文件、TikZ 等。
- 导出为单张长图，不自动分页；超过 16000 像素高时会自动降低倍率。
- 超长公式块在预览中横向滚动；导出时按 900px 宽度排版，过宽的公式会被页面宽度裁剪。
- `dist/` 是框架依赖发布，需要 .NET 8 Desktop Runtime；如要免运行时依赖，请使用上面的单文件发布命令。

## 第三方组件

- [markdown-it](https://github.com/markdown-it/markdown-it) 14.4.1 — MIT
- [KaTeX](https://katex.org/) 0.16.47 — MIT
- Microsoft Edge WebView2 — 随 Windows 提供的系统组件

对应许可证文件位于 `src/Weblatez/wwwroot/vendor/`。
