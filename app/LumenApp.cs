// Lumen.exe: Lumen in its own native window (no browser around it).
// It draws the web app with WebView2, the engine Windows apps such as Teams use, and loads it from
// https://bigwern35-ai.github.io/lumen/ so it is always the newest version (it also works offline once opened).
// Deliberately simple: no installer, no downloads of its own, no background services, no shortcuts it makes itself.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("Lumen")]
[assembly: AssemblyDescription("Lumen music player")]
[assembly: AssemblyProduct("Lumen")]
[assembly: AssemblyCompany("Lumen")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

static class LumenApp
{
    public const string Home = "https://bigwern35-ai.github.io/lumen/";

    // Microsoft's WebView2 files travel inside Lumen.exe so it is one file. The two .NET parts load
    // straight from memory; the small native loader (Microsoft-signed) is copied once to %LOCALAPPDATA%\Lumen\runtime.
    [STAThread]
    static void Main()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            byte[] b = Res(name + ".dll");
            return b == null ? null : Assembly.Load(b);
        };
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lumen", "runtime");
            string dll = Path.Combine(dir, "WebView2Loader.dll");
            byte[] loader = Res("WebView2Loader.dll");
            if (!File.Exists(dll) || new FileInfo(dll).Length != loader.Length) { Directory.CreateDirectory(dir); File.WriteAllBytes(dll, loader); }
            LoaderDir = dir;
        }
        catch { }
        Run();
    }
    public static string LoaderDir;

    static byte[] Res(string name)
    {
        using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("lib." + name))
        {
            if (st == null) return null;
            var ms = new MemoryStream(); st.CopyTo(ms); return ms.ToArray();
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run()
    {
        // one Lumen at a time: a second start just brings the first one forward
        bool first;
        using (var mutex = new System.Threading.Mutex(true, "Lumen.SingleInstance", out first))
        {
            if (!first) { NativeMethods.FocusExisting(); return; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}

class MainForm : Form
{
    readonly WebView2 web = new WebView2();
    readonly string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lumen");
    string BoundsFile { get { return Path.Combine(dataDir, "window.txt"); } }

    public MainForm()
    {
        Text = "Lumen";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Color.FromArgb(9, 8, 15);
        MinimumSize = new Size(420, 360);
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1180, 760);
        RestoreBounds_();
        web.Dock = DockStyle.Fill;
        web.DefaultBackgroundColor = BackColor;
        Controls.Add(web);
        Load += async (s, e) => await StartWeb();
        FormClosing += (s, e) => SaveBounds();
    }

    async Task StartWeb()
    {
        try
        {
            Directory.CreateDirectory(dataDir);
            if (LumenApp.LoaderDir != null) CoreWebView2Environment.SetLoaderDllFolderPath(LumenApp.LoaderDir);
            // songs and the equalizer may start without a click first (media keys, autoplay of the next song)
            var opts = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(dataDir, "WebView2"), opts);
            await web.EnsureCoreWebView2Async(env);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            if (MessageBox.Show("Lumen needs the Microsoft Edge WebView2 Runtime, which is built into Windows 11 and most Windows 10 PCs.\n\nOpen Microsoft's download page?",
                "Lumen", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                OpenExternal("https://developer.microsoft.com/microsoft-edge/webview2/");
            Close(); return;
        }

        var core = web.CoreWebView2;
        var st = core.Settings;
        st.AreDevToolsEnabled = false;
        st.IsStatusBarEnabled = false;
        st.IsZoomControlEnabled = false;
        st.AreBrowserAcceleratorKeysEnabled = false;      // no browser shortcuts (Ctrl+F, Ctrl+P, F5 ...): Lumen has its own
        st.IsPasswordAutosaveEnabled = false;
        st.IsGeneralAutofillEnabled = false;
        core.DocumentTitleChanged += (s, e) => { Text = string.IsNullOrEmpty(core.DocumentTitle) ? "Lumen" : core.DocumentTitle; };

        // links that open a new window (Spotify dashboard, help pages) go to the normal browser
        core.NewWindowRequested += (s, e) => { e.Handled = true; OpenExternal(e.Uri); };
        // Lumen and Spotify sign-in stay inside the window; any other site opens in the browser
        core.NavigationStarting += (s, e) =>
        {
            Uri u;
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out u)) return;
            bool inside = e.Uri.StartsWith(LumenApp.Home, StringComparison.OrdinalIgnoreCase)
                       || u.Host.Equals("accounts.spotify.com", StringComparison.OrdinalIgnoreCase)
                       || u.Host.Equals("challenge.spotify.com", StringComparison.OrdinalIgnoreCase)
                       || u.Host.EndsWith(".spotify.com", StringComparison.OrdinalIgnoreCase) && e.Uri.Contains("/login");
            if (!inside) { e.Cancel = true; OpenExternal(e.Uri); }
        };
        core.Navigate(LumenApp.Home);
        RegisterMediaKeys();
    }

    static void OpenExternal(string url)
    {
        if (url != null && (url.StartsWith("https://") || url.StartsWith("http://")))
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    /* ---- media keys work even when Lumen is in the background ---- */
    const int WM_HOTKEY = 0x0312;
    static readonly int[] Keys_ = { 0xB3, 0xB0, 0xB1, 0xB2 };   // play/pause, next, previous, stop
    void RegisterMediaKeys() { for (int i = 0; i < Keys_.Length; i++) NativeMethods.RegisterHotKey(Handle, i + 1, 0x4000 /* no repeat */, Keys_[i]); }
    protected override void OnFormClosed(FormClosedEventArgs e) { for (int i = 0; i < Keys_.Length; i++) NativeMethods.UnregisterHotKey(Handle, i + 1); base.OnFormClosed(e); }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && web.CoreWebView2 != null)
        {
            string js = null;
            switch ((int)m.WParam)
            {
                case 1: js = "mediaKey(isPaused() ? 'play' : 'pause')"; break;   // double-tap = next, triple = previous
                case 2: js = "next(true)"; break;
                case 3: js = "prev()"; break;
                case 4: js = "setPlaying(false)"; break;
            }
            if (js != null) web.CoreWebView2.ExecuteScriptAsync("try{" + js + "}catch(e){}");
            return;
        }
        if (m.Msg == NativeMethods.WM_SHOWME) { if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Activate(); return; }
        base.WndProc(ref m);
    }

    /* ---- remember window size and place ---- */
    void RestoreBounds_()
    {
        try
        {
            string[] p = File.ReadAllText(BoundsFile).Split(',');
            var r = new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
            if (Screen.AllScreens.Length > 0 && Array.Exists(Screen.AllScreens, sc => sc.WorkingArea.IntersectsWith(r)))
            { StartPosition = FormStartPosition.Manual; Bounds = r; }
            if (p.Length > 4 && p[4] == "max") WindowState = FormWindowState.Maximized;
        }
        catch { }
    }
    void SaveBounds()
    {
        try
        {
            var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            File.WriteAllText(BoundsFile, r.X + "," + r.Y + "," + r.Width + "," + r.Height + (WindowState == FormWindowState.Maximized ? ",max" : ""));
        }
        catch { }
    }
}

static class NativeMethods
{
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, int mods, int vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] static extern int RegisterWindowMessage(string msg);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr w, IntPtr l);
    public static readonly int WM_SHOWME = RegisterWindowMessage("Lumen.ShowMe");
    public static void FocusExisting() { PostMessage((IntPtr)0xffff /* broadcast */, WM_SHOWME, IntPtr.Zero, IntPtr.Zero); }
}
