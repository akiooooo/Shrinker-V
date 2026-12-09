// =============================================================================
//  WAKA GTA V Shrinker v2  —  полная переработка с нуля
//  Фикс: Defragment(rpf,null,TRUE) — рекурсивно сохраняет вложенные RPF
// =============================================================================
using CodeWalker.GameFiles;
using CodeWalker.Utils;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// ─────────────────────────────────────────────────────────────────────────────
//  ENTRY POINT
// ─────────────────────────────────────────────────────────────────────────────
internal static class Program
{
    private static readonly string[] EmbedNames =
    {
        "CodeWalker.Core.dll", "SharpDX.dll", "SharpDX.Mathematics.dll"
    };

    [STAThread]
    private static void Main()
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
        PrepareRuntime();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (s, e) => ShowFatal(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            ShowFatal(e.ExceptionObject as Exception);
        Application.Run(new MainForm());
    }

    private static void ShowFatal(Exception ex)
    {
        try { MessageBox.Show(ex != null ? ex.ToString() : "Unknown error",
            "Shrinker V by akiooo — Fatal Error",
            MessageBoxButtons.OK, MessageBoxIcon.Error); }
        catch { }
    }

    private static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
    {
        var name = new AssemblyName(args.Name).Name + ".dll";
        foreach (var dir in WakaPaths.DependencyDirs())
        {
            var p = Path.Combine(dir, name);
            if (File.Exists(p)) try { return Assembly.LoadFrom(p); } catch { }
        }
        return LoadFromResource(name);
    }

    private static Assembly LoadFromResource(string name)
    {
        var asm = Assembly.GetExecutingAssembly();
        var res = asm.GetManifestResourceNames()
            .FirstOrDefault(r => r.EndsWith(name, StringComparison.OrdinalIgnoreCase));
        if (res == null) return null;
        using (var s = asm.GetManifestResourceStream(res))
        {
            if (s == null) return null;
            var b = new byte[s.Length]; s.Read(b, 0, b.Length);
            return Assembly.Load(b);
        }
    }

