// Lumen.exe: one self-contained file with automatic updates.
// - The app (HTML, service worker, icons) is embedded, so it works on its own.
// - On launch it serves the app on http://127.0.0.1:43117/ (this PC only) and opens it in
//   its own Edge app window. It quits by itself after a few idle minutes.
// - Updates: if UpdateBase is set (see Config.cs, written by build.ps1), it checks the online
//   version.json at launch and every 30 minutes. Newer files are downloaded, checked against
//   their SHA-256, and stored in %LOCALAPPDATA%\Lumen\app. The page notices and offers a reload.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

[assembly: AssemblyTitle("Lumen")]
[assembly: AssemblyDescription("Lumen music player")]
[assembly: AssemblyProduct("Lumen")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

static partial class Program
{
    const int Port = 43117;
    const int IdleMinutes = 5;
    static readonly string Url = "http://127.0.0.1:" + Port + "/";
    static readonly string AppDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lumen", "app");
    static long lastTicks = DateTime.UtcNow.Ticks;
    static readonly object diskLock = new object();

    static readonly Dictionary<string, string> Types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { ".html", "text/html; charset=utf-8" }, { ".js", "text/javascript; charset=utf-8" },
        { ".json", "application/json" }, { ".webmanifest", "application/manifest+json" },
        { ".png", "image/png" }, { ".ico", "image/x-icon" }
    };

    [STAThread]
    static void Main()
    {
        var listener = new TcpListener(IPAddress.Loopback, Port);
        bool serving = true;
        try { listener.Start(); } catch { serving = false; }   // another Lumen.exe is already serving

        AddStartMenuShortcut();
        OpenWindow();
        if (!serving) return;

        new Thread(UpdateLoop) { IsBackground = true }.Start();

        while (true)
        {
            if (!listener.Pending())
            {
                if (TimeSpan.FromTicks(DateTime.UtcNow.Ticks - Interlocked.Read(ref lastTicks)).TotalMinutes >= IdleMinutes) break;
                Thread.Sleep(100);
                continue;
            }
            TcpClient client = listener.AcceptTcpClient();
            Interlocked.Exchange(ref lastTicks, DateTime.UtcNow.Ticks);
            ThreadPool.QueueUserWorkItem(_ => Handle(client));
        }
        listener.Stop();
    }

    static void OpenWindow()
    {
        try { Process.Start(new ProcessStartInfo("msedge", "--app=" + Url) { UseShellExecute = true }); }
        catch { try { Process.Start(new ProcessStartInfo(Url) { UseShellExecute = true }); } catch { } }
    }

    static void Handle(TcpClient client)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = 3000;
                NetworkStream s = client.GetStream();
                var reader = new StreamReader(s, Encoding.ASCII);
                string line = reader.ReadLine() ?? "";
                string h;
                while (!string.IsNullOrEmpty(h = reader.ReadLine())) { }

                string[] parts = line.Split(' ');
                string path = parts.Length > 1 ? parts[1] : "/";
                int q = path.IndexOf('?');
                if (q >= 0) path = path.Substring(0, q);
                if (path == "/") path = "/index.html";
                string name = Uri.UnescapeDataString(path.TrimStart('/'));

                byte[] body = Resource(name);
                string status = "200 OK", type;
                if (body == null)
                {
                    body = Encoding.UTF8.GetBytes("Not found");
                    status = "404 Not Found"; type = "text/plain";
                }
                else if (!Types.TryGetValue(Path.GetExtension(name), out type)) type = "application/octet-stream";

                byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type +
                    "\r\nContent-Length: " + body.Length + "\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n");
                s.Write(head, 0, head.Length);
                s.Write(body, 0, body.Length);
            }
            catch { }
        }
    }

    static bool SafeName(string name) { return Regex.IsMatch(name, @"^[A-Za-z0-9._-]+$") && !name.Contains(".."); }

    // newest copy wins: a downloaded update if it is newer than the embedded app, else the embedded one
    static byte[] Resource(string name)
    {
        if (!SafeName(name)) return null;
        lock (diskLock)
        {
            if (DiskVersion() > EmbeddedVersion())
            {
                string p = Path.Combine(AppDir, name);
                if (File.Exists(p)) return File.ReadAllBytes(p);
            }
        }
        return Embedded(name);
    }

    static byte[] Embedded(string name)
    {
        using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("app." + name))
        {
            if (st == null) return null;
            var ms = new MemoryStream();
            st.CopyTo(ms);
            return ms.ToArray();
        }
    }

    static int ReadVersion(byte[] json)
    {
        if (json == null) return 0;
        Match m = Regex.Match(Encoding.UTF8.GetString(json), "\"version\"\\s*:\\s*(\\d+)");
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }
    static int embeddedVersion = -1;
    static int EmbeddedVersion() { if (embeddedVersion < 0) embeddedVersion = ReadVersion(Embedded("version.json")); return embeddedVersion; }
    static int DiskVersion()
    {
        try { string v = Path.Combine(AppDir, "version.json"); return File.Exists(v) ? ReadVersion(File.ReadAllBytes(v)) : 0; }
        catch { return 0; }
    }

    /* ---------------- updates ---------------- */
    static void UpdateLoop()
    {
        // https only (plus this PC's loopback, used for testing)
        if (string.IsNullOrEmpty(UpdateBase) || !(UpdateBase.StartsWith("https://") || UpdateBase.StartsWith("http://127.0.0.1:"))) return;
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
        while (true)
        {
            try { CheckForUpdate(); } catch { }
            Thread.Sleep(TimeSpan.FromMinutes(30));
        }
    }

    static void CheckForUpdate()
    {
        byte[] manifest = Download(UpdateBase + "version.json?t=" + DateTime.UtcNow.Ticks);
        int remote = ReadVersion(manifest);
        if (remote <= Math.Max(EmbeddedVersion(), DiskVersion())) return;

        string json = Encoding.UTF8.GetString(manifest);
        string tmp = AppDir + ".new";
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        Directory.CreateDirectory(tmp);
        int count = 0;
        foreach (Match f in Regex.Matches(json, "\"([A-Za-z0-9._-]+)\"\\s*:\\s*\"([0-9a-f]{64})\""))
        {
            string name = f.Groups[1].Value;
            if (!SafeName(name) || name == "version.json") continue;
            byte[] data = Download(UpdateBase + name + "?v=" + remote);
            if (Sha256(data) != f.Groups[2].Value) throw new Exception("checksum mismatch: " + name);   // never install a corrupt or tampered file
            File.WriteAllBytes(Path.Combine(tmp, name), data);
            count++;
        }
        if (count == 0 || !File.Exists(Path.Combine(tmp, "index.html"))) throw new Exception("incomplete update");
        File.WriteAllBytes(Path.Combine(tmp, "version.json"), manifest);
        lock (diskLock)
        {
            if (Directory.Exists(AppDir)) Directory.Delete(AppDir, true);
            Directory.Move(tmp, AppDir);
        }
    }

    static byte[] Download(string url)
    {
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.UserAgent = "Lumen-updater";
        req.Timeout = 20000;
        req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using (var resp = (HttpWebResponse)req.GetResponse())
        using (var st = resp.GetResponseStream())
        {
            var ms = new MemoryStream();
            st.CopyTo(ms);
            return ms.ToArray();
        }
    }

    static string Sha256(byte[] data)
    {
        using (var sha = SHA256.Create())
        {
            var sb = new StringBuilder();
            foreach (byte b in sha.ComputeHash(data)) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    // Start menu entry pointing at this exe (refreshed if the exe was moved)
    static void AddStartMenuShortcut()
    {
        try
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Lumen.lnk");
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
            Type st = sc.GetType();
            string current = (string)st.InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null);
            if (File.Exists(lnk) && string.Equals(current, exe, StringComparison.OrdinalIgnoreCase)) return;
            st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { exe });
            st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(exe) });
            st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { exe + ",0" });
            st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Lumen music player" });
            st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }
        catch { }
    }
}