    internal static void PrepareRuntime()
    {
        var rt = WakaPaths.RuntimeDir;
        try { Directory.CreateDirectory(rt); } catch { }
        foreach (var n in EmbedNames)
        {
            var dst = Path.Combine(rt, n);
            try { EmbeddedAssets.Extract(n, Path.Combine(WakaPaths.ExeDir, n), dst); }
            catch { }
        }
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  PATHS
// ─────────────────────────────────────────────────────────────────────────────
internal static class WakaPaths
{
    public static readonly string ExeDir;
    public static readonly string Desktop;
    public static readonly string RuntimeDir;
    public static readonly string ArchiveFixDir;
    public static readonly string ArchiveFixExe;
    public static readonly string AesKeyPath;

    static WakaPaths()
    {
        ExeDir = Path.GetFullPath(
            AppDomain.CurrentDomain.BaseDirectory ?? Environment.CurrentDirectory);
        Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        RuntimeDir    = ResolveRuntime();
        ArchiveFixDir = ResolveArchiveFix();
        ArchiveFixExe = Path.Combine(ArchiveFixDir, "ArchiveFix.exe");
        AesKeyPath    = Path.Combine(ArchiveFixDir, "gtav_aes_key.dat");
    }

    private static string ResolveRuntime()
    {
        var candidates = new[]
        {
            Path.Combine(ExeDir, ".waka_safe_runtime", "managed_runtime"),
            Path.Combine(Desktop, "Mods", "WAKA", ".waka_safe_runtime", "managed_runtime"),
            Path.Combine(Path.GetTempPath(), "waka_managed_rt")
        };
        foreach (var c in candidates)
            try { Directory.CreateDirectory(c); return c; } catch { }
        return Path.Combine(Path.GetTempPath(), "waka_managed_rt");
    }

    private static string ResolveArchiveFix()
    {
        var candidates = new[]
        {
            Path.Combine(ExeDir, ".waka_safe_runtime", "archivefix_runtime"),
            Path.Combine(ExeDir, "ArchiveFix"),
            Path.Combine(Desktop, "ArchiveFix"),
            ExeDir
        };
        foreach (var c in candidates)
            if (!string.IsNullOrEmpty(c) && File.Exists(Path.Combine(c, "ArchiveFix.exe")))
                return c;
        return ExeDir;
    }

    public static IEnumerable<string> DependencyDirs()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dirs = new[]
        {
            RuntimeDir,
            Path.Combine(ExeDir, ".waka_safe_runtime", "managed_runtime"),
            ExeDir,
            Path.Combine(Desktop, "CWM"),
            Path.Combine(Desktop, "CodeWalkerModified")
        };
        foreach (var d in dirs)
            if (!string.IsNullOrEmpty(d) && Directory.Exists(d) && seen.Add(d))
                yield return d;
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  EMBEDDED ASSETS
// ─────────────────────────────────────────────────────────────────────────────
internal static class EmbeddedAssets
{
    public static byte[] ReadBytes(string simpleName)
    {
        var asm = Assembly.GetExecutingAssembly();
        var res = asm.GetManifestResourceNames()
            .FirstOrDefault(r => r.EndsWith(simpleName, StringComparison.OrdinalIgnoreCase));
        if (res == null) return null;
        using (var s = asm.GetManifestResourceStream(res))
        {
            if (s == null) return null;
            var b = new byte[s.Length]; s.Read(b, 0, b.Length); return b;
        }
    }

    public static void Extract(string simpleName, string fallback, string destination)
    {
        if (File.Exists(destination)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? ".");
        var bytes = ReadBytes(simpleName);
        if (bytes != null) { File.WriteAllBytes(destination, bytes); return; }
        if (!string.IsNullOrEmpty(fallback) && File.Exists(fallback))
            File.Copy(fallback, destination, true);
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  LOGGER
// ─────────────────────────────────────────────────────────────────────────────
internal static class WakaLog
{
    private static readonly object _sync = new object();
    private static StreamWriter _writer;
    // PERF: раньше AutoFlush=true + FileOptions.WriteThrough означало
    // физический sync на диск на КАЖДУЮ строку. При ~2 строках на текстуру
    // и 100k текстур это 200k синхронных дисковых операций — главный тормоз.
    // Теперь: буфер 64 KB + фоновый флаш раз в 2 сек.
    private static System.Threading.Timer _flushTimer;

    public static void Init(string folder)
    {
        lock (_sync)
        {
            try
            {
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, "shrinker-v.log");
                _writer = new StreamWriter(
                    new FileStream(path, FileMode.Append, FileAccess.Write,
                        FileShare.ReadWrite, 65536, FileOptions.SequentialScan),
                    new UTF8Encoding(false)) { AutoFlush = false };
                _writer.WriteLine("=== Shrinker V by akiooo / Studio 08 " + DateTime.Now + " ===");
                _writer.Flush();
                _flushTimer = new System.Threading.Timer(
                    _ => Flush(), null, 2000, 2000);
            }
            catch { }
        }
    }

    public static void Write(string line)
    {
        lock (_sync) { try { if (_writer != null) _writer.WriteLine(line); } catch { } }
    }

    public static void Flush()
    {
        lock (_sync) { try { if (_writer != null) _writer.Flush(); } catch { } }
    }

    public static string LogPath
    {
        get
        {
            // return last known log path (best effort)
            return null;
        }
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  DARK THEME
// ─────────────────────────────────────────────────────────────────────────────
internal static class Dk
{
    public static readonly Color Bg0  = Color.FromArgb(15, 17, 24);
    public static readonly Color Bg1  = Color.FromArgb(23, 26, 36);
    public static readonly Color Bg2  = Color.FromArgb(30, 34, 46);
    public static readonly Color Bg3  = Color.FromArgb(36, 40, 54);
    public static readonly Color Acc  = Color.FromArgb(174, 156, 255);
    public static readonly Color AccH = Color.FromArgb(196, 181, 255);
    public static readonly Color AccD = Color.FromArgb(140, 120, 222);
    public static readonly Color Warn = Color.FromArgb(220, 160,  30);
    public static readonly Color Err  = Color.FromArgb(220,  60,  60);
    public static readonly Color Txt  = Color.FromArgb(220, 228, 240);
    public static readonly Color TxtM = Color.FromArgb(130, 145, 165);
    public static readonly Color TxtD = Color.FromArgb( 70,  82,  98);
    public static readonly Color Bdr  = Color.FromArgb( 38,  50,  65);

    public static Font FontBody(float size = 10f, FontStyle s = FontStyle.Regular)
    {
        foreach (var n in new[] { "Segoe UI Variable Text", "Segoe UI", "Arial" })
        {
            Font f = null;
            try { f = new Font(n, size, s, GraphicsUnit.Point); } catch { }
            if (f != null) return f;
        }
        return new Font(SystemFonts.MessageBoxFont.FontFamily, size, s, GraphicsUnit.Point);
    }

    public static Font FontMono(float size = 9.5f, FontStyle s = FontStyle.Regular)
    {
        foreach (var n in new[] { "Cascadia Mono", "Consolas", "Courier New" })
        {
            Font f = null;
            try { f = new Font(n, size, s, GraphicsUnit.Point); } catch { }
            if (f != null) return f;
        }
        return new Font(FontFamily.GenericMonospace, size, s, GraphicsUnit.Point);
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  CUSTOM CONTROLS
// ─────────────────────────────────────────────────────────────────────────────
internal sealed class DarkButton : Button
{
    private bool _hover, _down;
    public bool Accent { get; set; }
    public Color FillColor { get; set; }

    public DarkButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        ForeColor  = Dk.Txt;
        Font       = Dk.FontBody(10f);
        FillColor  = Dk.Bg3;
        Cursor     = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true;  Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true;  Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e)   { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Clear corners with parent background so rounded edges look clean
        Color parentBg = Parent != null ? Parent.BackColor : Dk.Bg0;
        g.Clear(parentBg);
        var rc = new Rectangle(0, 0, Width - 1, Height - 1);
        Color bg;
        if (Accent)
            bg = _down ? Dk.AccD : (_hover ? Dk.AccH : Dk.Acc);
        else
            bg = _down ? Dk.Bg2 : (_hover ? Lighten(FillColor, 12) : FillColor);

        using (var path = RoundRect(rc, 7))
        using (var fill = new SolidBrush(bg))
            g.FillPath(fill, path);

        Color fg = Accent ? Color.FromArgb(10, 15, 10) : ForeColor;
        TextRenderer.DrawText(g, Text, Font, rc, fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine);
    }

    private static Color Lighten(Color c, int a)
    {
        return Color.FromArgb(c.A, Math.Min(255, c.R + a), Math.Min(255, c.G + a), Math.Min(255, c.B + a));
    }

    private static GraphicsPath RoundRect(Rectangle r, int rad)
    {
        var p = new GraphicsPath(); int d = rad * 2;
        p.AddArc(r.X,        r.Y,        d, d, 180, 90);
        p.AddArc(r.Right-d,  r.Y,        d, d, 270, 90);
        p.AddArc(r.Right-d,  r.Bottom-d, d, d,   0, 90);
        p.AddArc(r.X,        r.Bottom-d, d, d,  90, 90);
        p.CloseFigure(); return p;
    }
}

internal sealed class DarkToggle : CheckBox
{
    public DarkToggle()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Appearance = Appearance.Button;
        FlatStyle  = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        ForeColor  = Dk.Txt;
        Font       = Dk.FontBody(9.5f);
        Cursor     = Cursors.Hand;
        TextAlign  = ContentAlignment.MiddleCenter;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent != null && Parent.BackColor.A != 0 ? Parent.BackColor : Dk.Bg1);
        bool segment = Text.StartsWith("×") || Text == "MAX";
        Color foreground = Enabled ? Dk.Txt : Dk.TxtD;
        if (segment) {
            var rect = new Rectangle(0,0,Width-1,Height-1);
            using(var path = Pill(rect,8)) {
                using(var fill = new SolidBrush(Checked && Enabled ? Color.FromArgb(65,55,94) : Dk.Bg3)) g.FillPath(fill,path);
                using(var border = new Pen(Checked && Enabled ? Dk.Acc : Dk.Bdr,1)) g.DrawPath(border,path);
            }
            TextRenderer.DrawText(g,Text,Font,rect,Checked && Enabled ? Dk.AccH : foreground,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        } else {
            var track = new Rectangle(Width-42,(Height-22)/2,40,22);
            using(var path = Pill(track,11)) using(var fill = new SolidBrush(Checked && Enabled ? Dk.Acc : Dk.Bg3)) g.FillPath(fill,path);
            int x = Checked ? track.Right-19 : track.Left+3;
            using(var knob = new SolidBrush(!Enabled ? Dk.TxtD : Checked ? Dk.Bg0 : Dk.TxtM)) g.FillEllipse(knob,x,track.Top+3,16,16);
            TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,Width-54,Height),foreground,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        }
        if(Focused) ControlPaint.DrawFocusRectangle(g,new Rectangle(2,2,Width-5,Height-5),Dk.TxtM,BackColor);
    }
    private static GraphicsPath Pill(Rectangle r, int radius)
    {
        int d=radius*2; var p=new GraphicsPath();
        p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90); p.CloseFigure(); return p;
    }

}

internal sealed class DarkTextBox : TextBox
{
    public DarkTextBox()
    {
        BackColor   = Dk.Bg3;
        ForeColor   = Dk.Txt;
        BorderStyle = BorderStyle.None;
        Font        = Dk.FontBody(10f);
    }
}

internal sealed class DarkLogBox : RichTextBox
{
    // .NET 4.0 не поддерживает tuples — используем простую пару
    private struct LogEntry { public string Msg; public Color Col; }

    // Буфер строк — накапливаем здесь, сбрасываем батчем через _timer
    private readonly Queue<LogEntry> _queue = new Queue<LogEntry>();
    private readonly System.Windows.Forms.Timer _timer;
    private const int MAX_CHARS = 300000; // Порог обрезки

    // Защита от принудительного скролла: если юзер мотнул вверх — не прыгаем вниз
    private bool _userScrolledUp = false;

    public DarkLogBox()
    {
        BackColor   = Dk.Bg0;
        ForeColor   = Dk.Acc;
        ReadOnly    = true;
        BorderStyle = BorderStyle.None;
        Font        = Dk.FontMono(9f);
        ScrollBars  = RichTextBoxScrollBars.Vertical;
        WordWrap    = false;

        _timer = new System.Windows.Forms.Timer { Interval = 80 };
        _timer.Tick += FlushQueue;
        _timer.Start();
    }

    // Вызывается из любого потока — просто кладём в очередь
    public void EnqueueLine(string msg, Color color)
    {
        lock (_queue) _queue.Enqueue(new LogEntry { Msg = msg, Col = color });
    }

    // AppendColored (old API) теперь тоже идёт через очередь
    public void AppendColored(string msg, Color color)
    {
        EnqueueLine(msg, color);
    }

    // Перехватываем скролл мышью / клавишами
    protected override void WndProc(ref Message m)
    {
        const int WM_VSCROLL   = 0x0115;
        const int WM_MOUSEWHEEL = 0x020A;
        const int SB_BOTTOM    = 7;

        base.WndProc(ref m);

        if (m.Msg == WM_MOUSEWHEEL)
        {
            // delta > 0 → скролл вверх
            int delta = (short)(m.WParam.ToInt64() >> 16);
            if (delta > 0)
                _userScrolledUp = true;
            else
                _userScrolledUp = !IsScrolledToBottom();
        }
        else if (m.Msg == WM_VSCROLL)
        {
            int cmd = m.WParam.ToInt32() & 0xFFFF;
            if (cmd == SB_BOTTOM)
                _userScrolledUp = false;
            else
                _userScrolledUp = !IsScrolledToBottom();
        }
    }

    // Вызывается таймером в UI-потоке — батч-сброс
    private void FlushQueue(object sender, EventArgs e)
    {
        LogEntry[] batch;
        lock (_queue)
        {
            if (_queue.Count == 0) return;
            batch = _queue.ToArray();
            _queue.Clear();
        }

        // Пересчитываем «снизу ли» только если юзер явно не мотал вверх
        bool wasAtBottom = !_userScrolledUp && IsScrolledToBottom();
        SuspendPaint();
        try
        {
            // Обрезаем начало если накопилось слишком много
            if (TextLength + batch.Length * 80 > MAX_CHARS)
            {
                int trim = Math.Max(0, TextLength - MAX_CHARS / 2);
                if (trim > 0) { Select(0, trim); SelectedText = ""; }
            }
            SelectionStart  = TextLength;
            SelectionLength = 0;
            foreach (var entry in batch)
            {
                SelectionStart  = TextLength;
                SelectionLength = 0;
                SelectionColor  = entry.Col;
                AppendText(entry.Msg + "\n");
            }
            SelectionColor = Dk.Acc;
        }
        finally
        {
            ResumePaint();
        }

        if (wasAtBottom) ScrollToBottom();
    }

    private bool IsScrolledToBottom()
    {
        try { return TextLength > 0 && GetLineFromCharIndex(TextLength) == GetLineFromCharIndex(GetCharIndexFromPosition(new Point(0, Height - 5))); }
        catch { return true; }
    }

    private void ScrollToBottom()
    {
        try { SelectionStart = TextLength; ScrollToCaret(); } catch { }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SendMessage(IntPtr hWnd, int msg, bool wp, int lp);
    private const int WM_SETREDRAW = 0x000B;

    private void SuspendPaint()  { try { SendMessage(Handle, WM_SETREDRAW, false, 0); } catch { } }
    private void ResumePaint()   { try { SendMessage(Handle, WM_SETREDRAW, true,  0); Invalidate(); } catch { } }
}

// ─────────────────────────────────────────────────────────────────────────────
//  MAIN FORM
// ─────────────────────────────────────────────────────────────────────────────
internal sealed class MainForm : Form
{
    private DarkTextBox  _inputBox, _outputBox;
    private DarkButton   _inputBrowse, _outputBrowse;
    private DarkToggle   _f2, _f8, _f32, _fMax;
    private DarkToggle   _grayscale, _skipWeapons;
    private DarkToggle   _clothingF2, _clothingF8, _clothingF32, _clothingFMax, _clothingGrayscale;
    private DarkToggle   _pedsF2, _pedsF8, _pedsF32, _pedsFMax, _pedsGrayscale;
    private DarkToggle   _removeMap;
    private DarkToggle _compactAudio;
    private DarkToggle _protectCharacters, _onlyChanged, _keepVideo, _keepEffects, _verbose;
    private FlowLayoutPanel _settings;
    private DarkButton _analyzeBtn;
    private Label _summary;
    private NumericUpDown _threads, _minSize;
    private readonly Stopwatch _elapsed = new Stopwatch();
    private readonly System.Windows.Forms.Timer _clock = new System.Windows.Forms.Timer();
    private DarkButton   _startBtn;
    private Label        _statusLabel;
    private Panel        _progressTrack, _progressFill;
    private DarkLogBox   _log;
    private CancellationTokenSource _cts;
    private bool         _busy;
    private int _totalArchives;

    // Stats panel labels (6 cells in 2×3 grid)
    private Label _stRpf, _stTexShrunken, _stTexSkipped;
    private Label _stErrors, _stSize, _stSaved;

    public MainForm()
    {
        Text          = "Shrinker V by akiooo • Studio 08 • GTA V";
        MinimumSize   = new Size(1160, 740);
        Size          = new Size(1320, 920);
        BackColor     = Dk.Bg0;
        Font          = Dk.FontBody(10f);
        StartPosition = FormStartPosition.CenterScreen;
        BuildUI();
        _clock.Interval = 1000;
        _clock.Tick += (s, e) => { if (_busy) _summary.Text = "В работе  •  " + _elapsed.Elapsed.ToString(@"hh\:mm\:ss") + "  •  Остановка завершает текущий архив"; };
        _clock.Start();
        FormClosed += (s, e) => _clock.Dispose();
        LoadEmbeddedIcon();
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private void LoadEmbeddedIcon()
    {
        try
        {
            var asm = System.Reflection.Assembly.GetExecutingAssembly();
            using (var stream = asm.GetManifestResourceStream("AkioAppLogo.png"))
            {
                if (stream == null) return;
                using (var bmp = new System.Drawing.Bitmap(stream))
                {
                    IntPtr hIco = bmp.GetHicon();
                    try   { this.Icon = (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIco).Clone(); }
                    finally { DestroyIcon(hIco); }
                }
            }
        }
        catch { /* icon load failure is non-fatal */ }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_busy)
        {
            e.Cancel = true;
            MessageBox.Show(
                "Обработка в процессе.\nНажмите «Стоп» для остановки перед закрытием.",
                "Shrinker V", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        base.OnFormClosing(e);
    }

    // ── UI BUILD ─────────────────────────────────────────────────────────────
    private Control _pathSettings;
    private FlowLayoutPanel _advancedSettings;
    private DarkToggle _compressPeds;
    private Label _protectionNote;

    private static Label StudioText(string text, float size, Color color, int height)
    {
        return new Label { Text = text, Font = Dk.FontBody(size), ForeColor = color,
            Dock = DockStyle.Top, Height = height, BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    }

    private static Panel Card(string title, string description, int height)
    {
        var card = new Panel { BackColor = Dk.Bg1, Width = 460, Height = height, Padding = new Padding(18, 12, 18, 12), Margin = new Padding(0, 0, 0, 12) };
        card.Controls.Add(StudioText(description, 9f, Dk.TxtM, 26));
        card.Controls.Add(StudioText(title, 13f, Dk.Txt, 24));
        return card;
    }

    private static FlowLayoutPanel Segments(params DarkToggle[] toggles)
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, BackColor = Dk.Bg1 };
        foreach (var toggle in toggles) {
            toggle.Width = 76; toggle.Height = 34; toggle.Margin = new Padding(0, 0, 8, 0);
            toggle.AutoCheck = false;
            var selected = toggle;
            selected.Click += (s, e) => selected.Checked = true;
            selected.CheckedChanged += (s, e) => { if (selected.Checked) foreach (var other in toggles) if (other != selected) other.Checked = false; };
            row.Controls.Add(toggle);
        }
        return row;
    }

    private static void AddCardControls(Panel card, params Control[] controls)
    {
        // Dock ordering: title, description, then supplied controls.
        foreach (var c in controls) { c.Dock = DockStyle.Top; card.Controls.Add(c); c.BringToFront(); }
        card.Height = card.Padding.Vertical + 50 + controls.Sum(c => c.Height) + 4;
    }

    private static void ResponsiveCards(FlowLayoutPanel panel)
    {
        panel.SizeChanged += (s, e) => {
            int width = Math.Max(280, panel.ClientSize.Width - panel.Padding.Horizontal - 20);
            foreach (Control card in panel.Controls) card.Width = width;
        };
    }

    private void BuildUI()
    {
        SuspendLayout();
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Dk.Bg0 };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var sidebar = new Panel { Dock = DockStyle.Fill, BackColor = Dk.Bg1, Padding = new Padding(18, 26, 18, 18), Margin = new Padding(0) };
        var brand = StudioText("WAKA", 24, Dk.Txt, 42); brand.Font = Dk.FontBody(24, FontStyle.Bold);
        var sub = StudioText("S T U D I O   /   0 2", 8, Dk.Acc, 28);
        var nav = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 184, FlowDirection = FlowDirection.TopDown, Padding = new Padding(0, 28, 0, 0) };
        var navMain = new DarkButton { Text = "01   Сжатие", Width = 132, Height = 42, Accent = true, Margin = new Padding(0,0,0,8) };
        var navAdvanced = new DarkButton { Text = "02   Параметры", Width = 132, Height = 42, FillColor = Dk.Bg1, Margin = new Padding(0,0,0,8) };
        var navLog = new DarkButton { Text = "03   Журнал", Width = 132, Height = 42, FillColor = Dk.Bg1 };
        nav.Controls.AddRange(new Control[] { navMain, navAdvanced, navLog });
        sidebar.Controls.Add(nav); sidebar.Controls.Add(sub); sidebar.Controls.Add(brand);
        var sideNote = StudioText("GTA V\nЛокальная обработка\nRPF / YTD / YDR / YDD", 8.5f, Dk.TxtM, 90); sideNote.Dock = DockStyle.Bottom; sidebar.Controls.Add(sideNote);
        shell.Controls.Add(sidebar, 0, 0);

        var workspace = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(24, 8, 24, 12), Margin = new Padding(0), BackColor = Dk.Bg0 };
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 138));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
        var header = new Panel { Dock = DockStyle.Fill };
        var headline = StudioText("Меньше размер. Ваши правила.", 22, Dk.Txt, 42); headline.Font = Dk.FontBody(22, FontStyle.Bold);
        header.Controls.Add(StudioText("Настройте окружение и NPC. Сохраните внешний вид своего персонажа.", 10, Dk.TxtM, 30));
        header.Controls.Add(headline); workspace.Controls.Add(header,0,0);

        var paths = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Dk.Bg1, Padding = new Padding(18,12,18,12), ColumnCount = 2, RowCount = 2, Margin = new Padding(0,0,0,14) };
        paths.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); paths.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        paths.RowStyles.Add(new RowStyle(SizeType.Absolute,28)); paths.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        paths.Controls.Add(StudioText("01  ИСТОЧНИК  /  Папка GTA V или dlcpacks", 9, Dk.TxtM,28),0,0);
        paths.Controls.Add(StudioText("02  РЕЗУЛЬТАТ  /  Отдельная папка",9,Dk.TxtM,28),1,0);
        paths.Controls.Add(StudioPath(ref _inputBox,ref _inputBrowse),0,1);
        paths.Controls.Add(StudioPath(ref _outputBox,ref _outputBrowse),1,1);
        _inputBrowse.Click += (s,e)=>Browse(_inputBox); _outputBrowse.Click += (s,e)=>Browse(_outputBox);
        _pathSettings = paths; workspace.Controls.Add(paths,0,1);

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55)); content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));
        var settingsHost = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0,0,18,0) };
        _settings = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Dk.Bg0, Margin = new Padding(0) };
        _advancedSettings = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Dk.Bg0, Visible = false };
        ResponsiveCards(_settings); ResponsiveCards(_advancedSettings);

        var quality = Card("Окружение", "Разрешение текстур мира. ×8 уменьшает обе стороны в 8 раз.", 206);
        var presets = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34 };
        foreach (string name in new[] { "Бережный", "Баланс", "Сильный", "MAX" }) {
            var b = new DarkButton { Text = name, Width = 83, Height = 30, Font = Dk.FontBody(9), Margin = new Padding(0,0,4,0) };
            string choice = name; b.Click += (s,e)=>ApplyPreset(choice); presets.Controls.Add(b);
        }
        _f2 = Toggle("×2",76,34); _f8 = Toggle("×8",76,34); _f32 = Toggle("×32",76,34); _fMax = Toggle("MAX",76,34); _f8.Checked = true;
        _grayscale = Toggle("Чёрно-белые текстуры мира",380,30);
        AddCardControls(quality,presets,Segments(_f2,_f8,_f32,_fMax),_grayscale);
        _settings.Controls.Add(quality);

        var player = Card("Ваш персонаж", "GTA Online + Майкл, Франклин и Тревор", 150);
        _protectCharacters = Toggle("Сохранять игрока без изменений",380,32); _protectCharacters.Checked = true;
        _protectionNote = StudioText("Кожа, одежда, тату, волосы и аксессуары защищены.",9,Dk.Acc,26);
        AddCardControls(player,_protectCharacters,_protectionNote); _settings.Controls.Add(player);

        var npc = Card("Педы и NPC", "Прохожие, сюжетные NPC и отдельные модели педов.", 194);
        _compressPeds = Toggle("Сжимать NPC отдельно от игрока",380,32); _compressPeds.Checked = true;
        _pedsF2 = Toggle("×2",76,34); _pedsF8 = Toggle("×8",76,34); _pedsF32 = Toggle("×32",76,34); _pedsFMax = Toggle("MAX",76,34); _pedsF8.Checked = true;
        _pedsGrayscale = Toggle("Чёрно-белые текстуры NPC",380,30);
        AddCardControls(npc,_compressPeds,Segments(_pedsF2,_pedsF8,_pedsF32,_pedsFMax),_pedsGrayscale); _settings.Controls.Add(npc);

        var clothing = Card("Игрок / ручная настройка", "Доступно, только если защита игрока выключена.", 156);
        _clothingF2 = Toggle("×2",76,34); _clothingF8 = Toggle("×8",76,34); _clothingF32 = Toggle("×32",76,34); _clothingFMax = Toggle("MAX",76,34); _clothingF8.Checked = true;
        _clothingGrayscale = Toggle("Чёрно-белые текстуры игрока",380,34);
        AddCardControls(clothing,Segments(_clothingF2,_clothingF8,_clothingF32,_clothingFMax),_clothingGrayscale); _advancedSettings.Controls.Add(clothing);
        var media = Card("Содержимое игры", "Два DLC казино сохраняют исходный звук.",254);
        _onlyChanged = Toggle("Пропускать копии оригиналов",380,32); _onlyChanged.Checked = true;
        _compactAudio = Toggle("Компактный звук (тишина)",380,32);
        _keepVideo = Toggle("Сохранить видео / BIK",380,32); _keepVideo.Checked = true;
        _keepEffects = Toggle("Сохранить эффекты / YPT",380,32); _keepEffects.Checked = true;
        _skipWeapons = Toggle("Сохранить текстуры оружия",380,32); _skipWeapons.Checked = true;
        AddCardControls(media,_compactAudio,_onlyChanged,_keepVideo,_keepEffects,_skipWeapons); _advancedSettings.Controls.Add(media);
        var performance = Card("Производительность", "Потоки CPU                             Минимум текстуры, px",170);
        var limits = new FlowLayoutPanel { Height = 36, Dock = DockStyle.Top };
        _threads = new NumericUpDown { Minimum = 1, Maximum = Math.Max(1,Environment.ProcessorCount), Value = Math.Max(1,Environment.ProcessorCount/2), Width = 155, BackColor = Dk.Bg3, ForeColor = Dk.Txt, BorderStyle = BorderStyle.FixedSingle };
        _minSize = new NumericUpDown { Minimum = 4, Maximum = 256, Increment = 4, Value = 32, Width = 155, BackColor = Dk.Bg3, ForeColor = Dk.Txt, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(16,3,0,0) };
        limits.Controls.AddRange(new Control[]{_threads,_minSize});
        _verbose = Toggle("Подробный журнал текстур",380,34);
        AddCardControls(performance,limits,_verbose); _advancedSettings.Controls.Add(performance);
        var experimental = Card("Удаление карты", "Заменяет ресурсы мира заглушками. Меняет вид игры.",132);
        _removeMap = Toggle("Вырезать карту",380,34); AddCardControls(experimental,_removeMap); _advancedSettings.Controls.Add(experimental);
        _protectCharacters.CheckedChanged += (s,e)=>UpdateProtectionControls();
        _compressPeds.CheckedChanged += (s,e)=>UpdateProtectionControls(); UpdateProtectionControls();
        settingsHost.Controls.Add(_advancedSettings); settingsHost.Controls.Add(_settings); content.Controls.Add(settingsHost,0,0);

        var monitor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = new Padding(0) };
        monitor.RowStyles.Add(new RowStyle(SizeType.Absolute,34)); monitor.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
        monitor.RowStyles.Add(new RowStyle(SizeType.Absolute,198)); monitor.RowStyles.Add(new RowStyle(SizeType.Absolute,42)); monitor.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        _statusLabel = StudioText("Готов к работе",14,Dk.Txt,34); monitor.Controls.Add(_statusLabel,0,0);
        var progressArea = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0,15,0,20) };
        _progressTrack = new Panel { Dock = DockStyle.Fill, BackColor = Dk.Bg3 }; _progressFill = new Panel { BackColor = Dk.Acc, Width = 0, Dock = DockStyle.Left };
        _progressTrack.Controls.Add(_progressFill); progressArea.Controls.Add(_progressTrack); monitor.Controls.Add(progressArea,0,1);
        var stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Margin = new Padding(0) };
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        for(int i=0;i<3;i++) stats.RowStyles.Add(new RowStyle(SizeType.Percent,33.333f));
        _stRpf=StatTile("АРХИВЫ", "0 / 0"); _stTexShrunken=StatTile("ТЕКСТУР СЖАТО","0"); _stTexSkipped=StatTile("ПРОПУЩЕНО ТЕКСТУР","0"); _stErrors=StatTile("ОШИБКИ","0"); _stSize=StatTile("ДО → ПОСЛЕ","—"); _stSaved=StatTile("ОСВОБОЖДЕНО","—");
        var values = new[] {_stRpf,_stTexShrunken,_stTexSkipped,_stErrors,_stSize,_stSaved};
        for(int i=0;i<values.Length;i++) stats.Controls.Add(StudioStat(values[i]),i%2,i/2);
        monitor.Controls.Add(stats,0,2);
        var logBar = new Panel { Dock = DockStyle.Fill };
        logBar.Controls.Add(StudioText("ЖУРНАЛ СЕАНСА",8.5f,Dk.TxtM,40));
        var export = new DarkButton { Text = "Экспорт", Width = 88, Dock = DockStyle.Right, FillColor = Dk.Bg0, Font = Dk.FontBody(9) };
        export.Click += (s,e)=> { using(var d = new SaveFileDialog { Filter="Текстовый журнал|*.txt",FileName="waka-session.txt" }) if(d.ShowDialog(this)==DialogResult.OK) try { File.WriteAllText(d.FileName,_log.Text,Encoding.UTF8); } catch(Exception ex) { MessageBox.Show(this,ex.Message); } };
        logBar.Controls.Add(export); export.SendToBack(); monitor.Controls.Add(logBar,0,3);
        _log = new DarkLogBox { Dock = DockStyle.Fill, BackColor = Dk.Bg1, BorderStyle = BorderStyle.None, Font = Dk.FontMono(9), WordWrap = true }; monitor.Controls.Add(_log,0,4);
        content.Controls.Add(monitor,1,0); workspace.Controls.Add(content,0,2);

        Action<int> navigate = page => {
            _settings.Visible = page == 0; _advancedSettings.Visible = page == 1; settingsHost.Visible = page != 2;
            content.ColumnStyles[0].Width = page == 2 ? 0 : 55; content.ColumnStyles[1].Width = page == 2 ? 100 : 45;
            navMain.Accent=page==0; navAdvanced.Accent=page==1; navLog.Accent=page==2;
            navMain.Invalidate(); navAdvanced.Invalidate(); navLog.Invalidate();
        };
        navMain.Click += (s,e)=>navigate(0); navAdvanced.Click += (s,e)=>navigate(1); navLog.Click += (s,e)=>navigate(2);
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = new Padding(0), Padding = new Padding(0,10,0,0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,156)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,186));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent,100)); footer.RowStyles.Add(new RowStyle(SizeType.Absolute,22));
        _analyzeBtn = new DarkButton { Text="Проверить папку", Dock=DockStyle.Fill, Font=Dk.FontBody(9) }; _analyzeBtn.Click += AnalyzeClick;
        _startBtn = new DarkButton { Text="Начать сжатие  →", Accent=true, Dock=DockStyle.Fill, Font=Dk.FontBody(11,FontStyle.Bold) }; _startBtn.Click += StartClick;
        _summary=StudioText("Игрок защищён  ·  NPC сжимаются отдельно",9,Dk.TxtM,32); _summary.Dock=DockStyle.Fill;
        footer.Controls.Add(_summary,0,0); footer.Controls.Add(_analyzeBtn,1,0); footer.Controls.Add(_startBtn,2,0);
        var openOutput = new LinkLabel { Text="Открыть результат", Dock=DockStyle.Fill, LinkColor=Dk.Acc, ActiveLinkColor=Dk.AccH, VisitedLinkColor=Dk.Acc, Font=Dk.FontBody(8.5f), TextAlign=ContentAlignment.MiddleLeft };
        openOutput.LinkClicked += (s,e)=> { string p=_outputBox.Text.Trim(); if(Directory.Exists(p)) Process.Start("explorer.exe","\""+p+"\""); else Log("Укажите существующую папку результата.",LogLevel.Warn); };
        footer.Controls.Add(openOutput,0,1); workspace.Controls.Add(footer,0,3);
        shell.Controls.Add(workspace,1,0); Controls.Add(shell);
        _log.AppendColored("  Shrinker V by akiooo • Studio 08\n\n  Выберите источник и папку результата.\n  NPC можно сжимать независимо от игрока.\n\n  MP и три героя одиночной игры защищены.\n  Выход содержит RPF, а не полную копию игры.",Dk.TxtM);
        ResumeLayout(true);
    }

    private static Panel StudioPath(ref DarkTextBox box, ref DarkButton button)
    {
        var panel = new Panel { Dock=DockStyle.Fill, BackColor=Dk.Bg3, Margin=new Padding(0,5,12,5), Padding=new Padding(12,12,7,8) };
        button = new DarkButton { Text="···", Width=36, Dock=DockStyle.Right, FillColor=Dk.Bg3, Font=Dk.FontBody(15) };
        box = new DarkTextBox { Dock=DockStyle.Fill, Font=Dk.FontBody(10) };
        panel.Controls.Add(box); panel.Controls.Add(button); return panel;
    }

    private static Panel StudioStat(Label value)
    {
        var panel = new Panel { Dock=DockStyle.Fill, BackColor=Dk.Bg1, Margin=new Padding(0,0,8,8), Padding=new Padding(14,8,8,8) };
        value.Font=Dk.FontBody(15,FontStyle.Bold); value.TextAlign=ContentAlignment.MiddleLeft; value.Dock=DockStyle.Fill;
        var caption=StudioText(value.Tag as string,7.5f,Dk.TxtM,18);
        panel.Controls.Add(value); panel.Controls.Add(caption); return panel;
    }

    private void UpdateProtectionControls()
    {
        foreach (Control c in new Control[] { _clothingF2, _clothingF8, _clothingF32, _clothingFMax, _clothingGrayscale }) c.Enabled = !_protectCharacters.Checked;
        foreach (Control c in new Control[] { _pedsF2, _pedsF8, _pedsF32, _pedsFMax, _pedsGrayscale }) c.Enabled = _compressPeds.Checked;
        if (_protectionNote != null) _protectionNote.Text = _protectCharacters.Checked ? "Кожа, одежда, тату, волосы и аксессуары защищены." : "Защита выключена. Настройки игрока — в «Параметрах».";
    }
    private void ApplyPreset(string name)
    {
        bool maximum = name == "MAX";
        _f2.Checked = name == "Бережный"; _f8.Checked = name == "Баланс"; _f32.Checked = name == "Сильный"; _fMax.Checked = maximum;
        _pedsF2.Checked = name == "Бережный"; _pedsF8.Checked = name == "Баланс"; _pedsF32.Checked = name == "Сильный"; _pedsFMax.Checked = maximum;
        _protectCharacters.Checked = _onlyChanged.Checked = true;
        _compactAudio.Checked = maximum;
        _keepVideo.Checked = _keepEffects.Checked = _skipWeapons.Checked = !maximum;
        _removeMap.Checked = false;
        if (maximum) _minSize.Value = 16;
        _compressPeds.Checked = true;
        _summary.Text = "Профиль: " + name + " • Игрок защищён, NPC сжимаются";
    }
    private async void AnalyzeClick(object sender, EventArgs e)
    {
        string path = _inputBox.Text.Trim();
        if (!Directory.Exists(path)) { Log("Укажите существующую входную папку.", LogLevel.Warn); return; }
        _analyzeBtn.Enabled = _startBtn.Enabled = false;
        try {
            var sizes = await Task.Run(() => Directory.EnumerateFiles(path, "*.rpf", SearchOption.AllDirectories).Select(p => new FileInfo(p).Length).ToArray());
            _summary.Text = "Найдено: " + sizes.Length + " RPF • " + FmtBytes(sizes.Sum()) + " • Проверена доступность файлов";
            Log(_summary.Text + ". Размер после сжатия станет известен после обработки.");
        } catch (Exception ex) { Log("Проверка: " + ex.Message, LogLevel.Error); }
        finally { _analyzeBtn.Enabled = _startBtn.Enabled = true; }
    }
    // ── UI HELPERS ────────────────────────────────────────────────────────────
    private static Label Lbl(string text)
    {
        return new Label { Text = text, ForeColor = Dk.TxtM, AutoSize = true,
            Font = Dk.FontBody(8.5f, FontStyle.Bold),
            Margin = new Padding(0, 8, 0, 3), BackColor = Color.Transparent };
    }

    private static Panel Spacer(int h)
    {
        return new Panel { Width = 1, Height = h, BackColor = Color.Transparent, Margin = new Padding(0) };
    }

    private static DarkToggle Toggle(string text, int w, int h)
    {
        return new DarkToggle { Text = text, Width = w, Height = h, Margin = new Padding(0, 0, 4, 2) };
    }

    private static Panel PathRow(int totalW,
        ref DarkTextBox box, ref DarkButton btn, string btnLabel)
    {
        var row   = new Panel { Width = totalW, Height = 34, BackColor = Dk.Bg0,
                                Margin = new Padding(0, 0, 0, 2) };
        var bRef  = new DarkButton { Width = 80, Height = 32, Text = btnLabel,
                                     Location = new Point(0, 1),
                                     Font = Dk.FontBody(9f) };
        var bg    = new Panel { BackColor = Dk.Bg3, Location = new Point(86, 1),
                                Width = totalW - 86, Height = 32 };
        var tb    = new DarkTextBox { Left = 4, Top = 6,
                                      Width = totalW - 86 - 8,
                                      Anchor = AnchorStyles.Left | AnchorStyles.Right };
        bg.Controls.Add(tb);
        row.Controls.Add(bRef);
        row.Controls.Add(bg);
        btn = bRef; box = tb;
        return row;
    }

    // ── FOLDER PICKER (Vista+ проводник-стиль через SHBrowseForFolder) ──────────
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BROWSEINFO
    {
        public IntPtr hwndOwner;
        public IntPtr pidlRoot;
        public string pszDisplayName;
        public string lpszTitle;
        public uint   ulFlags;
        public IntPtr lpfn;
        public IntPtr lParam;
        public int    iImage;
    }

    [DllImport("shell32.dll")]
    private static extern IntPtr SHBrowseForFolder(ref BROWSEINFO lpbi);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SHGetPathFromIDListW(IntPtr pidl, StringBuilder pszPath);

    [DllImport("ole32.dll")]
    private static extern void CoTaskMemFree(IntPtr pv);

    private void Browse(TextBox t)
    {
        const uint BIF_RETURNONLYFSDIRS = 0x0001;
        const uint BIF_NEWDIALOGSTYLE   = 0x0040; // Vista+ resizable Explorer picker

        var bi = new BROWSEINFO
        {
            hwndOwner    = Handle,
            lpszTitle    = "Выберите папку",
            ulFlags      = BIF_RETURNONLYFSDIRS | BIF_NEWDIALOGSTYLE,
        };

        IntPtr pidl = SHBrowseForFolder(ref bi);
        if (pidl == IntPtr.Zero) return;

        try
        {
            var sb = new StringBuilder(260);
            if (SHGetPathFromIDListW(pidl, sb))
                t.Text = sb.ToString();
        }
        finally
        {
            CoTaskMemFree(pidl);
        }
    }

    private int Factor()
    {
        if (_f2.Checked)   return 2;
        if (_f32.Checked)  return 32;
        if (_fMax.Checked) return 256;
        return 8;
    }

    private int ClothingFactor()
    {
        if (_clothingF2.Checked)   return 2;
        if (_clothingF32.Checked)  return 32;
        if (_clothingFMax.Checked) return 256;
        return 8;
    }

    private int PedsFactor()
    {
        if (_pedsF2.Checked)   return 2;
        if (_pedsF32.Checked)  return 32;
        if (_pedsFMax.Checked) return 256;
        return 8;
    }

    // ── STATE ─────────────────────────────────────────────────────────────────
    private void SetBusy(bool busy)
    {
        if (InvokeRequired) { BeginInvoke(new Action<bool>(SetBusy), busy); return; }
        _busy = busy;
        _settings.Enabled = !busy;
        _advancedSettings.Enabled = _pathSettings.Enabled = _analyzeBtn.Enabled = !busy;
        if (busy) _elapsed.Restart(); else { _elapsed.Stop(); _summary.Text = "Время сеанса: " + _elapsed.Elapsed.ToString(@"hh\:mm\:ss"); }
        _startBtn.Text    = busy ? "Остановить" : "Начать сжатие  →";
        _startBtn.Accent  = !busy;
        _startBtn.FillColor = busy ? Color.FromArgb(160, 40, 40) : Dk.Bg3;
        _inputBrowse.Enabled = _outputBrowse.Enabled = !busy;
    }

    private void SetStatus(string text, Color? col = null)
    {
        if (InvokeRequired) { BeginInvoke(new Action<string, Color?>(SetStatus), text, col); return; }
        _statusLabel.Text      = text;
        _statusLabel.ForeColor = col ?? Dk.Acc;
    }

    private void SetProgress(int val, int max)
    {
        if (InvokeRequired) { BeginInvoke(new Action<int, int>(SetProgress), val, max); return; }
        if (max <= 0 || _progressTrack.Width <= 0) return;
        _progressFill.Width = Math.Max(0,
            Math.Min((int)((double)val / max * _progressTrack.Width), _progressTrack.Width));
    }

    private void SetStats(ProcessingStats st)
    {
        if (InvokeRequired) { BeginInvoke(new Action<ProcessingStats>(SetStats), st); return; }
        _stRpf.Text         = st.ArchivesProcessed + " / " + (_currentProc != null ? _currentProc.ProgressMax : _totalArchives)
                              + (st.ArchivesModified > 0 ? "  (" + st.ArchivesModified + " изм.)" : "");
        _stTexShrunken.Text = st.TexturesShrunken.ToString("N0");
        _stTexSkipped.Text  = st.TexturesSkipped.ToString("N0");
        int errors = st.ErrorsEncountered + st.TexturesFailed;
        _stErrors.Text      = errors == 0
                              ? "—"
                              : errors.ToString();
        _stSize.Text        = FmtBytes(st.BytesBefore) + "  →  " + FmtBytes(st.BytesAfter);
        if (st.BytesBefore > 0 && st.BytesAfter < st.BytesBefore)
        {
            long saved = st.BytesBefore - st.BytesAfter;
            int pct    = (int)Math.Round((double)saved / st.BytesBefore * 100);
            _stSaved.Text = FmtBytes(saved) + "  (−" + pct + "%)";
        }
        else _stSaved.Text = "—";
    }

    private static string FmtBytes(long b)
    {
        if (b >= 1L << 30) return string.Format("{0:F2} ГиБ", b / (double)(1L << 30));
        if (b >= 1L << 20) return string.Format("{0:F1} МиБ", b / (double)(1L << 20));
        if (b >= 1L << 10) return (b / (1L << 10)).ToString() + " КиБ";
        return b.ToString() + " B";
    }

    // Creates a label used as a stat tile VALUE cell
    private static Label StatTile(string caption, string value)
    {
        var lbl = new Label
        {
            Text      = value,
            ForeColor = Dk.Txt,
            BackColor = Color.Transparent,
            Font      = Dk.FontBody(11f, FontStyle.Bold),
            AutoSize  = false,
            Dock      = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            Tag       = caption
        };
        return lbl;
    }

    // Wraps a StatTile in a panel with caption label + top border line
    private static Panel TileWrap(Label valueLabel)
    {
        var caption = valueLabel.Tag as string ?? "";
        var p = new Panel { Dock = DockStyle.Fill, BackColor = Dk.Bg1, Margin = new Padding(1) };
        var cap = new Label
        {
            Text      = caption,
            ForeColor = Dk.TxtD,
            Font      = Dk.FontBody(7.5f, FontStyle.Bold),
            AutoSize  = false,
            Dock      = DockStyle.Top,
            Height    = 17,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            Padding   = new Padding(6, 0, 0, 0)
        };
        // top accent line
        var topLine = new Panel { Dock = DockStyle.Top, Height = 2, BackColor = Dk.Bdr };
        valueLabel.Padding = new Padding(6, 0, 0, 4);
        p.Controls.Add(valueLabel);
        p.Controls.Add(cap);
        p.Controls.Add(topLine);
        return p;
    }

    public void Log(string msg, LogLevel lvl = LogLevel.Info)
    {
        if (InvokeRequired) { BeginInvoke(new Action<string, LogLevel>(Log), msg, lvl); return; }
        Color col = lvl == LogLevel.Error ? Dk.Err
                  : lvl == LogLevel.Warn  ? Dk.Warn
                  : lvl == LogLevel.Ok    ? Dk.Acc
                  : Dk.Txt;
        string prefix = lvl == LogLevel.Error ? "✖ "
                      : lvl == LogLevel.Warn  ? "⚠ "
                      : lvl == LogLevel.Ok    ? "✔ "
                      : "  ";
        string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + prefix + msg;
        _log.AppendColored(line, col);
        WakaLog.Write(line);
    }

    // ── START / STOP ──────────────────────────────────────────────────────────
    private void StartClick(object sender, EventArgs e)
    {
        if (_busy)
        {
            try { if (_cts != null) _cts.Cancel(); } catch { }
            SetStatus("Останавливаюсь…", Dk.Warn);
            return;
        }

        string inp = _inputBox.Text.Trim();
        string out_ = _outputBox.Text.Trim();

        if (string.IsNullOrEmpty(inp) || !Directory.Exists(inp))
        {
            MessageBox.Show(this, "Укажите существующую входную папку.",
                "Shrinker V by akiooo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try {
            inp = Path.GetFullPath(inp).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!string.IsNullOrEmpty(out_)) {
                out_ = Path.GetFullPath(out_).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (out_.StartsWith(inp, StringComparison.OrdinalIgnoreCase) || inp.StartsWith(out_, StringComparison.OrdinalIgnoreCase)) {
                    MessageBox.Show(this, "Входная и выходная папки не должны совпадать или находиться друг внутри друга."); return;
                }
            }
        } catch (Exception ex) { MessageBox.Show(this, ex.Message); return; }
        bool inPlace = string.IsNullOrEmpty(out_);
        if (inPlace)
        {
            if (MessageBox.Show(this,
                "Выходная папка не указана — файлы будут изменены НА МЕСТЕ!\n" +
                "Это необратимо. Продолжить?",
                "Shrinker V by akiooo — Предупреждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
        }
        else
        {
            try { Directory.CreateDirectory(out_); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не удалось создать выходную папку: " + ex.Message,
                    "Shrinker V by akiooo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }

        _log.Clear();
        WakaLog.Init(inPlace ? inp : out_);
        if (_cts != null) _cts.Dispose();
        _cts = new CancellationTokenSource();
        _totalArchives = 0;

        var opts = new ProcessingOptions
        {
            InputFolder       = inp,
            OutputFolder      = inPlace ? inp : out_,
            ProcessInPlace    = inPlace,
            CompressionFactor = Factor(),
            UseGrayscale      = _grayscale.Checked,
            ClothingCompressionFactor = ClothingFactor(),
            ClothingUseGrayscale      = _clothingGrayscale.Checked,
            PedsCompressionFactor     = PedsFactor(),
            PedsUseGrayscale          = _pedsGrayscale.Checked,
            SkipWeapons       = _skipWeapons.Checked,
            RemoveMap         = _removeMap.Checked,
            MinTextureSize    = (int)_minSize.Value,
            MaxThreads = (int)_threads.Value,
            VerboseLog = _verbose.Checked,
            ProtectCharacters = _protectCharacters.Checked,
            SkipPeds = !_compressPeds.Checked,
            CompactAudio = _compactAudio.Checked, OnlyChanged = _onlyChanged.Checked, KeepAudio = true, KeepVideo = _keepVideo.Checked, KeepEffects = _keepEffects.Checked,
            Cancel = _cts.Token,
        };

        SetBusy(true);
        SetStatus("Работаю…");
        SetStats(new ProcessingStats()); SetProgress(0, 1);

        var t = new Thread(() =>
        {
            ProcessingStats stats = null;
            try
            {
                GtaProcessor proc = null;
                proc = new GtaProcessor(opts, (msg, lvl) =>
                {
                    Log(msg, lvl);
                    if (proc != null)
                    {
                        SetStats(proc.Stats);
                        SetProgress(proc.ProgressValue, proc.ProgressMax);
                    }
                });
                // сохраняем ссылку для лямбды выше
                _currentProc = proc;
                stats = proc.Run();
                _totalArchives = proc.ProgressMax;
                _cts.Token.ThrowIfCancellationRequested();
                SetStats(stats);
                SetProgress(_totalArchives, _totalArchives);
                int errors = stats.ErrorsEncountered + stats.TexturesFailed;
                SetStatus(string.Format(
                    "Готово · RPF: {0} · Текстур: {1} · Ошибок: {2}",
                    stats.ArchivesProcessed, stats.TexturesShrunken, errors),
                    errors > 0 ? Dk.Warn : Dk.Acc);
            }
            catch (OperationCanceledException)
            {
                SetStatus("Остановлено.", Dk.Warn);
                Log("=== Отменено пользователем ===", LogLevel.Warn);
            }
            catch (Exception ex)
            {
                SetStatus("Ошибка: " + ex.Message, Dk.Err);
                Log("FATAL: " + ex.ToString(), LogLevel.Error);
            }
            finally
            {
                if (_currentProc != null) _totalArchives = _currentProc.ProgressMax;
                _currentProc = null;
                SetBusy(false);
            }
        });
        t.IsBackground = true;
        t.Name = "WakaWorker";
        t.Start();
    }

    private volatile GtaProcessor _currentProc;

    private static ProcessingStats proc_ref_stats(GtaProcessor p)
    {
        return p != null ? p.Stats : new ProcessingStats();
    }
}

internal enum LogLevel { Info, Ok, Warn, Error }


// ─────────────────────────────────────────────────────────────────────────────
//  OPTIONS + STATS
// ─────────────────────────────────────────────────────────────────────────────
public sealed class ProcessingOptions
{
    public string InputFolder       { get; set; }
    public string OutputFolder      { get; set; }
    public bool   ProcessInPlace    { get; set; }
    public int    CompressionFactor { get; set; }
    public bool   UseGrayscale      { get; set; }
    public bool   SkipWeapons       { get; set; }
    public int    MinTextureSize    { get; set; }

    // Separate settings for clothing/peds
    public int    ClothingCompressionFactor { get; set; }
    public bool   ClothingUseGrayscale      { get; set; }
    public int    PedsCompressionFactor     { get; set; }
    public bool   PedsUseGrayscale          { get; set; }

    // Map removal
    public bool   RemoveMap                 { get; set; }
    public bool ProtectCharacters { get; set; }
    public bool SkipPeds { get; set; }
    public bool CompactAudio { get; set; }
    public bool OnlyChanged { get; set; }
    public bool KeepAudio { get; set; }
    public bool KeepVideo { get; set; }
    public bool KeepEffects { get; set; }

    // Подробный лог на каждую текстуру. Выключен = в разы быстрее
    // (при 100k текстур это 200k строк с форматированием + запись в файл).
    public bool   VerboseLog        { get; set; }
    // Степень параллелизма для обработки текстур внутри одного словаря.
    public int    MaxThreads        { get; set; }
    public CancellationToken Cancel { get; set; }

    public ProcessingOptions()
    {
        CompressionFactor = 8;
        ClothingCompressionFactor = 8;
        PedsCompressionFactor = 8;
        MinTextureSize    = 4;
        VerboseLog   = false;
        MaxThreads   = Math.Max(1, Environment.ProcessorCount);
        Cancel = CancellationToken.None;
    }
}

public sealed class ProcessingStats
{
    public int  ArchivesProcessed;
    public int  ArchivesModified;
    public int  ArchivesFailed;
    public int  TexturesShrunken;
    public int  TexturesFailed;
    public int  TexturesSkipped;
    public int  AwcReplaced;
    public long AudioBytesSaved;
    public int  DuplicatesReplaced;
    public int  ArchiveFixRuns;
    public int  ErrorsEncountered;
    public long BytesBefore;
    public long BytesAfter;
}



// -----------------------------------------------------------------------------
//  GTA PROCESSOR
// -----------------------------------------------------------------------------
internal sealed class GtaProcessor
{
    private readonly ProcessingOptions        _opts;
    private readonly Action<string,LogLevel>  _log;
    private readonly ProcessingStats          _stats = new ProcessingStats();
    private readonly Dictionary<string,string> _dupPlan
        = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

    private StudioArchiveWriter _writer;
    private bool compactAudioHere;

    // ── Batch pipeline structs ────────────────────────────────────────────────
    // Extract (sequential I/O) → Compute (Parallel.For, no file I/O) → Write (sequential I/O)
    private struct RpfWorkItem
    {
        public RpfFileEntry Entry;
        public string       ExtLower;   // entry.Name.ToLowerInvariant()
        public string       EntryPath;
        public byte[]       RawData;    // bytes from ExtractFile
    }
    private struct RpfWorkResult
    {
        public RpfFileEntry Entry;
        public byte[]       ResultBytes; // null → entry unchanged / skip
    }

    private int _progressValue;
    private int _progressMax;

    public ProcessingStats Stats         { get { return _stats; } }
    public int             ProgressValue { get { return _progressValue; } }
    public int             ProgressMax   { get { return _progressMax; } }

    public GtaProcessor(ProcessingOptions opts, Action<string,LogLevel> log)
    {
        _opts = opts;
        _log  = log != null ? log : (Action<string,LogLevel>)((m, l) => {});
    }

    private void L(string msg, LogLevel lvl)
    {
        _log(msg, lvl);
    }
    private void L(string msg)
    {
        _log(msg, LogLevel.Info);
    }

    // -- MAIN RUN -------------------------------------------------------------
    public ProcessingStats Run()
    {
        _opts.Cancel.ThrowIfCancellationRequested();

        L("BUILD: Shrinker V by akiooo / C# 08; ProtectPlayer=" + _opts.ProtectCharacters + "; SkipNPC=" + _opts.SkipPeds + "; Gray=" + _opts.UseGrayscale + "; WorldFactor=" + _opts.CompressionFactor + "; NpcFactor=" + _opts.PedsCompressionFactor + "; MinSize=" + _opts.MinTextureSize + "; KeepVideo=" + _opts.KeepVideo + "; KeepEffects=" + _opts.KeepEffects + "; RemoveMap=" + _opts.RemoveMap + "; SkipWeapons=" + _opts.SkipWeapons + "; CompactAudio=" + _opts.CompactAudio + "; OnlyChanged=" + _opts.OnlyChanged);
        L("Загружаю криптоключи GTA V...");
        LoadCryptoKeys();
        L("Сканирую архивы в: " + _opts.InputFolder);
        var rpfPaths = ScanSourceArchives();
        L("Найдено RPF: " + rpfPaths.Count,
          rpfPaths.Count > 0 ? LogLevel.Ok : LogLevel.Warn);
        _progressMax = rpfPaths.Count;

        // Полная сборка включает оригиналы, накладка использует оригиналы из игры.
        CopySkippedArchives();

        if (rpfPaths.Count == 0)
        {
            L("Нет RPF для обработки. Укажите папку с dlcpacks или GTA V.",
              LogLevel.Warn);
            return _stats;
        }

        // BuildDupPlan отключён — занимает 4+ минут на 119 архивов.
        // Дубли встречаются редко и экономия места минимальна.
        // L("Строю план дублей...");
        // BuildDupPlan(rpfPaths);
        // L("Дублей запланировано: " + _dupPlan.Count);

        // rpfPaths — исходные пути; копирование и обработка совмещены в ProcessTopLevel
        L(string.Format("Запускаю обработку {0} архивов (последовательно)...",
            rpfPaths.Count));

        // SemaphoreSlim(1) = последовательная обработка.
        // CodeWalker (DDSIO, RpfFile.CreateFile) использует статический стейт
        // и не является thread-safe — параллельный запуск давал рандомные крашы.
        foreach (var path in rpfPaths) {
            _opts.Cancel.ThrowIfCancellationRequested();
            ProcessTopLevel(path);
            Interlocked.Increment(ref _progressValue);
        }
        _opts.Cancel.ThrowIfCancellationRequested();

        L(string.Format("=== ГОТОВО  RPF:{0}  Текстур:{1}  AWC:{2}  Ошибок:{3}  Экономия AWC:{4:N0} байт ===",
            _stats.ArchivesProcessed, _stats.TexturesShrunken,
            _stats.AwcReplaced, _stats.ErrorsEncountered, _stats.AudioBytesSaved), LogLevel.Ok);
        return _stats;
    }

    // -- CRYPTO KEYS ----------------------------------------------------------
    private static readonly object KeyLock = new object();
    private static bool keysReady;

    private static byte[] KeyData(string name, int size)
    {
        byte[] bytes = EmbeddedAssets.ReadBytes(name) ?? File.ReadAllBytes(Path.Combine(WakaPaths.ArchiveFixDir,name));
        if (bytes.Length != size) throw new InvalidDataException("Неверный размер " + name);
        return bytes;
    }

    private static void LoadCryptoKeys()
    {
        lock (KeyLock)
        {
            if (keysReady) return;
            var aes = KeyData("gtav_aes_key.dat",32);
            GTA5Keys.LoadFromPath(WakaPaths.ArchiveFixDir,false,Convert.ToBase64String(aes));
            GTA5Keys.PC_NG_ENCRYPT_TABLES = CryptoIO.ReadNgTables(KeyData("gtav_ng_encrypt_tables.dat",278528));
            GTA5Keys.PC_NG_ENCRYPT_LUTs = CryptoIO.ReadNgLuts(KeyData("gtav_ng_encrypt_luts.dat",53477376));
            keysReady = true;
        }
    }
    // -- SCAN -----------------------------------------------------------------
    // Архивы, которые мы не обрабатываем. КРИТИЧНО: они обязаны попасть в выходную
    // папку как есть. Если файла нет, а content.xml на него ссылается — игра падает
    // с ошибкой файлов. Именно это ломало сборки: 45 отфильтрованных архивов
    // (все patchday*, _g9ec и др.) просто отсутствовали в выходе.
    private readonly List<string> _skippedArchives = new List<string>();

    private List<string> ScanSourceArchives()
    {
        var result = new List<string>();
        _skippedArchives.Clear();
        try
        {
            foreach (var f in Directory.GetFiles(
                _opts.InputFolder, "*.rpf", SearchOption.AllDirectories))
            {
                if (IsProtectedByPath(f) || (_opts.ProtectCharacters && IsPlayerResource(f)) || (_opts.SkipPeds && IsNpcResource(f)))
                {
                    L("  Оригинальный архив: " + Path.GetFileName(f));
                    _skippedArchives.Add(f);
                    continue;
                }
                result.Add(f);
            }
        }
        catch (Exception ex)
        {
            L("Ошибка сканирования: " + ex.Message, LogLevel.Error);
            Interlocked.Increment(ref _stats.ErrorsEncountered);
        }
        return result;
    }

    // Копирует необработанные архивы в выход без изменений.
    private void CopySkippedArchives()
    {
        if (_skippedArchives.Count == 0) return;
        L(string.Format("Копирую без обработки: {0} архивов...", _skippedArchives.Count));
        int ok = 0, fail = 0;
        foreach (var src in _skippedArchives)
        {
            _opts.Cancel.ThrowIfCancellationRequested();
            try
            {
                string rel = src.Substring(_opts.InputFolder.Length).TrimStart('\\', '/');
                string dst = Path.Combine(_opts.OutputFolder, rel);
                long length = new FileInfo(src).Length;
                _stats.BytesBefore += length;
                if (_opts.ProcessInPlace) { _stats.BytesAfter += length; continue; }
                if (_opts.OnlyChanged && !File.Exists(dst)) continue;
                string dir = Path.GetDirectoryName(dst);
                Directory.CreateDirectory(dir);
                string temp = Path.Combine(dir, ".shrinker-" + Guid.NewGuid().ToString("N"));
                try
                {
                    File.Copy(src, temp);
                    _opts.Cancel.ThrowIfCancellationRequested();
                    if (File.Exists(dst)) File.Replace(temp,dst,null);
                    else File.Move(temp,dst);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
                _stats.BytesAfter += length;
                ok++;
            }
            catch (Exception ex)
            {
                L("  ! КОПИЯ НЕ УДАЛАСЬ: " + Path.GetFileName(src) + " — " + ex.Message,
                  LogLevel.Error);
                Interlocked.Increment(ref _stats.ErrorsEncountered);
                fail++;
                throw;
            }
        }
        L(string.Format("  Скопировано 1:1: {0}, не удалось: {1}", ok, fail),
          fail > 0 ? LogLevel.Error : LogLevel.Ok);
    }

    private void CopyInput(List<string> rpfPaths)
    {
        string src = _opts.InputFolder, dst = _opts.OutputFolder;
        foreach (var sf in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            _opts.Cancel.ThrowIfCancellationRequested();
            string rel  = sf.Substring(src.Length).TrimStart('\\', '/');
            string dest = Path.Combine(dst, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dest) ?? dst);
            if (!File.Exists(dest)) File.Copy(sf, dest, false);
        }
    }

    private List<string> MapToDest(List<string> srcPaths)
    {
        if (_opts.ProcessInPlace) return srcPaths;
        var result = new List<string>();
        foreach (var p in srcPaths)
        {
            string rel = p.Substring(_opts.InputFolder.Length).TrimStart('\\', '/');
            result.Add(Path.Combine(_opts.OutputFolder, rel));
        }
        return result;
    }

    // -- DUPLICATE PLAN -------------------------------------------------------
    private void BuildDupPlan(List<string> rpfPaths)
    {
        var seen = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in rpfPaths)
        {
            if (_opts.Cancel.IsCancellationRequested) break;
            try
            {
                var rpf = OpenRpf(path, silent: true);
                if (rpf == null) continue;
                foreach (RpfFileEntry entry in rpf.AllEntries.OfType<RpfFileEntry>())
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string key = entry.Name.ToLowerInvariant();
                    if (!seen.ContainsKey(key)) { seen[key] = entry.Path; continue; }
                    if (!_dupPlan.ContainsKey(entry.Path))
                        _dupPlan[entry.Path] = seen[key];
                }
            }
            catch { }
        }
    }

    // -- OPEN RPF -------------------------------------------------------------
    private RpfFile OpenRpf(string path, bool silent)
    {
        try
        {
            // Second arg = relpath (just the filename), NOT the full path.
            // new RpfFile(path, path) → Children=0 for all RPFs.
            var rpf = new RpfFile(path, Path.GetFileName(path));
            rpf.ScanStructure(null, null);
            return rpf;
        }
        catch (Exception ex)
        {
            if (!silent)
                L("Не удалось открыть «" + Path.GetFileName(path) + "»: " + ex.Message,
                  LogLevel.Error);
            Interlocked.Increment(ref _stats.ErrorsEncountered);
            return null;
        }
    }

    // -- PROCESS TOP-LEVEL ARCHIVE --------------------------------------------
    // srcPath — исходный файл (в InputFolder).
    // Если не ProcessInPlace — копируем его в OutputFolder прямо сейчас,
    // затем обрабатываем копию. Больше нет предварительного CopyInput.
    private void ProcessTopLevel(string srcPath)
    {
        string rel = srcPath.Substring(_opts.InputFolder.Length).TrimStart('\\','/');
        string dest = _opts.ProcessInPlace ? srcPath : Path.Combine(_opts.OutputFolder, rel);
        string parent = Path.GetDirectoryName(Path.GetFullPath(dest));
        Directory.CreateDirectory(parent);
        string work = Path.Combine(parent, ".shrinker-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        string temp = Path.Combine(work, Path.GetFileName(dest));
        try
        {
            compactAudioHere = _opts.CompactAudio && StudioCompactAudio.AllowArchive(srcPath);
            var original = StudioArchiveWriter.Open(srcPath);
            long before = new FileInfo(srcPath).Length;
            using (_writer = new StudioArchiveWriter(Path.Combine(work, "changes.tmp"), _opts.Cancel))
            {
                ProcessRpfRecursive(original, original.Name, 0);
                _opts.Cancel.ThrowIfCancellationRequested();
                if (_writer.Count != 0)
                {
                    _writer.Write(original, srcPath, temp);
                    StudioArchiveWriter.Verify(original, StudioArchiveWriter.Open(temp));
                }
                else if (!_opts.ProcessInPlace && (!_opts.OnlyChanged || File.Exists(dest))) File.Copy(srcPath, temp);
                if (File.Exists(temp))
                {
                    _opts.Cancel.ThrowIfCancellationRequested();
                    if (File.Exists(dest)) File.Replace(temp, dest, null);
                    else File.Move(temp, dest);
                }
                if (_writer.Count != 0) Interlocked.Increment(ref _stats.ArchivesModified);
            }
            Interlocked.Add(ref _stats.BytesBefore, before);
            Interlocked.Add(ref _stats.BytesAfter, File.Exists(dest) ? new FileInfo(dest).Length : 0);
            Interlocked.Increment(ref _stats.ArchivesProcessed);
            L("OK: " + rel);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _stats.ArchivesFailed);
            Interlocked.Increment(ref _stats.ErrorsEncountered);
            throw new IOException("Ошибка записи " + rel + ": " + ex.Message, ex);
        }
        finally
        {
            _writer = null;
            if (File.Exists(temp)) File.Delete(temp);
            Directory.Delete(work);
        }
    }
    // -- RECURSIVE RPF WALK ---------------------------------------------------
    // Собираем изменения без записи в исходный архив.


    // Вычислительная фаза батча (без I/O): Load + ProcessDict + Save.
    // Вызывается из Parallel.For — не трогает файл на диске.
    private RpfWorkResult ComputeEntry(RpfWorkItem w, string topName)
    {
        string lo = w.ExtLower;
        byte[] outBytes = null;
        try
        {
            if (lo.EndsWith(".ytd"))
            {
                var f = new YtdFile(w.Entry);
                try { f.Load(w.RawData, w.Entry); } catch { return default(RpfWorkResult); }
                if (f.TextureDict == null) return default(RpfWorkResult);
                if (!ProcessDict(f.TextureDict, w.EntryPath)) return default(RpfWorkResult);
                try { outBytes = f.Save(); } catch { return default(RpfWorkResult); }
            }
            else if (lo.EndsWith(".ydr"))
            {
                var f = new YdrFile(w.Entry);
                try { f.Load(w.RawData, w.Entry); } catch { return default(RpfWorkResult); }
                if (f.Drawable == null || f.Drawable.ShaderGroup == null) return default(RpfWorkResult);
                if (f.Drawable.ShaderGroup.TextureDictionary == null) return default(RpfWorkResult);
                if (!ProcessDict(f.Drawable.ShaderGroup.TextureDictionary, w.EntryPath)) return default(RpfWorkResult);
                try { outBytes = f.Save(); } catch { return default(RpfWorkResult); }
            }
            else if (lo.EndsWith(".ydd"))
            {
                var f = new YddFile(w.Entry);
                try { f.Load(w.RawData, w.Entry); } catch { return default(RpfWorkResult); }
                bool changed = false;
                if (f.DrawableDict != null && f.DrawableDict.Drawables != null
                    && f.DrawableDict.Drawables.data_items != null)
                    foreach (var d in f.DrawableDict.Drawables.data_items)
                    {
                        if (d == null || d.ShaderGroup == null
                            || d.ShaderGroup.TextureDictionary == null) continue;
                        if (ProcessDict(d.ShaderGroup.TextureDictionary, w.EntryPath)) changed = true;
                    }
                if (!changed) return default(RpfWorkResult);
                try { outBytes = f.Save(); } catch { return default(RpfWorkResult); }
            }
            else if (lo.EndsWith(".yft"))
            {
                var f = new YftFile(w.Entry);
                try { f.Load(w.RawData, w.Entry); } catch { return default(RpfWorkResult); }
                if (f.Fragment == null || f.Fragment.Drawable == null) return default(RpfWorkResult);
                if (f.Fragment.Drawable.ShaderGroup == null) return default(RpfWorkResult);
                if (f.Fragment.Drawable.ShaderGroup.TextureDictionary == null) return default(RpfWorkResult);
                if (!ProcessDict(f.Fragment.Drawable.ShaderGroup.TextureDictionary, w.EntryPath)) return default(RpfWorkResult);
                try { outBytes = f.Save(); } catch { return default(RpfWorkResult); }
            }
        }
        catch (Exception ex)
        {
            L("    ! compute <" + w.Entry.Name + ">: " + ex.Message, LogLevel.Warn);
            Interlocked.Increment(ref _stats.ErrorsEncountered);
            return default(RpfWorkResult);
        }
        if (outBytes == null || outBytes.Length == 0) return default(RpfWorkResult);
        return new RpfWorkResult { Entry = w.Entry, ResultBytes = outBytes };
    }

    private int ProcessRpfRecursive(RpfFile rpf, string topName, int depth, string ancestry = "")
    {
        if (rpf == null || depth > 8) return 0;
        List<RpfFileEntry> entries = null;
        try { entries = rpf.AllEntries.OfType<RpfFileEntry>().ToList(); } catch { return 0; }
        int total = 0;
        // ── Конвейер: Extract(seq) → Compute(parallel) → Write(seq) ──────────
        // Phase 1: ExtractFile по одному (CodeWalker FileShare.None — только seq)
        // Phase 2: Load+ProcessDict+Save для всего батча одновременно (нет I/O)
        // Phase 3: CreateFile по одному (seq)
        int batchSz = Math.Max(8, Math.Min(32, _opts.MaxThreads * 4));
        var batch   = new List<RpfWorkItem>(batchSz);
        Action flushBatch = delegate()
        {
            if (batch.Count == 0) return;
            var r = new RpfWorkResult[batch.Count];
            System.Threading.Tasks.Parallel.For(0, batch.Count,
                new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = _opts.MaxThreads },
                i => r[i] = ComputeEntry(batch[i], topName));
            for (int k = 0; k < batch.Count; k++)
                if (r[k].ResultBytes != null)
                    { _writer.Stage(r[k].Entry, r[k].ResultBytes); Interlocked.Increment(ref total); }
            batch.Clear();
        };
        foreach (var entry in entries)
        {
            if (_opts.Cancel.IsCancellationRequested) break;
            if (entry == null || string.IsNullOrEmpty(entry.Name)) continue;
            string lo = entry.Name.ToLowerInvariant();
            string ep = ancestry + "\\" + rpf.Name + "\\" + (entry.Path ?? lo);
            if (lo.EndsWith(".awc")) {
                CheckOriginalBank(rpf,entry);
                var binary=entry as RpfBinaryFileEntry;
                if (compactAudioHere && binary!=null && !entry.IsEncrypted && entry.GetFileSize()>=65536 && entry.GetFileSize()<=192L*1024*1024 && StudioCompactAudio.AllowArchive(ep)) {
                    var raw = rpf.ExtractFile(entry);
                    var bank = StudioCompactAudio.TryConvert(binary,raw,reason => L("AWC сохранён: " + ep + " (" + reason + ")", LogLevel.Warn));
                    if (bank != null) {
                        _writer.StageBank(binary,bank);
                        _stats.AwcReplaced++;
                        _stats.AudioBytesSaved += entry.GetFileSize() - bank.Bytes.Length;
                        total++;
                    }
                }
                continue;
            }
            if (ShouldSkipEntry(ep)) continue;
            try
            {
                if (_dupPlan.ContainsKey(ep))
                { byte[] st = StubForExt(lo); if (st != null) { _writer.Stage(entry, st); Interlocked.Increment(ref _stats.DuplicatesReplaced); Interlocked.Increment(ref total); } continue; }

                if (IsLightweightYpt(entry))
                { _writer.Stage(entry, GetYptStub()); Interlocked.Increment(ref total); continue; }
                if (lo.EndsWith(".bik"))
                { _writer.Stage(entry, GetBikStub()); Interlocked.Increment(ref total); continue; }

                // Map removal - replace YDR/YFT/YBN/YTD with 1KB stubs
                if (IsMapFile(entry))
                {
                    byte[] mapStub = null;
                    if (lo.EndsWith(".ydr")) mapStub = GetYdrStub();
                    else if (lo.EndsWith(".yft")) mapStub = GetYftStub();
                    else if (lo.EndsWith(".ybn")) mapStub = GetYbnStub();
                    else if (lo.EndsWith(".ytd")) mapStub = BuildEmptyYtd();

                    if (mapStub != null)
                    {
                        _writer.Stage(entry, mapStub);
                        Interlocked.Increment(ref total);
                        continue;
                    }
                }
            }
            catch (IOException) { throw; }
            catch (InvalidDataException) { throw; }
            catch (Exception ex) { L("    ! stub <" + lo + ">: " + ex.Message, LogLevel.Warn); continue; }
            if (lo.EndsWith(".ytd") || lo.EndsWith(".ydr") || lo.EndsWith(".ydd") || lo.EndsWith(".yft"))
            {
                byte[] data = null;
                try { data = rpf.ExtractFile(entry); }
                catch (Exception ex) { L("    ! extract <" + lo + ">: " + ex.Message, LogLevel.Warn); Interlocked.Increment(ref _stats.ErrorsEncountered); continue; }
                if (data != null && data.Length > 0) batch.Add(new RpfWorkItem { Entry = entry, ExtLower = lo, EntryPath = ep, RawData = data });
                if (batch.Count >= batchSz) flushBatch();
            }
        }
        flushBatch();

        // ── Дочерние RPF ──────────────────────────────────────────────────
        List<RpfFile> children = null;
        try { if (rpf.Children != null) children = rpf.Children.ToList(); }
        catch { }

        if (children != null)
        {
            int childIdx = 0;
            foreach (var child in children)
            {
                if (_opts.Cancel.IsCancellationRequested) break;
                if (child == null) continue;
                childIdx++;
                string cname = child.Name != null ? child.Name : "";
                if (IsProtectedByPath(cname) || ShouldSkipEntry(child.Path ?? cname)) continue;
                try
                {
                    if (children.Count >= 50 && childIdx % 10 == 0)
                        L(string.Format("  [{0}] вложенных обработано: {1}/{2}",
                            topName, childIdx, children.Count));

                    int childMods = ProcessRpfRecursive(child, topName, depth + 1, ancestry + "\\" + rpf.Name);
                    if (childMods > 0)
                    {
                        total += childMods;
                        L(string.Format("    [{0}] {1} изм.: {2}", depth + 1, cname, childMods));
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (InvalidDataException) { throw; }
                catch (Exception ex) { throw new IOException("Вложенный RPF " + child.Path, ex); }
            }
        }
        return total;
    }

    // -- PER-ENTRY DISPATCH ---------------------------------------------------
    // ── SKIP RULES ────────────────────────────────────────────────────────────
    private static readonly Lazy<byte[]> TimerBank = new Lazy<byte[]>(() => EmbeddedAssets.ReadBytes("embedded_timer.awc"));
    private static void CheckOriginalBank(RpfFile rpf, RpfFileEntry entry)
    {
        if (entry.Name.Equals("embedded_timer.awc", StringComparison.OrdinalIgnoreCase)) return;
        byte[] donor = TimerBank.Value;
        var binary = entry as RpfBinaryFileEntry;
        if (donor == null || binary == null || binary.FileUncompressedSize != donor.Length) return;
        var bytes = rpf.ExtractFile(entry);
        if (bytes != null && bytes.SequenceEqual(donor))
            throw new InvalidDataException("Исходный звуковой банк уже заменён заглушкой: " + entry.Path);
    }
    private bool ShouldSkipEntry(string path)
    {
        if (string.IsNullOrEmpty(path)) return true;
        string p = path.Replace('/', '\\').ToLowerInvariant();
        if (p.Split('\\').Contains("prop_vw_cards.rpf") ||
            Path.GetFileName(p) == "vw_prop_casino_cards.ytd" || Path.GetFileName(p) == "vw_prop_casino_cards+hi.ytd" ||
            Path.GetFileName(p) == "mp_sum2_tat_013.ytd") return true;
        if (_opts.ProtectCharacters && IsPlayerResource(p)) return true;
        if (_opts.SkipPeds && IsNpcResource(p)) return true;
        if (p.EndsWith(".awc")) return true;
        if (_opts.KeepVideo && p.EndsWith(".bik")) return true;
        if (_opts.KeepEffects && p.EndsWith(".ypt")) return true;
        if (_opts.SkipWeapons  && IsWeapon(p))   return true;
        if (IsWaterFog(p)) return true; // Keep shader data intact; vegetation is processed.
        return false;
    }

    public static bool IsProtectedByPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return true;
        string p = path.Replace('/', '\\').ToLowerInvariant();
        string n = System.IO.Path.GetFileName(p);
        string[] noTex = {
            "anim.rpf","cuts.rpf","audio_rel.rpf","data.rpf",
            "scaleform_generic.rpf","scaleform_platform_pc.rpf",
            "fonts.rpf","shaders.rpf","cloths.rpf","movie.rpf","web.rpf"
        };
        foreach (var b in noTex) if (n == b) return true;
        string[] noTexDirs = {
            "\\audio\\config\\","\\audio\\sfx\\","\\anim\\",
            "\\cutscene\\","\\scaleform\\","\\data\\lang\\","\\movies\\"
        };
        foreach (var b in noTexDirs) if (p.Contains(b)) return true;

        // ── МЕТАДАННЫЕ И СКРИПТЫ ──────────────────────────────────────────────
        // Здесь только то, где текстур физически нет: манифесты, XML-метаданные,
        // скрипты, датафайлы. Их изменение ломает загрузку DLC.
        //
        // ВАЖНО: раньше здесь были также patchday / mppatches / \patch\ /
        // dlc_patch / vehiclemods / generic / data\effects. Это были догадки из
        // p7, когда мы искали причину порчи DLC-паков. Причина оказалась в
        // Defragment (теперь он для DLC пропускается — см. IsDlcPackPath), а те
        // паттерны выбрасывали 33 архива из 94, причём именно те, где текстур
        // больше всего: patchday*ng перекрывают текстуры базовой игры,
        // vehiclemods/generic содержат тюнинг-детали и общие ассеты.
        string[] dlcCritical = {
            "\\common\\data",
            "\\levels\\gta5\\script","script_metadata",
            "\\metadata","content.xml","setup2.xml",
            "\\interiorproxies","interiorproxies",
            // GTA Enhanced Edition DLC — возможно другое шифрование.
            // Оставлено под защитой до подтверждения, что p9 не портит паки.
            "_g9ec\\","_g9ec/","\\mpg9ec\\","mpg9ec\\"
        };
        foreach (var b in dlcCritical) if (p.Contains(b)) return true;
        return false;
    }

    // Player ownership wins over NPC prefixes. Shared component names are protected
    // only when no explicit NPC model owns the file/dictionary.
    private static bool ExplicitPlayerPart(string part)
    {
        return part.Contains("ped_mp_overlay") || part.Contains("ped_sp_overlay") || part.Contains("peds_mp_overlay") || part.StartsWith("mp_fm_") || part.StartsWith("mp_head") || part.StartsWith("player_zero") || part.StartsWith("player_one") || part.StartsWith("player_two") ||
            part.StartsWith("mp_m_") || part.StartsWith("mp_f_") || part == "streamedpeds_players.rpf" ||
            part == "playerped.rpf" || part.StartsWith("ig_michael") || part.StartsWith("ig_franklin") || part.StartsWith("ig_trevor") ||
            part.StartsWith("cs_michael") || part.StartsWith("cs_franklin") || part.StartsWith("cs_trevor");
    }

    private static bool NpcPart(string part)
    {
        foreach (string prefix in new[] { "a_m_", "a_f_", "a_c_", "cs_", "csb_", "ig_", "s_m_", "s_f_", "u_m_", "u_f_", "g_m_", "g_f_", "hc_" })
            if (part.StartsWith(prefix)) return true;
        return false;
    }

    public static bool IsNpcResource(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var parts = path.Replace('/', '\\').ToLowerInvariant().Split('\\');
        if (parts.Any(ExplicitPlayerPart)) return false;
        return parts.Any(NpcPart);
    }

    public static bool IsPlayerResource(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var parts = path.Replace('/', '\\').ToLowerInvariant().Split('\\');
        if (parts.Any(ExplicitPlayerPart)) return true;
        if (parts.Any(NpcPart)) return false;
        // Generic peds/componentpeds/streamedpeds/pedprops containers can contain
        // both players and NPCs. Never exclude the whole mixed container.
        foreach (string part in parts) {
            foreach (string prefix in new[] { "head_", "hair_", "uppr_", "lowr_", "feet_", "hand_", "accs_", "task_", "jbib_", "berd_", "decl_", "teef_", "p_head", "p_eyes", "p_ears", "p_wrist", "p_lwrist", "p_rwrist", "skin_", "body_diff" })
                if (part.StartsWith(prefix)) return true;
            if (part.StartsWith("tattoo_") || part.StartsWith("tat_") || part.Contains("pedhead") || part.Contains("pedoverlay") || part.Contains("clothing")) return true;
        }
        return false;
    }

    private bool ShouldProtectPlayerTexture(string container, string texture)
    {
        return _opts.ProtectCharacters && (IsPlayerResource(container) || (!IsNpcResource(container) && IsPlayerResource(texture)));
    }

    public static bool IsCharacterResource(string path) { return IsPlayerResource(path) || IsNpcResource(path); }
    private static bool IsClothing(string path) { return IsPlayerResource(path); }
    private static bool IsPed(string path) { return IsNpcResource(path); }

    private static bool IsWeapon(string p)
    {
        string[] pats = {
            "\\weapon","weapon_","weap_",
            "w_pi_","w_lr_","w_sb_","w_sr_",
            "w_mg_","w_lmg_","w_sg_","w_ar_","w_ex_","w_th_","w_am_",
            "w_hc_","w_gl_","w_fl_","w_rp_","w_snip"
        };
        foreach (var s in pats) if (p.Contains(s)) return true;
        return false;
    }

    private static bool IsMapGeometry(string p)
    {
        // Карта = здания, дороги, ландшафт. НЕ педы, НЕ пропы, НЕ транспорт.
        // Пропы обычно в props.rpf / prop_*.ydr
        // Педы в peds.rpf / a_m_ / cs_ / ig_ префиксах
        // Транспорт в vehicles.rpf / veh_ префиксах
        string n = p;
        int sl = p.LastIndexOf('\\');
        if (sl >= 0 && sl + 1 < p.Length) n = p.Substring(sl + 1);

        // ИСКЛЮЧЕНИЯ: это НЕ карта
        if (p.Contains("\\peds") || p.Contains("peds.rpf")) return false;
        if (p.Contains("\\vehicles") || p.Contains("vehicles.rpf")) return false;
        if (p.Contains("props.rpf") || n.StartsWith("prop_")) return false;
        if (n.StartsWith("veh_")) return false;

        // Префиксы педов
        string[] pedPrefixes = {
            "a_m_","a_f_","cs_","ig_","s_m_","s_f_",
            "u_m_","u_f_","g_m_","g_f_","a_c_","p_"
        };
        foreach (var pre in pedPrefixes) if (n.StartsWith(pre)) return false;

        // Оружие
        if (IsWeapon(p)) return false;

        // Одежда/аксессуары
        if (IsClothing(p)) return false;

        // КАРТА: здания, дороги, ландшафт
        string[] mapPatterns = {
            "\\city\\","\\country\\","\\levels\\gta5\\",
            "_lod.y","hi.y","_hi.y","_slod","terrain_",
            "road_","railing_","_sign.y","sign_",
            "dt1_","ss1_","cs1_","bh1_","id2_","proc1_",
            "building","industrial","skyscrap"
        };
        foreach (var pat in mapPatterns) if (p.Contains(pat)) return true;

        // По умолчанию если в levels/gta5 и не перечислено выше — карта
        if (p.Contains("\\levels\\gta5\\") && !p.Contains("\\audio\\") &&
            !p.Contains("\\anim\\") && !p.Contains("\\script")) return true;

        return false;
    }

    private static bool IsCrashRisk(string p)
    {
        // Только конкретные файлы/папки с травой/листвой — шейдеры с alpha-test
        // требуют достаточного разрешения маски. Паттерны должны быть точными:
        // "_plant" или "plant_" но НЕ "plantsmgr" (это менеджер текстур, не сама модель).
        string[] pats = {
            "grass_","_grass","\\grass\\","grass.y",
            "bush_","_bush","shrub_","_shrub",
            "_plant.y","plant_.y","\\plants\\","plants.y",
            "vine_","_vine",
            "hedge_","_hedge",
            "\\weed\\","weed_","weed.y",
            "fern_","_fern",
            "leaves_","_leaves",
            "foliage_","_foliage"
        };
        foreach (var s in pats) if (p.Contains(s)) return true;
        if (IsWaterFog(p)) return true;
        return false;
    }

    // ── #1: ВОДА / ТУМАН — мерцание ───────────────────────────────────────────
    // waterfog и связанные текстуры читаются шейдером воды как градиент/маска
    // глубины. Уменьшение разрешения или ч/б ломает интерполяцию → мерцание.
    // Работает и по пути RPF, и по имени отдельной текстуры внутри YTD.
    private static bool IsWaterFog(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        string p = s.Replace('/', '\\').ToLowerInvariant();
        string[] pats = {
            "waterfog","water_fog","fogwater",
            "\\water\\","water.y",
            "waterheight","watertile","waterflow","watercaustic",
            "distantwater","oceanfoam","seafoam",
            "\\fog\\","fogvolume",
            "underwater","wetness","\\puddle","puddle_",
            "riverfoam","waves_","_waves","foam_","_foam"
        };
        foreach (var t in pats) if (p.Contains(t)) return true;
        return false;
    }

    // ── #2: ТЕЛО / КОЖА ПЕРСОНАЖА — не красить и не сжимать ──────────────────
    // Отдельная проверка на уровне ИМЕНИ ТЕКСТУРЫ, а не пути: текстуры тела
    // часто лежат внутри общих YTD, где путь не содержит clothing/ped-паттернов.
    // Раньше они проходили фильтр и попадали под ч/б + уменьшение.
    private static bool IsBodySkin(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        string p = s.Replace('/', '\\').ToLowerInvariant();

        // ТОЛЬКО педы/пропсы - не применять к окружению (горы, трава, дороги)
        bool isPedFile = p.Contains("\\ped") || p.Contains("a_c_") || p.Contains("a_f_") ||
                         p.Contains("a_m_") || p.Contains("cs_") || p.Contains("ig_") ||
                         p.Contains("mp_m_") || p.Contains("mp_f_") || p.Contains("p_") ||
                         p.Contains("mp_m_freemode") || p.Contains("mp_f_freemode");

        if (!isPedFile) return false;

        // Теперь проверяем паттерны кожи ТОЛЬКО для педов
        string[] pats = {
            "head_diff","head_","_head","face","_skin","skin_","skintone",
            "body_diff","_body","body_","torso","chest",
            "uppr","lowr","feet","hand","arm_","_arm","leg_","_leg",
            "hair","teef","teeth","tongue","eye","_iris","pupil",
            "beard","brow","lash","makeup","lipstick","blush",
            "tattoo","tatt_","decl","freckle","mole_","scar",
            "nail","fingernail","toenail"
        };
        foreach (var t in pats) if (p.Contains(t)) return true;
        return false;
    }

    // YPT stub: все .ypt в \effects\ или \ptfx.rpf\
    private static bool IsLightweightYpt(RpfFileEntry entry)
    {
        if (entry.Name == null) return false;
        string lo = entry.Name.ToLowerInvariant();
        if (!lo.EndsWith(".ypt")) return false;

        string ep = entry.Path != null ? entry.Path.Replace('/', '\\').ToLowerInvariant() : "";
        if (ep.Contains("\\effects\\") || ep.Contains("\\ptfx.rpf\\")) return true;
        return false;
    }

    // ── TEXTURE PROCESSING ────────────────────────────────────────────────────
    private bool ProcessYtd(RpfFile rpf, RpfFileEntry entry, string path)
    {
        byte[] data = null;
        try { data = rpf.ExtractFile(entry); }
        catch (Exception ex) { L("    [ytd] extract fail <" + entry.Name + ">: " + ex.Message, LogLevel.Warn); return false; }
        if (data == null || data.Length == 0) return false;

        var ytd = new YtdFile(entry);
        try { ytd.Load(data, entry); }
        catch (Exception ex) { L("    [ytd] load fail <" + entry.Name + ">: " + ex.Message, LogLevel.Warn); return false; }

        if (ytd.TextureDict == null) { L("    [ytd] no TextureDict: " + entry.Name, LogLevel.Warn); return false; }

        if (!ProcessDict(ytd.TextureDict, path)) return false;

        byte[] outBytes = null;
        try { outBytes = ytd.Save(); }
        catch (Exception ex) { L("    [ytd] save fail <" + entry.Name + ">: " + ex.Message, LogLevel.Error); return false; }
        if (outBytes == null || outBytes.Length == 0) return false;

        _writer.Stage(entry, outBytes);
        return true;
    }

    private bool ProcessYdr(RpfFile rpf, RpfFileEntry entry, string path)
    {
        byte[] data = null;
        try { data = rpf.ExtractFile(entry); } catch { return false; }
        if (data == null || data.Length == 0) return false;
        var ydr = new YdrFile(entry);
        try { ydr.Load(data, entry); } catch { return false; }
        if (ydr.Drawable == null || ydr.Drawable.ShaderGroup == null) return false;
        if (ydr.Drawable.ShaderGroup.TextureDictionary == null) return false;
        if (!ProcessDict(ydr.Drawable.ShaderGroup.TextureDictionary, path)) return false;
        byte[] ob = null;
        try { ob = ydr.Save(); } catch { return false; }
        if (ob == null || ob.Length == 0) return false;
        _writer.Stage(entry, ob);
        return true;
    }

    private bool ProcessYdd(RpfFile rpf, RpfFileEntry entry, string path)
    {
        byte[] data = null;
        try { data = rpf.ExtractFile(entry); } catch { return false; }
        if (data == null || data.Length == 0) return false;
        var ydd = new YddFile(entry);
        try { ydd.Load(data, entry); } catch { return false; }
        bool changed = false;
        if (ydd.DrawableDict != null && ydd.DrawableDict.Drawables != null &&
            ydd.DrawableDict.Drawables.data_items != null)
        {
            foreach (var d in ydd.DrawableDict.Drawables.data_items)
            {
                if (d == null || d.ShaderGroup == null) continue;
                if (d.ShaderGroup.TextureDictionary == null) continue;
                if (ProcessDict(d.ShaderGroup.TextureDictionary, path)) changed = true;
            }
        }
        if (!changed) return false;
        byte[] ob = null;
        try { ob = ydd.Save(); } catch { return false; }
        if (ob == null || ob.Length == 0) return false;
        _writer.Stage(entry, ob);
        return true;
    }

    private bool ProcessYft(RpfFile rpf, RpfFileEntry entry, string path)
    {
        byte[] data = null;
        try { data = rpf.ExtractFile(entry); } catch { return false; }
        if (data == null || data.Length == 0) return false;
        var yft = new YftFile(entry);
        try { yft.Load(data, entry); } catch { return false; }
        if (yft.Fragment == null || yft.Fragment.Drawable == null) return false;
        if (yft.Fragment.Drawable.ShaderGroup == null) return false;
        if (yft.Fragment.Drawable.ShaderGroup.TextureDictionary == null) return false;
        if (!ProcessDict(yft.Fragment.Drawable.ShaderGroup.TextureDictionary, path)) return false;
        byte[] ob = null;
        try { ob = yft.Save(); } catch { return false; }
        if (ob == null || ob.Length == 0) return false;
        _writer.Stage(entry, ob);
        return true;
    }

    // HandleProcessCorruptedStateExceptions позволяет catch поймать
    // AccessViolationException из CodeWalker (DDSIO.GetTexture unsafe-код).
    [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
    [System.Security.SecurityCritical]
    private bool ProcessDict(TextureDictionary dict, string fileName)
    {
        if (dict == null || dict.Textures == null || dict.Textures.data_items == null) return false;
        var items = dict.Textures.data_items;
        int changedCount = 0;
        // Параллельная обработка текстур: каждая tex независима, ProcessTex
        // пишет только в поля tex (уже лежит в массиве) — гонок нет.
        System.Threading.Tasks.Parallel.For(0, items.Length,
            new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = _opts.MaxThreads },
            delegate(int i)
            {
                var tex = items[i];
                if (tex == null) return;
                try { if (ProcessTex(tex, fileName)) Interlocked.Increment(ref changedCount); }
                catch (Exception ex)
                {
                    string tn2 = tex.Name != null ? tex.Name : "?";
                    L("    [tex] error <" + tn2 + "> in " + fileName + ": " + ex.Message, LogLevel.Warn);
                    Interlocked.Increment(ref _stats.TexturesFailed);
                }
            });
        return changedCount > 0;
    }

    private bool ProcessTex(Texture tex, string fileName)
    {
        // ── ФИЛЬТР ПО ИМЕНИ ТЕКСТУРЫ ──────────────────────────────────────────
        // ShouldSkipEntry работает по пути RPF/файла. Но текстуры воды и тела
        // персонажа часто лежат внутри общих YTD, чей путь не содержит нужных
        // паттернов — они проходили фильтр и портились. Проверяем имя самой
        // текстуры И имя контейнера.
        string nmChk = tex.Name != null ? tex.Name : "";
        if (nmChk.Equals("prop_vw_card_tex_01",StringComparison.OrdinalIgnoreCase) ||
            ShouldProtectPlayerTexture(fileName, nmChk) || (_opts.SkipPeds && IsNpcResource(fileName)))
        { Interlocked.Increment(ref _stats.TexturesSkipped); return false; }
        if (IsWaterFog(nmChk) || IsWaterFog(fileName))
        { Interlocked.Increment(ref _stats.TexturesSkipped); return false; }

        // ── ВЫБОР ПАРАМЕТРОВ СЖАТИЯ ПО КАТЕГОРИИ ───────────────────────────────
        int factor;
        bool gray;
        string tn = tex.Name != null ? tex.Name : "";
        bool isNorm = IsNormalMap(tn), isSpec = IsSpecMap(tn);
        bool isPalette = IsPalette(tn) || IsPalette(fileName);

        // ПАЛИТРЫ: не сжимать (factor=1), ВСЕГДА красить в ч/б (без сохранения розового)
        if (isPalette)
        {
            factor = 1;
            bool paletteGray = IsClothing(fileName) ? _opts.ClothingUseGrayscale : IsPed(fileName) ? _opts.PedsUseGrayscale : _opts.UseGrayscale;
            gray = paletteGray && !isNorm && !isSpec;
            if (!gray) { Interlocked.Increment(ref _stats.TexturesSkipped); return false; }
            if (_opts.VerboseLog) L("    [PALETTE] " + tn + " in " + fileName + " gray=" + gray, LogLevel.Info);
        }
        else if (IsClothing(fileName))
        {
            factor = _opts.ClothingCompressionFactor;
            gray = _opts.ClothingUseGrayscale && !isNorm && !isSpec 
                   ;
        }
        else if (IsPed(fileName))
        {
            factor = _opts.PedsCompressionFactor;
            gray = _opts.PedsUseGrayscale && !isNorm && !isSpec 
                   ;
        }
        else
        {
            factor = _opts.CompressionFactor;
            gray = _opts.UseGrayscale && !isNorm && !isSpec 
                   ;
        }

        // ── РАННИЙ ВЫХОД без DDSIO ─────────────────────────────────────────────
        // tex.Width/Height доступны прямо из ресурса. Если текстура заведомо
        // слишком мала — выходим ДО GetDDSFile, который аллоцирует и копирует
        // весь блок пикселей. На мелких текстурах это основная экономия.
        // НО! Палитры (_pal) всегда узкие (256x4), их не пропускаем!
        int srcW0 = 0, srcH0 = 0;
        try { srcW0 = tex.Width; srcH0 = tex.Height; } catch { }
        if (srcW0 > 0 && srcH0 > 0)
        {
            // Проверяем, даст ли уменьшение вообще что-то — тоже до GetDDSFile
            // ПАЛИТРЫ: не применяем minSize - они всегда обрабатываются для grayscale!
            bool   ns0    = IsNormalMap(tn) || IsSpecMap(tn);
            int    minSz0 = isPalette ? 1 : (ns0 ? 32 : _opts.MinTextureSize);
            int    pw     = Math.Max(minSz0, srcW0 / factor);
            int    ph     = Math.Max(minSz0, srcH0 / factor);
            if (!gray && !isPalette && pw >= srcW0 && ph >= srcH0)
            { Interlocked.Increment(ref _stats.TexturesSkipped); return false; }
        }

        if (tex.Depth != 1) { Interlocked.Increment(ref _stats.TexturesSkipped); return false; }
        byte[] dds = null;
        try { dds = DDSIO.GetDDSFile(tex); }
        catch (Exception ex)
        {
            string tn3 = tex.Name != null ? tex.Name : "?";
            L("    [tex] DDSIO fail <" + tn3 + ">: " + ex.Message, LogLevel.Warn);
            Interlocked.Increment(ref _stats.TexturesSkipped);
            return false;
        }
        if (dds == null || dds.Length < 128)
        { Interlocked.Increment(ref _stats.TexturesSkipped); return false; }

        var hdr = DdsEngine.ParseHeader(dds);
        if (hdr.Format == DdsEngine.DdsFmt.Unknown || hdr.Format == DdsEngine.DdsFmt.Bc7)
        {
            string tn4 = tex.Name != null ? tex.Name : "?";
            L("    [tex] skip <" + tn4 + "> [" + hdr.FormatName + "] in " + fileName);
            Interlocked.Increment(ref _stats.TexturesSkipped);
            return false;
        }

        // нормали/спек: не капим factor, но минимальный размер 32x32
        // ПАЛИТРЫ: не применяем minSize - они всегда обрабатываются для grayscale!
        int minSize = isPalette ? 1 : ((isNorm || isSpec) ? 32 : _opts.MinTextureSize);

        int tw = Math.Min(hdr.Width, Math.Max(minSize, hdr.Width / factor));
        int th = Math.Min(hdr.Height, Math.Max(minSize, hdr.Height / factor));

        // ПАЛИТРЫ: если factor=1, всё равно обрабатываем (для grayscale)
        if (!gray && !isPalette && tw >= hdr.Width && th >= hdr.Height)
        { Interlocked.Increment(ref _stats.TexturesSkipped); return false; }

        // ── BYPASS DDSIO.GetTexture ────────────────────────────────────────────
        // DDSIO.GetTexture(dds) использует SharpDX/D3D11 и крашит процесс через
        // AccessViolationException на некоторых текстурах — некатчуемо даже с
        // [HandleProcessCorruptedStateExceptions] т.к. после первого AVE D3D-девайс
        // остаётся в сломанном состоянии и следующий вызов убивает CLR насмерть.
        // Решение: вызываем DecompressToRgba/BilinearResize/BuildMipData напрямую
        // и записываем результат прямо в поля tex — без D3D11 вообще.
        // ──────────────────────────────────────────────────────────────────────

        // 1. Распаковать в RGBA — но НЕ mip 0, а наименьший mip >= цели.
        //    Если исходник 2048x2048 и цель 512x512, в DDS уже лежит готовый
        //    mip 2 = 512x512. Декодим его вместо 2048x2048 — экономия до 16x.
        var pick = DdsEngine.PickSourceMip(dds, hdr, tw, th);

        byte[] rgba = null;
        try { rgba = DdsEngine.DecompressRegion(dds, hdr.Format, pick.Offset, pick.Width, pick.Height); }
        catch (Exception ex)
        {
            L("    [tex] Decompress fail <" + tn + ">: " + ex.Message, LogLevel.Warn);
            Interlocked.Increment(ref _stats.TexturesFailed);
            return false;
        }
        if (rgba == null || rgba.Length == 0)
        { Interlocked.Increment(ref _stats.TexturesFailed); return false; }

        // 2. Grayscale (опционально)
        if (gray)
        {
            try
            {
                // ДЛЯ ВСЕХ: обычное ч/б без сохранения розового
                DdsEngine.ApplyGreyscale(rgba, pick.Width, pick.Height);
            }
            catch { }
        }

        // 3. Ресайз до целевого размера (часто уже 1:1 после mip-выбора)
        byte[] resized = null;
        try
        {
            resized = (pick.Width == tw && pick.Height == th)
                    ? rgba
                    : DdsEngine.BilinearResize(rgba, pick.Width, pick.Height, tw, th);
        }
        catch (Exception ex)
        {
            L("    [tex] Resize fail <" + tn + ">: " + ex.Message, LogLevel.Warn);
            Interlocked.Increment(ref _stats.TexturesFailed);
            return false;
        }
        if (resized == null || resized.Length == 0)
        { Interlocked.Increment(ref _stats.TexturesFailed); return false; }

        // 4. Сжать в BC + сгенерировать мип-цепочку
        int mipCount = 1;
        byte[] mipData = null;
        try { mipData = DdsEngine.BuildMipData(resized, tw, th, hdr.Format, out mipCount); }
        catch (Exception ex)
        {
            L("    [tex] BuildMips fail <" + tn + ">: " + ex.Message, LogLevel.Warn);
            Interlocked.Increment(ref _stats.TexturesFailed);
            return false;
        }
        if (mipData == null || mipData.Length == 0)
        { Interlocked.Increment(ref _stats.TexturesFailed); return false; }

        ushort newStride;
        if (!DdsEngine.CheckLegacyLayout(tw, th, hdr.Format, mipCount, mipData.Length, out newStride))
        {
            Interlocked.Increment(ref _stats.TexturesSkipped);
            return false;
        }
        string display = tn.Length > 28 ? tn.Substring(0, 28) : tn;
        string pad = new string(' ', Math.Max(0, 28 - display.Length));
        if (_opts.VerboseLog) L(string.Format("    [tex] {0}{1} {2}x{3} -> {4}x{5}  {6}{7}",
            display, pad, hdr.Width, hdr.Height, tw, th,
            hdr.Format, gray ? " +gray" : ""));

        tex.Width  = (ushort)tw;
        tex.Height = (ushort)th;
        tex.Levels = (byte)mipCount;
        tex.Stride = newStride;
        // tex.Format не меняем — формат остаётся тем же (BC1→BC1, BC3→BC3)
        if (tex.Data == null) tex.Data = new TextureData();
        tex.Data.FullData = mipData;
        Interlocked.Increment(ref _stats.TexturesShrunken);
        return true;
    }

    private static bool IsNormalMap(string n)
    {
        string s = n.ToLowerInvariant();
        return s.EndsWith("_n") || s.Contains("_n_") || s.Contains("normal")
            || s.Contains("_nrm") || s.Contains("_bump");
    }
    private static bool IsSpecMap(string n)
    {
        string s = n.ToLowerInvariant();
        return s.EndsWith("_s") || s.Contains("_s_") || s.Contains("spec")
            || s.Contains("_gloss") || s.Contains("_rough");
    }
    private static bool IsDiffuse(string n) { return !IsNormalMap(n) && !IsSpecMap(n); }

    // ── ПАЛИТРЫ (_pal) ────────────────────────────────────────────────────────
    // Палитры не сжимать (factor=1), но красить в ч/б с сохранением розового
    private static bool IsPalette(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        string p = s.ToLowerInvariant();
        string name = Path.GetFileNameWithoutExtension(p);
        return name.EndsWith("_pal") || name.Contains("_pal_") || name.EndsWith("_palette") || name == "palette";
    }

    // ── VEGETATION (трава, деревья, кусты) ────────────────────────────────────
    // Всегда красить в ч/б независимо от настроек
    private static bool IsVegetation(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        string p = s.ToLowerInvariant();

        // Явные паттерны растительности
        string[] vegPatterns = {
            "prop_bush","prop_tree","prop_veg","prop_plant",
            "_grass","grass_","_leaf","leaf_","_branch","branch_",
            "_palm","palm_","_pine","pine_","_cedar","cedar_",
            "_ivy","ivy_","_hedge","hedge_","_shrub","shrub_",
            "_flora","flora_","_foliage","foliage_",
            "nxg_im_","nxg_prop_tree","nxg_dc_","terrain_",
            "_dm_l","_core_","rockface","_rock","rock_",
            "_slod","slod_","_lod","billboard","tpage"
        };
        foreach (var pat in vegPatterns)
            if (p.Contains(pat)) return true;

        return false;
    }

    // ── STUBS ─────────────────────────────────────────────────────────────────
    private static volatile byte[] _ytdStub;
    private static readonly object _ytdLock = new object();

    private static byte[] BuildEmptyYtd()
    {
        if (_ytdStub != null) return _ytdStub;
        lock (_ytdLock)
        {
            if (_ytdStub != null) return _ytdStub;
            try
            {
                var ytd  = new YtdFile();
                var dict = new TextureDictionary();
                dict.Textures = new ResourcePointerList64<Texture>();
                dict.Textures.data_items = new Texture[0];
                dict.TextureNameHashes = new ResourceSimpleList64_uint();
                dict.TextureNameHashes.data_items = new uint[0];
                ytd.TextureDict = dict;
                _ytdStub = ytd.Save();
            }
            catch { _ytdStub = null; }
            return _ytdStub;
        }
    }

    private static byte[] StubForExt(string lo)
    {

        if (lo.EndsWith(".ytd")) return BuildEmptyYtd();
        if (lo.EndsWith(".bik")) return GetBikStub();
        return null;
    }

    private static readonly Lazy<byte[]> BlackVideo = new Lazy<byte[]>(() =>
        EmbeddedAssets.ReadBytes("black.bik") ?? throwMissing("black.bik"));

    private static byte[] throwMissing(string name)
    {
        throw new FileNotFoundException("Missing embedded asset: " + name);
    }
    private static byte[] GetBikStub() { return BlackVideo.Value; }
    private static readonly Lazy<byte[]> Effect = ResourceDonor("embedded_cut_iaaj.ypt",0x40240800,0x40000000);
    private static readonly Lazy<byte[]> Drawable = ResourceDonor("minimal_ydr.stub",0xa0020000,0x50000000);
    private static readonly Lazy<byte[]> Fragment = ResourceDonor("minimal_yft.stub",0xa0040000,0x20000000);
    private static readonly Lazy<byte[]> Bounds = ResourceDonor("minimal_ybn.stub",0x20020000,0xb0000000);
    private static byte[] GetYptStub() { return Effect.Value; }
    private static byte[] GetYdrStub() { return Drawable.Value; }
    private static byte[] GetYftStub() { return Fragment.Value; }
    private static byte[] GetYbnStub() { return Bounds.Value; }

    private static Lazy<byte[]> ResourceDonor(string name, uint sys, uint gfx)
    {
        return new Lazy<byte[]>(() => {
            byte[] pages = EmbeddedAssets.ReadBytes(name);
            if (pages == null || pages.Length != new RpfResourcePageFlags(sys).Size + new RpfResourcePageFlags(gfx).Size)
                throw new InvalidDataException("Invalid resource pages: " + name);
            using (var file = new MemoryStream())
            {
                var header = new BinaryWriter(file);
                header.Write(0x37435352u);
                header.Write(((sys >> 28) << 4) | (gfx >> 28));
                header.Write(sys); header.Write(gfx);
                using (var deflate = new System.IO.Compression.DeflateStream(file,System.IO.Compression.CompressionMode.Compress,true))
                    deflate.Write(pages,0,pages.Length);
                return file.ToArray();
            }
        });
    }
    // Check if entry is a map file (buildings, roads, landscape)
    // EXCLUDES: peds (a_c_, a_f_, a_m_, cs_, ig_, mp_f_, mp_m_, p_), props (prop_), vehicles (veh_)
    private bool IsMapFile(RpfFileEntry entry)
    {
        if (!_opts.RemoveMap) return false;
        if (entry.Name == null) return false;
        string lo = entry.Name.ToLowerInvariant();

        // Only process map-related extensions
        if (!lo.EndsWith(".ydr") && !lo.EndsWith(".yft") && !lo.EndsWith(".ytd") && !lo.EndsWith(".ybn"))
            return false;

        // Exclude peds (characters)
        if (lo.StartsWith("a_c_") || lo.StartsWith("a_f_") || lo.StartsWith("a_m_") ||
            lo.StartsWith("cs_") || lo.StartsWith("ig_") ||
            lo.StartsWith("mp_f_") || lo.StartsWith("mp_m_") || lo.StartsWith("p_"))
            return false;

        // Exclude props (movable objects)
        if (lo.StartsWith("prop_")) return false;

        // Exclude vehicles
        if (lo.StartsWith("veh_")) return false;

        // Exclude weapons
        if (lo.Contains("weapon") || lo.StartsWith("w_")) return false;

        // Everything else is map geometry
        return true;
    }

    // ── ARCHIVEFIX ────────────────────────────────────────────────────────────
    private void RunArchiveFix(string rpfPath)
    {
        string exe = WakaPaths.ArchiveFixExe;
        if (!File.Exists(exe))
            try { EmbeddedAssets.Extract("ArchiveFix.exe", null, exe); } catch { }
        if (!File.Exists(exe)) { L("  ArchiveFix не найден.", LogLevel.Warn); return; }
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName               = exe,
                Arguments              = "\"" + rpfPath + "\"",
                UseShellExecute        = false,
                CreateNoWindow         = true,
                RedirectStandardOutput = true,
                RedirectStandardError  = true,
                WorkingDirectory       = WakaPaths.ArchiveFixDir
            };
            using (var proc = Process.Start(psi))
            {
                if (proc == null) return;
                if (!proc.WaitForExit(600000))
                {
                    try { proc.Kill(); } catch { }
                    L("  ArchiveFix timeout: " + System.IO.Path.GetFileName(rpfPath), LogLevel.Warn);
                    return;
                }
                Interlocked.Increment(ref _stats.ArchiveFixRuns);
                if (proc.ExitCode != 0)
                    L("  ArchiveFix exit " + proc.ExitCode + " on " + System.IO.Path.GetFileName(rpfPath), LogLevel.Warn);
            }
        }
        catch (Exception ex) { L("  ArchiveFix error: " + ex.Message, LogLevel.Warn); }
    }
} // end GtaProcessor

// ─────────────────────────────────────────────────────────────────────────────
//  DDS ENGINE  —  decompress / resize / recompress BC1/BC3/BC4/BC5/BC7/RGBA8
// ─────────────────────────────────────────────────────────────────────────────
internal static class DdsEngine
{
    private const int DDS_MAGIC = 0x20534444;
    private const int FCC_DX10  = 0x30315844; // "DX10"

    public enum DdsFmt { Unknown, Bc1, Bc2, Bc3, Bc4, Bc5, Bc7, Rgba8 }

    public struct DdsHeader
    {
        public int Width, Height, MipCount;
        public DdsFmt Format;
        public string FormatName;    // human-readable name for skip logging
        public int DataOffset;       // 128 for classic, 148 for DX10
    }

    public static DdsHeader ParseHeader(byte[] dds)
    {
        var h = new DdsHeader { FormatName = "Unknown", DataOffset = 128 };
        if (dds == null || dds.Length < 128) return h;
        if (BitConverter.ToInt32(dds, 0) != DDS_MAGIC) return h;
        h.Height   = BitConverter.ToInt32(dds, 12);
        h.Width    = BitConverter.ToInt32(dds, 16);
        h.MipCount = BitConverter.ToInt32(dds, 28);
        if (h.MipCount == 0) h.MipCount = 1;
        int pfFlags = BitConverter.ToInt32(dds, 80);
        int fourcc  = BitConverter.ToInt32(dds, 84);
        int rgbBits = BitConverter.ToInt32(dds, 88);

        const int FCC_DXT1 = 0x31545844;
        const int FCC_DXT2 = 0x32545844; // DXT2 (BC2 premultiplied alpha)
        const int FCC_DXT3 = 0x33545844; // DXT3 (BC2)
        const int FCC_DXT5 = 0x35545844;
        const int FCC_ATI1 = 0x31495441;
        const int FCC_ATI2 = 0x32495441;
        const int FCC_BC5U = 0x55354342;
        const int FCC_BC4U = 0x55344342;

        if ((pfFlags & 4) != 0)
        {
            if (fourcc == FCC_DX10 && dds.Length >= 148)
            {
                // DX10 extended header at offset 128
                int dxgiFmt = BitConverter.ToInt32(dds, 128);
                h.DataOffset = 148;
                h.Format     = DxgiToFmt(dxgiFmt, out h.FormatName);
            }
            else if (fourcc == FCC_DXT1) { h.Format = DdsFmt.Bc1;  h.FormatName = "BC1/DXT1"; }
            else if (fourcc == FCC_DXT2 || fourcc == FCC_DXT3) { h.Format = DdsFmt.Bc2;  h.FormatName = "BC2/DXT2-3"; }
            else if (fourcc == FCC_DXT5) { h.Format = DdsFmt.Bc3;  h.FormatName = "BC3/DXT5"; }
            else if (fourcc == FCC_ATI1 || fourcc == FCC_BC4U) { h.Format = DdsFmt.Bc4;  h.FormatName = "BC4/ATI1"; }
            else if (fourcc == FCC_ATI2 || fourcc == FCC_BC5U)
                                         { h.Format = DdsFmt.Bc5;  h.FormatName = "BC5/ATI2"; }
            else
            {
                // Unknown FourCC - try BC3 as fallback (most compatible for compressed formats)
                h.Format = DdsFmt.Unknown;
                h.FormatName = "FCC_" + ((char)(fourcc & 0xFF)).ToString()
                                      + ((char)((fourcc >> 8) & 0xFF)).ToString()
                                      + ((char)((fourcc >> 16) & 0xFF)).ToString()
                                      + ((char)((fourcc >> 24) & 0xFF)).ToString();
            }
        }
        else if ((pfFlags & 0x40) != 0 && rgbBits == 32) { h.Format = DdsFmt.Rgba8; h.FormatName = "RGBA8"; }
        else if ((pfFlags & 0x40) != 0 && rgbBits == 24) { h.Format = DdsFmt.Unknown; h.FormatName = "RGB24"; }
        else if ((pfFlags & 0x40) != 0 && rgbBits == 16) { h.Format = DdsFmt.Unknown; h.FormatName = "RGB16"; }
        else if ((pfFlags & 0x20000) != 0 && rgbBits == 8) { h.Format = DdsFmt.Unknown; h.FormatName = "L8"; }
        else if ((pfFlags & 1) != 0 && rgbBits == 8) { h.Format = DdsFmt.Unknown; h.FormatName = "A8"; }
        else if (rgbBits > 0)
        {
            // Unknown pixel format - use RGBA8 as universal fallback
            h.Format = DdsFmt.Unknown;
            h.FormatName = "Unknown" + rgbBits + "bit";
        }
        return h;
    }

    private static DdsFmt DxgiToFmt(int dxgi, out string name)
    {
        switch (dxgi)
        {
            case 71: case 72: name = "BC1/DX10";  return DdsFmt.Bc1;
            case 74: case 75: name = "BC2/DX10";  return DdsFmt.Bc2; // BC2→treat as BC3
            case 77: case 78: name = "BC3/DX10";  return DdsFmt.Bc3;
            case 80: name = "BC4/DX10";  return DdsFmt.Bc4;
            case 83: name = "BC5/DX10";  return DdsFmt.Bc5;
            case 95: case 96: name = "BC6H/DX10"; return DdsFmt.Unknown; // HDR — skip
            case 98: case 99: name = "BC7/DX10";  return DdsFmt.Bc7;
            case 28: name = "RGBA8/DX10";          return DdsFmt.Rgba8;
            case 87: name = "BGRA8/DX10";          return DdsFmt.Rgba8; // will swap channels
            default: name = "DXGI_" + dxgi;        return DdsFmt.Unknown;
        }
    }

    // ── DECOMPRESS ────────────────────────────────────────────────────────────
    public static int BytesPerBlock(DdsFmt f)
    { return (f == DdsFmt.Bc1 || f == DdsFmt.Bc4) ? 8 : 16; }

    // Размер одного mip-уровня в байтах.
    private static int MipByteSize(int w, int h, DdsFmt fmt)
    {
        if (fmt == DdsFmt.Rgba8) return w * h * 4;
        return Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * BytesPerBlock(fmt);
    }

    // ── ВЫБОР ИСХОДНОГО MIP ───────────────────────────────────────────────────
    // Ключевая оптимизация: нет смысла декодить mip 0 (2048x2048) и потом
    // ресайзить до 512x512, если в DDS уже лежит готовый mip 2 = 512x512.
    // Находим наименьший mip, который >= целевого размера, и декодим ЕГО.
    // Экономия до 16x работы декодера на крупных текстурах.
    public struct MipPick { public int Offset, Width, Height; }

    public static MipPick PickSourceMip(byte[] dds, DdsHeader hdr, int targetW, int targetH)
    {
        var pick = new MipPick
        {
            Offset = hdr.DataOffset > 0 ? hdr.DataOffset : 128,
            Width  = hdr.Width,
            Height = hdr.Height
        };
        int levels = hdr.MipCount > 0 ? hdr.MipCount : 1;
        if (levels <= 1) return pick;

        int off = pick.Offset, w = hdr.Width, h = hdr.Height;
        for (int lvl = 0; lvl < levels; lvl++)
        {
            int sz = MipByteSize(w, h, hdr.Format);
            // Данных на этот уровень не хватает — дальше идти нельзя
            if (off + sz > dds.Length) break;

            // Этот уровень ещё покрывает цель — запоминаем как лучший
            if (w >= targetW && h >= targetH)
            { pick.Offset = off; pick.Width = w; pick.Height = h; }
            else break; // уже мельче цели — предыдущий был оптимальным

            if (w <= 4 || h <= 4) break;
            off += sz;
            w = Math.Max(1, w / 2);
            h = Math.Max(1, h / 2);
        }
        return pick;
    }

    public static byte[] DecompressToRgba(byte[] dds, DdsHeader hdr)
    {
        return DecompressRegion(dds, hdr.Format,
            hdr.DataOffset > 0 ? hdr.DataOffset : 128, hdr.Width, hdr.Height);
    }

    // Декод произвольного mip-уровня. Пишет напрямую в byte[] — без Color[].
    public static byte[] DecompressRegion(byte[] dds, DdsFmt fmt, int dataOff, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        if (fmt == DdsFmt.Rgba8)
        {
            int len = Math.Min(w * h * 4, dds.Length - dataOff);
            if (len > 0) Buffer.BlockCopy(dds, dataOff, rgba, 0, len);
            return rgba;
        }

        int blocksX = Math.Max(1, (w + 3) / 4);
        int blocksY = Math.Max(1, (h + 3) / 4);
        int bpb     = BytesPerBlock(fmt);

        // Крупные текстуры декодим построчно параллельно.
        // Каждая строка блоков пишет в свою полосу rgba — гонок нет.
        if (blocksY >= 8 && blocksX * blocksY >= 1024)
        {
            System.Threading.Tasks.Parallel.For(0, blocksY, by =>
            { DecodeBlockRow(dds, fmt, dataOff, w, h, blocksX, bpb, by, rgba); });
        }
        else
        {
            for (int by = 0; by < blocksY; by++)
                DecodeBlockRow(dds, fmt, dataOff, w, h, blocksX, bpb, by, rgba);
        }
        return rgba;
    }

    // Декодит одну строку блоков. blk — локальный буфер, переиспользуется
    // на всю строку вместо аллокации Color[16] на каждый блок.
    private static void DecodeBlockRow(byte[] dds, DdsFmt fmt, int dataOff,
        int w, int h, int blocksX, int bpb, int by, byte[] rgba)
    {
        byte[] blk = new byte[64];
        for (int bx = 0; bx < blocksX; bx++)
        {
            int off = dataOff + (by * blocksX + bx) * bpb;
            if (off + bpb > dds.Length) break;

            switch (fmt)
            {
                case DdsFmt.Bc1: DecBC1(dds, off, blk); break;
                case DdsFmt.Bc2: DecBC2(dds, off, blk); break;
                case DdsFmt.Bc3: DecBC3(dds, off, blk); break;
                case DdsFmt.Bc4: DecBC4Gray(dds, off, blk); break;
                case DdsFmt.Bc5: DecBC5(dds, off, blk); break;
                case DdsFmt.Bc7: DecBC7(dds, off, blk); break;
                default: continue;
            }

            int baseX = bx * 4, baseY = by * 4;
            int maxPy = Math.Min(4, h - baseY);
            int maxPx = Math.Min(4, w - baseX);
            for (int py = 0; py < maxPy; py++)
            {
                int di = ((baseY + py) * w + baseX) * 4;
                int si = py * 16;
                Buffer.BlockCopy(blk, si, rgba, di, maxPx * 4);
            }
        }
    }

    // ── ДЕКОДЕРЫ БЕЗ АЛЛОКАЦИЙ ────────────────────────────────────────────────
    // Пишут 4x4 RGBA прямо в blk[64]. Никаких Color[]/byte[] на блок.

    private static void DecBC1(byte[] d, int o, byte[] blk)
    {
        int c0 = d[o] | (d[o + 1] << 8);
        int c1 = d[o + 2] | (d[o + 3] << 8);

        // распаковка RGB565 → 8 бит, без Color
        int r0 = (c0 >> 11) & 0x1F, g0 = (c0 >> 5) & 0x3F, b0 = c0 & 0x1F;
        int r1 = (c1 >> 11) & 0x1F, g1 = (c1 >> 5) & 0x3F, b1 = c1 & 0x1F;
        r0 = (r0 << 3) | (r0 >> 2); g0 = (g0 << 2) | (g0 >> 4); b0 = (b0 << 3) | (b0 >> 2);
        r1 = (r1 << 3) | (r1 >> 2); g1 = (g1 << 2) | (g1 >> 4); b1 = (b1 << 3) | (b1 >> 2);

        // палитра 4 цвета в плоских массивах на стеке
        int pr0 = r0, pg0 = g0, pb0 = b0, pa0 = 255;
        int pr1 = r1, pg1 = g1, pb1 = b1, pa1 = 255;
        int pr2, pg2, pb2, pa2, pr3, pg3, pb3, pa3;
        if (c0 > c1)
        {
            pr2 = (r0 * 2 + r1) / 3; pg2 = (g0 * 2 + g1) / 3; pb2 = (b0 * 2 + b1) / 3; pa2 = 255;
            pr3 = (r0 + r1 * 2) / 3; pg3 = (g0 + g1 * 2) / 3; pb3 = (b0 + b1 * 2) / 3; pa3 = 255;
        }
        else
        {
            pr2 = (r0 + r1) / 2; pg2 = (g0 + g1) / 2; pb2 = (b0 + b1) / 2; pa2 = 255;
            pr3 = 0; pg3 = 0; pb3 = 0; pa3 = 0; // 1-bit alpha: индекс 3 прозрачный
        }

        uint bits = (uint)(d[o + 4] | (d[o + 5] << 8) | (d[o + 6] << 16) | (d[o + 7] << 24));
        for (int i = 0; i < 16; i++)
        {
            int idx = (int)((bits >> (i * 2)) & 3);
            int di  = i * 4;
            if (idx == 0)      { blk[di]=(byte)pr0; blk[di+1]=(byte)pg0; blk[di+2]=(byte)pb0; blk[di+3]=(byte)pa0; }
            else if (idx == 1) { blk[di]=(byte)pr1; blk[di+1]=(byte)pg1; blk[di+2]=(byte)pb1; blk[di+3]=(byte)pa1; }
            else if (idx == 2) { blk[di]=(byte)pr2; blk[di+1]=(byte)pg2; blk[di+2]=(byte)pb2; blk[di+3]=(byte)pa2; }
            else               { blk[di]=(byte)pr3; blk[di+1]=(byte)pg3; blk[di+2]=(byte)pb3; blk[di+3]=(byte)pa3; }
        }
    }

    // Восстанавливает 8 уровней BC4/alpha-канала в переданный vals[8]
    private static void BuildRamp8(byte v0, byte v1, byte[] vals)
    {
        vals[0] = v0; vals[1] = v1;
        if (v0 > v1)
            for (int i = 2; i < 8; i++) vals[i] = (byte)(((8 - i) * v0 + (i - 1) * v1) / 7);
        else
        {
            for (int i = 2; i < 6; i++) vals[i] = (byte)(((6 - i) * v0 + (i - 1) * v1) / 5);
            vals[6] = 0; vals[7] = 255;
        }
    }

    private static ulong Read48(byte[] d, int o)
    {
        return (ulong)d[o] | ((ulong)d[o+1] << 8) | ((ulong)d[o+2] << 16)
             | ((ulong)d[o+3] << 24) | ((ulong)d[o+4] << 32) | ((ulong)d[o+5] << 40);
    }

    [ThreadStatic] private static byte[] _ramp;
    private static byte[] Ramp { get { if (_ramp == null) _ramp = new byte[8]; return _ramp; } }

    private static void DecBC2(byte[] d, int o, byte[] blk)
    {
        DecBC1(d, o + 8, blk);                 // RGB из BC1-части (байты 8-15)
        // Explicit alpha: 8 байт = 16 пикселей × 4 бита
        for (int i = 0; i < 16; i++)
        {
            int byteIdx = i / 2;               // каждый байт = 2 пикселя
            int shift = (i & 1) == 0 ? 0 : 4;  // low/high nibble
            int a4 = (d[o + byteIdx] >> shift) & 0xF;
            blk[i * 4 + 3] = (byte)((a4 << 4) | a4); // 4-bit → 8-bit: repeat nibble
        }
    }

    private static void DecBC3(byte[] d, int o, byte[] blk)
    {
        DecBC1(d, o + 8, blk);                 // RGB из BC1-части
        byte[] a = Ramp;
        BuildRamp8(d[o], d[o + 1], a);
        ulong abits = Read48(d, o + 2);
        for (int i = 0; i < 16; i++)
            blk[i * 4 + 3] = a[(int)((abits >> (i * 3)) & 7)];
    }

    private static void DecBC4Gray(byte[] d, int o, byte[] blk)
    {
        byte[] v = Ramp;
        BuildRamp8(d[o], d[o + 1], v);
        ulong bits = Read48(d, o + 2);
        for (int i = 0; i < 16; i++)
        {
            byte g = v[(int)((bits >> (i * 3)) & 7)];
            int di = i * 4;
            blk[di] = g; blk[di + 1] = g; blk[di + 2] = g; blk[di + 3] = 255;
        }
    }

    private static void DecBC5(byte[] d, int o, byte[] blk)
    {
        byte[] v = Ramp;
        // R-канал
        BuildRamp8(d[o], d[o + 1], v);
        ulong rb = Read48(d, o + 2);
        for (int i = 0; i < 16; i++) blk[i * 4] = v[(int)((rb >> (i * 3)) & 7)];
        // G-канал
        BuildRamp8(d[o + 8], d[o + 9], v);
        ulong gb = Read48(d, o + 10);
        for (int i = 0; i < 16; i++)
        {
            int di = i * 4;
            blk[di + 1] = v[(int)((gb >> (i * 3)) & 7)];
            blk[di + 2] = 128; blk[di + 3] = 255;
        }
    }

    // BC7 редкий — переиспользуем существующий декодер и копируем в blk
    private static void DecBC7(byte[] d, int o, byte[] blk)
    {
        Color[] px = DecompBC7(d, o);
        if (px == null) return;
        for (int i = 0; i < 16; i++)
        {
            Color c = px[i]; int di = i * 4;
            blk[di] = c.R; blk[di + 1] = c.G; blk[di + 2] = c.B; blk[di + 3] = c.A;
        }
    }

    private static Color[] DecompBC1(byte[] d, int o)
    {
        ushort c0 = BitConverter.ToUInt16(d, o);
        ushort c1 = BitConverter.ToUInt16(d, o+2);
        uint bits = BitConverter.ToUInt32(d, o+4);
        Color[] col = new Color[4];
        col[0] = Rgb565(c0); col[1] = Rgb565(c1);
        if (c0 > c1)
        {
            col[2] = Color.FromArgb(255,(col[0].R*2+col[1].R)/3,(col[0].G*2+col[1].G)/3,(col[0].B*2+col[1].B)/3);
            col[3] = Color.FromArgb(255,(col[0].R+col[1].R*2)/3,(col[0].G+col[1].G*2)/3,(col[0].B+col[1].B*2)/3);
        }
        else
        {
            col[2] = Color.FromArgb(255,(col[0].R+col[1].R)/2,(col[0].G+col[1].G)/2,(col[0].B+col[1].B)/2);
            col[3] = Color.Transparent;
        }
        var r = new Color[16];
        for (int i=0;i<16;i++) r[i]=col[(bits>>(i*2))&3];
        return r;
    }

    private static Color[] DecompBC3(byte[] d, int o)
    {
        byte a0=d[o],a1=d[o+1];
        byte[] alphas = new byte[8]; alphas[0]=a0; alphas[1]=a1;
        if (a0>a1) for(int i=2;i<8;i++) alphas[i]=(byte)(((8-i)*a0+(i-1)*a1)/7);
        else { for(int i=2;i<6;i++) alphas[i]=(byte)(((6-i)*a0+(i-1)*a1)/5); alphas[6]=0; alphas[7]=255; }
        ulong abits=0;
        for(int i=2;i<8;i++) abits|=((ulong)d[o+i]<<((i-2)*8));
        Color[] rgb = DecompBC1(d, o+8);
        var r = new Color[16];
        for(int i=0;i<16;i++) r[i]=Color.FromArgb(alphas[(abits>>(i*3))&7],rgb[i].R,rgb[i].G,rgb[i].B);
        return r;
    }

    private static Color[] DecompBC5(byte[] d, int o)
    {
        byte[] rv = DecompBC4(d, o), gv = DecompBC4(d, o+8);
        var r = new Color[16];
        for(int i=0;i<16;i++) r[i]=Color.FromArgb(255,rv[i],gv[i],128);
        return r;
    }

    private static byte[] DecompBC4(byte[] d, int o)
    {
        byte v0=d[o],v1=d[o+1];
        byte[] vals=new byte[8]; vals[0]=v0; vals[1]=v1;
        if(v0>v1) for(int i=2;i<8;i++) vals[i]=(byte)(((8-i)*v0+(i-1)*v1)/7);
        else { for(int i=2;i<6;i++) vals[i]=(byte)(((6-i)*v0+(i-1)*v1)/5); vals[6]=0; vals[7]=255; }
        ulong bits=0;
        for(int i=2;i<8;i++) bits|=((ulong)d[o+i]<<((i-2)*8));
        byte[] r=new byte[16];
        for(int i=0;i<16;i++) r[i]=vals[(bits>>(i*3))&7];
        return r;
    }

    // BC4 block decompressed as Color[] (grayscale: R=G=B=value, A=255)
    private static Color[] DecompBC4Block(byte[] d, int o)
    {
        byte[] vals = DecompBC4(d, o);
        var r = new Color[16];
        for (int i = 0; i < 16; i++) r[i] = Color.FromArgb(255, vals[i], vals[i], vals[i]);
        return r;
    }

    // ── BC7 DECOMPRESS ────────────────────────────────────────────────────────
    // Simplified BC7 decoder: full mode 6, approximate for modes 0-5/7.
    // Sufficient for resize pipeline — we re-encode as BC3 anyway.
    private static Color[] DecompBC7(byte[] d, int o)
    {
        var px = new Color[16];
        // Default: opaque black fallback
        for (int i = 0; i < 16; i++) px[i] = Color.FromArgb(255, 0, 0, 0);

        // Read 128-bit block as two ulongs
        ulong lo = 0, hi = 0;
        for (int i = 0; i < 8; i++) lo |= ((ulong)d[o + i]) << (i * 8);
        for (int i = 0; i < 8; i++) hi |= ((ulong)d[o + 8 + i]) << (i * 8);

        // Determine mode from LSB
        int mode = -1;
        for (int m = 0; m <= 7; m++) { if ((lo & (1UL << m)) != 0) { mode = m; break; } }
        if (mode < 0) return px;

        if (mode == 6)
        {
            // Mode 6: 1 subset, 2 endpoints RGBA (7-bit each), 1-bit P per endpoint, 4-bit indices
            // Bit layout: [0]=1 (mode), [1..7]=R0, [8..14]=R1, [15..21]=G0, [22..28]=G1,
            //              [29..35]=B0, [36..42]=B1, [43..49]=A0, [50..56]=A1,
            //              [57]=P0, [58]=P1, [59..122]=indices (4 bits each, 16 pixels)
            int r0 = (int)((lo >> 1)  & 0x7F);
            int r1 = (int)((lo >> 8)  & 0x7F);
            int g0 = (int)((lo >> 15) & 0x7F);
            int g1 = (int)((lo >> 22) & 0x7F);
            int b0 = (int)((lo >> 29) & 0x7F);
            int b1 = (int)((lo >> 36) & 0x7F);
            int a0 = (int)((lo >> 43) & 0x7F);
            int a1 = (int)((lo >> 50) & 0x7F);
            int p0 = (int)((lo >> 57) & 1);
            int p1 = (int)((lo >> 58) & 1);

            // Apply P-bits (extend 7-bit to 8-bit)
            r0 = (r0 << 1) | p0; r1 = (r1 << 1) | p1;
            g0 = (g0 << 1) | p0; g1 = (g1 << 1) | p1;
            b0 = (b0 << 1) | p0; b1 = (b1 << 1) | p1;
            a0 = (a0 << 1) | p0; a1 = (a1 << 1) | p1;

            // Interpolation weights for 4-bit (16 weights)
            int[] w4 = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

            // Indices start at bit 59 — first pixel is anchor (3 bits), rest 4 bits
            ulong idxBits = (lo >> 59) | (hi << 5);

            for (int i = 0; i < 16; i++)
            {
                int idx;
                if (i == 0) { idx = (int)(idxBits & 0x7); idxBits >>= 3; }  // anchor: 3 bits
                else         { idx = (int)(idxBits & 0xF); idxBits >>= 4; }
                int wt = w4[idx];
                int r = (r0 * (64 - wt) + r1 * wt + 32) >> 6;
                int g = (g0 * (64 - wt) + g1 * wt + 32) >> 6;
                int b = (b0 * (64 - wt) + b1 * wt + 32) >> 6;
                int a = (a0 * (64 - wt) + a1 * wt + 32) >> 6;
                px[i] = Color.FromArgb(Clamp255(a), Clamp255(r), Clamp255(g), Clamp255(b));
            }
        }
        else
        {
            // Modes 0-5, 7: approximate — extract first two RGB endpoints from known offsets
            // and return a flat average color. Not pixel-perfect but avoids black blocks.
            int[] modeSubsets = { 3, 2, 3, 2, 1, 1, 1, 2 };
            int[] modeBitsPerEp = { 4, 6, 5, 7, 5, 7, 7, 5 }; // color bits per component per endpoint
            int subsets = modeSubsets[mode];
            int cbits   = modeBitsPerEp[mode];
            int bitPos  = mode + 1; // skip mode bits

            // For a rough decode: skip partition bits and just grab first endpoint pair
            // Partition bits: modes 0,2 = 4 bits, modes 1,3,7 = 6 bits, modes 4,5,6 = 0 bits
            int[] partBits = { 4, 6, 6, 6, 0, 0, 0, 6 };
            bitPos += partBits[mode]; // skip partition

            // Rotation bits: mode 4=2, mode 5=2, others=0
            if (mode == 4) bitPos += 2;
            if (mode == 5) bitPos += 2;
            // Index selection bit: mode 4=1
            if (mode == 4) bitPos += 1;

            // Read R0, R1, G0, G1, B0, B1 (interleaved by component)
            Func<int, ulong> readBits = (n) =>
            {
                ulong val = 0;
                for (int k = 0; k < n; k++)
                {
                    int bp = bitPos + k;
                    ulong bit = bp < 64 ? (lo >> bp) & 1 : (hi >> (bp - 64)) & 1;
                    val |= bit << k;
                }
                bitPos += n;
                return val;
            };

            int numEp = subsets * 2;
            int[] rs = new int[numEp], gs = new int[numEp], bs = new int[numEp];
            for (int ep = 0; ep < numEp; ep++) rs[ep] = (int)readBits(cbits);
            for (int ep = 0; ep < numEp; ep++) gs[ep] = (int)readBits(cbits);
            for (int ep = 0; ep < numEp; ep++) bs[ep] = (int)readBits(cbits);

            // Scale endpoints to 8-bit
            int shift = 8 - cbits;
            int r0 = (rs[0] << shift) | (rs[0] >> (cbits - shift));
            int r1 = (rs[1] << shift) | (rs[1] >> (cbits - shift));
            int g0 = (gs[0] << shift) | (gs[0] >> (cbits - shift));
            int g1 = (gs[1] << shift) | (gs[1] >> (cbits - shift));
            int b0 = (bs[0] << shift) | (bs[0] >> (cbits - shift));
            int b1 = (bs[1] << shift) | (bs[1] >> (cbits - shift));

            // Fill all pixels with midpoint of first endpoint pair (approximate)
            int rm = Clamp255((r0 + r1) / 2);
            int gm = Clamp255((g0 + g1) / 2);
            int bm = Clamp255((b0 + b1) / 2);
            for (int i = 0; i < 16; i++) px[i] = Color.FromArgb(255, rm, gm, bm);
        }
        return px;
    }

    private static int Clamp255(int v) { return v < 0 ? 0 : v > 255 ? 255 : v; }

    private static Color Rgb565(ushort v)
    {
        int r=(v>>11)&0x1F, g=(v>>5)&0x3F, b=v&0x1F;
        return Color.FromArgb(255,(r<<3)|(r>>2),(g<<2)|(g>>4),(b<<3)|(b>>2));
    }
    private static ushort ToRgb565(byte r,byte g,byte b)
    { return (ushort)(((r>>3)<<11)|((g>>2)<<5)|(b>>3)); }

    // ── BILINEAR RESIZE ───────────────────────────────────────────────────────
    public static byte[] BilinearResize(byte[] rgba, int sw, int sh, int dw, int dh)
    {
        if (sw<=0||sh<=0||dw<=0||dh<=0) return rgba;
        byte[] out2 = new byte[dw*dh*4];
        double xr=(double)sw/dw, yr=(double)sh/dh;
        // Параллельно по строкам на крупных изображениях; каждая строка пишет
        // в свой диапазон out2 — блокировок не нужно.
        System.Action<int> doRow = delegate(int y)
        {
            double sy=(y+0.5)*yr-0.5; if(sy<0)sy=0;
            int y0=(int)sy, y1=System.Math.Min(y0+1,sh-1); double fy=sy-y0;
            for(int x=0;x<dw;x++)
            {
                double sx=(x+0.5)*xr-0.5; if(sx<0)sx=0;
                int x0=(int)sx, x1=System.Math.Min(x0+1,sw-1); double fx=sx-x0;
                int i00=(y0*sw+x0)*4,i10=(y0*sw+x1)*4,i01=(y1*sw+x0)*4,i11=(y1*sw+x1)*4;
                int di=(y*dw+x)*4;
                for(int c=0;c<4;c++)
                {
                    double top=rgba[i00+c]*(1-fx)+rgba[i10+c]*fx;
                    double bot=rgba[i01+c]*(1-fx)+rgba[i11+c]*fx;
                    out2[di+c]=(byte)System.Math.Max(0,System.Math.Min(255,(int)(top*(1-fy)+bot*fy+0.5)));
                }
            }
        };
        if (dh >= 16 && (long)dw * dh >= 4096)
            System.Threading.Tasks.Parallel.For(0, dh, doRow);
        else
            for (int y = 0; y < dh; y++) doRow(y);
        return out2;
    }

    public static void ApplyGreyscale(byte[] rgba, int w, int h)
    {
        for(int i=0;i<w*h*4;i+=4)
        {
            byte lum=(byte)(rgba[i]*0.2126+rgba[i+1]*0.7152+rgba[i+2]*0.0722);
            rgba[i]=rgba[i+1]=rgba[i+2]=lum;
        }
    }

    // Grayscale с сохранением розового (#FF00FF) для палитр
    public static void ApplyGreyscalePreserveMagenta(byte[] rgba, int w, int h)
    {
        for(int i=0;i<w*h*4;i+=4)
        {
            byte r = rgba[i], g = rgba[i+1], b = rgba[i+2];

            // Розовый/пурпурный (magenta) в GTA V используется для маски раскраски
            // Считаем розовым если R и B близки к 255, а G близок к 0
            bool isMagenta = r > 240 && b > 240 && g < 20;

            if (!isMagenta)
            {
                byte lum=(byte)(r*0.2126+g*0.7152+b*0.0722);
                rgba[i]=rgba[i+1]=rgba[i+2]=lum;
            }
            // else - оставляем розовый как есть
        }
    }

    // ── BLOCK FILL (без аллокаций) ────────────────────────────────────────────
    // Заполняет существующий blk[64] пикселями тайла (bx,by) из rgba.
    // Используется всеми компрессорами вместо Extract4x4, который аллоцирует.
    private static void Fill4x4(byte[] rgba, int w, int h, int bx, int by, byte[] blk)
    {
        for(int py=0;py<4;py++) for(int px=0;px<4;px++)
        {
            int sx=bx*4+px, sy=by*4+py;
            if(sx>=w)sx=w-1; if(sx<0)sx=0;
            if(sy>=h)sy=h-1; if(sy<0)sy=0;
            int si=(sy*w+sx)*4, di=(py*4+px)*4;
            if(si+3<rgba.Length){blk[di]=rgba[si];blk[di+1]=rgba[si+1];blk[di+2]=rgba[si+2];blk[di+3]=rgba[si+3];}
            else{blk[di]=0;blk[di+1]=0;blk[di+2]=0;blk[di+3]=255;}
        }
    }

    // ── BC1 COMPRESS ──────────────────────────────────────────────────────────
    // Параллель по строкам блоков. Каждая строка пишет в свой участок out2
    // (offset детерминирован от by) — блокировок не нужно.
    public static byte[] CompressBC1(byte[] rgba, int w, int h)
    {
        int bx=Math.Max(1,(w+3)/4), by2=Math.Max(1,(h+3)/4);
        byte[] out2=new byte[bx*by2*8];
        RunBlockRows(by2, bx, delegate(int by, byte[] blk)
        {
            int off = by * bx * 8;
            for (int bxx = 0; bxx < bx; bxx++)
            { Fill4x4(rgba, w, h, bxx, by, blk); EncBC1(blk, out2, off); off += 8; }
        });
        return out2;
    }

    public static byte[] CompressBC2(byte[] rgba, int w, int h)
    {
        int bx=Math.Max(1,(w+3)/4), by2=Math.Max(1,(h+3)/4);
        byte[] out2=new byte[bx*by2*16];
        RunBlockRows(by2, bx, delegate(int by, byte[] blk)
        {
            int off = by * bx * 16;
            for (int bxx = 0; bxx < bx; bxx++)
            {
                Fill4x4(rgba, w, h, bxx, by, blk);
                // BC2: 8 байт explicit alpha + 8 байт BC1 для RGB
                for (int i = 0; i < 16; i++)
                {
                    int byteIdx = i / 2;
                    int shift = (i & 1) == 0 ? 0 : 4;
                    int a8 = blk[i * 4 + 3];
                    int a4 = a8 >> 4; // 8-bit → 4-bit (теряем младшие биты)
                    out2[off + byteIdx] |= (byte)(a4 << shift);
                }
                EncBC1(blk, out2, off + 8); // RGB в BC1
                off += 16;
            }
        });
        return out2;
    }

    // Диспетчер строк блоков: параллельно на крупных текстурах, иначе линейно.
    // blk[64] аллоцируется один раз на поток, не на блок.
    private static void RunBlockRows(int rows, int cols, Action<int, byte[]> body)
    {
        if (rows >= 8 && rows * cols >= 1024)
        {
            System.Threading.Tasks.Parallel.For(0, rows,
                delegate() { return new byte[64]; },
                delegate(int by, System.Threading.Tasks.ParallelLoopState st, byte[] blk)
                { body(by, blk); return blk; },
                delegate(byte[] blk) { });
        }
        else
        {
            byte[] blk = new byte[64];
            for (int by = 0; by < rows; by++) body(by, blk);
        }
    }

    private static void EncBC1(byte[] blk, byte[] out2, int off)
    {
        byte rMin=255,gMin=255,bMin=255,rMax=0,gMax=0,bMax2=0;
        for(int i=0;i<16;i++){byte r=blk[i*4],g=blk[i*4+1],b=blk[i*4+2];
            if(r<rMin)rMin=r;if(r>rMax)rMax=r;if(g<gMin)gMin=g;if(g>gMax)gMax=g;if(b<bMin)bMin=b;if(b>bMax2)bMax2=b;}
        ushort c0=ToRgb565(rMax,gMax,bMax2), c1=ToRgb565(rMin,gMin,bMin);
        if(c0<c1){ushort t=c0;c0=c1;c1=t;byte tr=rMax,tg=gMax,tb=bMax2;rMax=rMin;gMax=gMin;bMax2=bMin;rMin=tr;gMin=tg;bMin=tb;}
        int[] cols={rMax,gMax,bMax2,rMin,gMin,bMin,
            (rMax*2+rMin)/3,(gMax*2+gMin)/3,(bMax2*2+bMin)/3,
            (rMax+rMin*2)/3,(gMax+gMin*2)/3,(bMax2+bMin*2)/3};
        uint bits=0;
        for(int i=0;i<16;i++){byte r=blk[i*4],g=blk[i*4+1],b=blk[i*4+2];
            int best=0,bestD=int.MaxValue;
            for(int k=0;k<4;k++){int dr=r-cols[k*3],dg=g-cols[k*3+1],db=b-cols[k*3+2];int d=dr*dr+dg*dg+db*db;if(d<bestD){bestD=d;best=k;}}
            bits|=(uint)(best<<(i*2));}
        BitConverter.GetBytes(c0).CopyTo(out2,off);
        BitConverter.GetBytes(c1).CopyTo(out2,off+2);
        BitConverter.GetBytes(bits).CopyTo(out2,off+4);
    }

    // ── BC3 COMPRESS ──────────────────────────────────────────────────────────
    public static byte[] CompressBC3(byte[] rgba, int w, int h)
    {
        int bx=Math.Max(1,(w+3)/4), by2=Math.Max(1,(h+3)/4);
        byte[] out2=new byte[bx*by2*16];
        RunBlockRows(by2, bx, delegate(int by, byte[] blk)
        {
            int off = by * bx * 16;
            for (int bxx = 0; bxx < bx; bxx++)
            { Fill4x4(rgba, w, h, bxx, by, blk); EncAlpha(blk, out2, off); EncBC1(blk, out2, off+8); off += 16; }
        });
        return out2;
    }

    private static void EncAlpha(byte[] blk, byte[] out2, int off)
    {
        byte aMin=255,aMax=0;
        for(int i=0;i<16;i++){byte a=blk[i*4+3];if(a<aMin)aMin=a;if(a>aMax)aMax=a;}
        out2[off]=aMax; out2[off+1]=aMin;
        byte[] alphas=new byte[8]; alphas[0]=aMax; alphas[1]=aMin;
        if(aMax>aMin) for(int i=2;i<8;i++) alphas[i]=(byte)(((8-i)*aMax+(i-1)*aMin)/7);
        else { for(int i=2;i<6;i++) alphas[i]=(byte)(((6-i)*aMax+(i-1)*aMin)/5); alphas[6]=0; alphas[7]=255; }
        ulong bits=0;
        for(int i=0;i<16;i++){byte a=blk[i*4+3];int best=0,bestD=int.MaxValue;
            for(int k=0;k<8;k++){int d=Math.Abs(a-alphas[k]);if(d<bestD){bestD=d;best=k;}}
            bits|=((ulong)best<<(i*3));}
        for(int i=0;i<6;i++) out2[off+2+i]=(byte)((bits>>(i*8))&0xFF);
    }

    // ── BC5 COMPRESS ──────────────────────────────────────────────────────────
    public static byte[] CompressBC5(byte[] rgba, int w, int h)
    {
        int bx=Math.Max(1,(w+3)/4), by2=Math.Max(1,(h+3)/4);
        byte[] out2=new byte[bx*by2*16];
        RunBlockRows(by2, bx, delegate(int by, byte[] blk)
        {
            int off = by * bx * 16;
            for (int bxx = 0; bxx < bx; bxx++)
            { Fill4x4(rgba, w, h, bxx, by, blk); EncBC4Chan(blk, 0, out2, off); EncBC4Chan(blk, 1, out2, off+8); off += 16; }
        });
        return out2;
    }

    private static void EncBC4Chan(byte[] blk, int ch, byte[] out2, int off)
    {
        byte vMin=255,vMax=0;
        for(int i=0;i<16;i++){byte v=blk[i*4+ch];if(v<vMin)vMin=v;if(v>vMax)vMax=v;}
        out2[off]=vMax; out2[off+1]=vMin;
        byte[] vals=new byte[8]; vals[0]=vMax; vals[1]=vMin;
        if(vMax>vMin) for(int i=2;i<8;i++) vals[i]=(byte)(((8-i)*vMax+(i-1)*vMin)/7);
        else { for(int i=2;i<6;i++) vals[i]=(byte)(((6-i)*vMax+(i-1)*vMin)/5); vals[6]=0; vals[7]=255; }
        ulong bits=0;
        for(int i=0;i<16;i++){byte v=blk[i*4+ch];int best=0,bestD=int.MaxValue;
            for(int k=0;k<8;k++){int d=Math.Abs(v-vals[k]);if(d<bestD){bestD=d;best=k;}}
            bits|=((ulong)best<<(i*3));}
        for(int i=0;i<6;i++) out2[off+2+i]=(byte)((bits>>(i*8))&0xFF);
    }

    private static byte[] Extract4x4(byte[] rgba, int w, int h, int bx, int by, bool clamp)
    {
        byte[] blk=new byte[64];
        for(int py=0;py<4;py++) for(int px=0;px<4;px++)
        {
            int sx=bx*4+px, sy=by*4+py;
            if(sx>=w)sx=w-1; if(sy>=h)sy=h-1;
            if(sx<0)sx=0; if(sy<0)sy=0;
            int si=(sy*w+sx)*4, di=(py*4+px)*4;
            if(si+3<rgba.Length){blk[di]=rgba[si];blk[di+1]=rgba[si+1];blk[di+2]=rgba[si+2];blk[di+3]=rgba[si+3];}
            else blk[di+3]=255;
        }
        return blk;
    }

    public static byte[] CompressRgba(byte[] rgba, int w, int h, DdsFmt fmt)
    {
        if (fmt==DdsFmt.Bc1) return CompressBC1(rgba,w,h);
        if (fmt==DdsFmt.Bc2) return CompressBC2(rgba,w,h);
        if (fmt==DdsFmt.Bc3) return CompressBC3(rgba,w,h);
        if (fmt==DdsFmt.Bc4) return CompressBC4Single(rgba,w,h);
        if (fmt==DdsFmt.Bc5) return CompressBC5(rgba,w,h);
        if (fmt==DdsFmt.Bc7) throw new NotSupportedException("BC7 encoding is unavailable; preserve the original texture."); // re-encode BC7 as BC3 (16 bytes/block)
        byte[] copy=new byte[rgba.Length]; Buffer.BlockCopy(rgba,0,copy,0,rgba.Length); return copy;
    }

    // BC4 compress: single-channel (R→red channel from RGBA), 8 bytes per block
    public static byte[] CompressBC4Single(byte[] rgba, int w, int h)
    {
        int bx=Math.Max(1,(w+3)/4), by2=Math.Max(1,(h+3)/4);
        byte[] out2=new byte[bx*by2*8];
        RunBlockRows(by2, bx, delegate(int by, byte[] blk)
        {
            int off = by * bx * 8;
            for (int bxx = 0; bxx < bx; bxx++)
            { Fill4x4(rgba, w, h, bxx, by, blk); EncBC4Chan(blk, 0, out2, off); off += 8; }
        });
        return out2;
    }

    // ── MIP CHAIN ─────────────────────────────────────────────────────────────
    internal static bool CheckLegacyLayout(int w, int h, DdsFmt fmt, int levels, int length, out ushort stride)
    {
        stride = 0;
        if (w < 1 || h < 1 || levels < 1 || levels > 16) return false;
        int bytes = MipByteSize(w,h,fmt);
        if (bytes % h != 0 || bytes / h < 1 || bytes / h > ushort.MaxValue) return false;
        int row = bytes / h;
        long total = 0;
        for (int i=0; i<levels; i++)
        {
            if (MipByteSize(w,h,fmt) != bytes) return false;
            total += bytes;
            bytes /= 4; w = Math.Max(1,w/2); h = Math.Max(1,h/2);
        }
        if (total != length) return false;
        stride = (ushort)row;
        return true;
    }
    public static byte[] BuildMipData(byte[] rgba, int w, int h, DdsFmt fmt, out int mipCount)
    {
        var chunks=new List<byte[]>();
        byte[] cur=rgba; int cw=w,ch=h; mipCount=0;
        while(true)
        {
            chunks.Add(CompressRgba(cur,cw,ch,fmt)); mipCount++;
            if(cw<=4||ch<=4) break;
            int nw=Math.Max(4,cw/2), nh=Math.Max(4,ch/2);
            cur=BilinearResize(cur,cw,ch,nw,nh); cw=nw; ch=nh;
        }
        int total=0; foreach(var c in chunks) total+=c.Length;
        byte[] result=new byte[total]; int off=0;
        foreach(var c in chunks){Buffer.BlockCopy(c,0,result,off,c.Length);off+=c.Length;}
        return result;
    }

    // ── DDS HEADER BUILD ──────────────────────────────────────────────────────
    public static byte[] BuildDdsFile(byte[] mipData, int w, int h, int mipCount, DdsFmt fmt)
    {
        byte[] hdr=new byte[128];
        hdr[0]=(byte)'D';hdr[1]=(byte)'D';hdr[2]=(byte)'S';hdr[3]=(byte)' ';
        BitConverter.GetBytes(124).CopyTo(hdr,4);
        BitConverter.GetBytes(0x00021007).CopyTo(hdr,8);
        BitConverter.GetBytes(h).CopyTo(hdr,12);
        BitConverter.GetBytes(w).CopyTo(hdr,16);
        int blockSize=(fmt==DdsFmt.Bc1 || fmt==DdsFmt.Bc4)?8:16;
        int linearSize=fmt==DdsFmt.Rgba8?w*h*4:Math.Max(1,(w+3)/4)*Math.Max(1,(h+3)/4)*blockSize;
        BitConverter.GetBytes(linearSize).CopyTo(hdr,20);
        BitConverter.GetBytes(1).CopyTo(hdr,24);
        BitConverter.GetBytes(mipCount).CopyTo(hdr,28);
        BitConverter.GetBytes(32).CopyTo(hdr,76);
        if(fmt==DdsFmt.Rgba8)
        {
            BitConverter.GetBytes(0x41).CopyTo(hdr,80);
            BitConverter.GetBytes(32).CopyTo(hdr,88);
            BitConverter.GetBytes(0x00FF0000u).CopyTo(hdr,92);
            BitConverter.GetBytes(0x0000FF00u).CopyTo(hdr,96);
            BitConverter.GetBytes(0x000000FFu).CopyTo(hdr,100);
            BitConverter.GetBytes(0xFF000000u).CopyTo(hdr,104);
        }
        else
        {
            BitConverter.GetBytes(4).CopyTo(hdr,80);
            int fourcc=fmt==DdsFmt.Bc1?0x31545844:fmt==DdsFmt.Bc2?0x33545844:fmt==DdsFmt.Bc3?0x35545844:0x32495441;
            BitConverter.GetBytes(fourcc).CopyTo(hdr,84);
        }
        BitConverter.GetBytes(0x401008).CopyTo(hdr,108);
        byte[] result=new byte[128+mipData.Length];
        Buffer.BlockCopy(hdr,0,result,0,128);
        Buffer.BlockCopy(mipData,0,result,128,mipData.Length);
        return result;
    }

    // ── MAIN PIPELINE ─────────────────────────────────────────────────────────
    public static byte[] ShrinkDds(byte[] input, int targetW, int targetH, bool grayscale)
    {
        DdsHeader hdr = ParseHeader(input);
        if (hdr.Format == DdsFmt.Unknown || hdr.Width <= 0 || hdr.Height <= 0) return null;
        byte[] rgba = DecompressToRgba(input, hdr);
        if (grayscale) ApplyGreyscale(rgba, hdr.Width, hdr.Height);
        int tw = Math.Max(4, targetW), th = Math.Max(4, targetH);
        byte[] resized = BilinearResize(rgba, hdr.Width, hdr.Height, tw, th);
        int mipCount;
        byte[] mipData = BuildMipData(resized, tw, th, hdr.Format, out mipCount);
        return BuildDdsFile(mipData, tw, th, mipCount, hdr.Format);
    }
} // end DdsEngine

// ─────────────────────────────────────────────────────────────────────────────
//  PUBLIC API
// ─────────────────────────────────────────────────────────────────────────────
public static class WakaShrinker
{
    public static ProcessingStats Run(ProcessingOptions options, Action<string> log)
    {
        if (options == null) throw new ArgumentNullException("options");
        var proc = new GtaProcessor(options,
            log != null ? (m, l) => log(m) : (Action<string, LogLevel>)null);
        return proc.Run();
    }

    public static ProcessingOptions CreateDefaultOptions()
    {
        return new ProcessingOptions
        {
            CompressionFactor = 8, MinTextureSize = 4,
            ClothingCompressionFactor = 8, PedsCompressionFactor = 8,
            SkipWeapons = true,
            Cancel = System.Threading.CancellationToken.None
        };
    }
}
