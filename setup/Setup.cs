using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Seek Browser Setup")]
[assembly: AssemblyProduct("Seek Browser")]
[assembly: AssemblyDescription("Installs Seek Browser for you, with anything of Microsoft's it needs")]
[assembly: AssemblyVersion("1.0.5.0")]
[assembly: AssemblyFileVersion("1.0.5.0")]

/// Puts Seek in place for the person running it: no administrator, nothing outside their own folders.
/// What Seek stands on, .NET Framework 4.8 and the WebView2 Runtime, comes from Microsoft if it is missing.
///   /S silent   /open open Seek afterwards   /nodesktop no icon on the desktop   /D=folder somewhere else
///   /uninstall  /wipe with it, what Seek kept   /check fetch and verify Microsoft's two, run neither
static class Setup
{
    const string Full = "Seek Browser", Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SeekBrowser", Home = "https://github.com/skibididomdomye123-ui/seek-browser";
    const string NetUrl = "https://go.microsoft.com/fwlink/?LinkId=2085155", ViewUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";
    static readonly bool vi = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "vi";
    static string T(string en, string viet) { return vi ? viet : en; }
    static string folder; static bool silent, wipe;

    [STAThread]
    static int Main(string[] args)
    {
        Func<string, bool> has = a => args.Any(x => string.Equals(x, a, StringComparison.OrdinalIgnoreCase));
        silent = has("/S"); wipe = has("/wipe");
        var to = args.FirstOrDefault(a => a.StartsWith("/D=", StringComparison.OrdinalIgnoreCase));
        folder = Path.GetFullPath(to != null ? to.Substring(3).Trim('"') : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Full));
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2, for the older .NET this may be running on
        Application.EnableVisualStyles();
        try
        {
            if (has("/check"))
            {
                foreach (var u in new[] { NetUrl, ViewUrl }) Console.WriteLine("signed by Microsoft: " + new FileInfo(Fetch(u, null)).Length + " bytes");
                Console.WriteLine("net48 " + HasNet + ", webview2 " + HasView);
                return 0;
            }
            if (has("/uninstall")) return Uninstall();
            if (!Environment.Is64BitOperatingSystem || Environment.OSVersion.Version.Major < 10 && !Ten) throw new Exception(T("Seek needs 64-bit Windows 10 or 11.", "Seek cần Windows 10 hoặc 11 bản 64-bit."));
            if (silent) { Install((a, b) => { }, !has("/nodesktop")); if (has("/open")) Open(); return 0; }
            Application.Run(new Face());
            return Face.Done ? 0 : 2;
        }
        catch (Exception x)
        {
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "SeekBrowser-setup.log"), DateTime.Now.ToString("s") + " " + x + "\r\n"); } catch (Exception) { }
            if (!silent) MessageBox.Show(x.Message, Full, MessageBoxButtons.OK, MessageBoxIcon.Warning); else Console.Error.WriteLine(x.Message);
            return 1;
        }
    }

    // Without a manifest entry old .NET reports Windows 8; the registry does not.
    static bool Ten { get { return Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentMajorVersionNumber", null) is int; } }

    // ---- What Seek stands on

    public static bool HasNet { get { return (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release", 0) as int? ?? 0) >= 528040; } }
    public static bool HasView
    {
        get
        {
            const string id = @"Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
            return new[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\" + id, @"HKEY_LOCAL_MACHINE\SOFTWARE\" + id, @"HKEY_CURRENT_USER\SOFTWARE\" + id }
                .Select(k => Registry.GetValue(k, "pv", null) as string).Any(v => !string.IsNullOrEmpty(v) && v != "0.0.0.0");
        }
    }

    static string Fetch(string url, Action<int> moved)
    {
        var dir = Path.Combine(Path.GetTempPath(), "SeekBrowser-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "microsoft.exe");
        var r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "Seek-Browser-Setup"; r.Timeout = r.ReadWriteTimeout = 30000;
        try
        {
            using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) using (var f = File.Create(file))
            {
                var part = new byte[65536]; int n; long got = 0;
                while ((n = s.Read(part, 0, part.Length)) > 0) { f.Write(part, 0, n); got += n; if (moved != null && a.ContentLength > 0) moved((int)(got * 100 / a.ContentLength)); }
            }
        }
        catch (WebException x) { throw new Exception(T("Microsoft couldn't be reached. Check your connection and try again.", "Không kết nối được tới Microsoft. Hãy kiểm tra mạng rồi thử lại.") + "\n\n" + x.Message); }
        if (!Genuine(file)) { File.Delete(file); throw new Exception(T("What came down isn't signed by Microsoft, so it was not opened.", "Tệp tải về không có chữ ký của Microsoft nên đã không được mở.")); }
        return file;
    }

    static void Need(string url, string args, bool admin, Func<bool> there, string name, Action<string, int> say)
    {
        say(T("Getting ", "Đang tải ") + name + "…", -1);
        var file = Fetch(url, p => say(T("Getting ", "Đang tải ") + name + "…", p));
        say(T("Installing ", "Đang cài ") + name + T("… this can take a few minutes", "… có thể mất vài phút"), -1);
        var p0 = new ProcessStartInfo(file, args) { UseShellExecute = true }; if (admin) p0.Verb = "runas";
        int code;
        try { using (var p = Process.Start(p0)) { p.WaitForExit(); code = p.ExitCode; } }
        catch (System.ComponentModel.Win32Exception) { throw new Exception(name + T(" wasn't allowed to install, and Seek can't run without it.", " chưa được phép cài, mà Seek không chạy được nếu thiếu nó.")); }
        try { Directory.Delete(Path.GetDirectoryName(file), true); } catch (Exception) { }
        if (!there() && code != 3010 && code != 1641) throw new Exception(name + T(" didn't install (code ", " cài không được (mã ") + code + ").");
    }

    // ---- In and out

    static IEnumerable<string> Parts { get { return Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith("app/")).Select(n => n.Substring(4)); } }

    /// What earlier setups left in the temporary folder. One still at work holds its file, and is passed over.
    static void Tidy()
    {
        var mine = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "SeekBrowser-*"))
            if (!string.Equals(d, mine, StringComparison.OrdinalIgnoreCase))
                try { foreach (var n in new[] { "Setup.exe", "Uninstall.exe", "microsoft.exe" }) File.Delete(Path.Combine(d, n)); Directory.Delete(d); } catch (Exception) { }
    }

    public static void Install(Action<string, int> say, bool desktop)
    {
        Tidy();
        if (!HasNet) Need(NetUrl, "/passive /norestart", true, () => HasNet, ".NET Framework 4.8", say);
        if (!HasView) Need(ViewUrl, "/silent /install", false, () => HasView, "WebView2 Runtime", say);
        say(T("Putting Seek in place…", "Đang chép Seek vào máy…"), -1);
        Directory.CreateDirectory(folder);
        Leave();
        foreach (var n in Parts)
        {
            var to = Path.Combine(folder, n);
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app/" + n)) using (var f = File.Create(to)) s.CopyTo(f);
        }
        var self = Assembly.GetExecutingAssembly().Location; var un = Path.Combine(folder, "Uninstall.exe");
        if (!string.Equals(self, un, StringComparison.OrdinalIgnoreCase)) File.Copy(self, un, true);
        var exe = Path.Combine(folder, "Seek.exe");
        Link(Menu, exe);
        if (desktop) Link(Desk, exe); // an update leaves the desktop as it finds it
        using (var k = Registry.CurrentUser.CreateSubKey(Key))
        {
            k.SetValue("DisplayName", Full); k.SetValue("DisplayVersion", FileVersionInfo.GetVersionInfo(exe).ProductVersion); k.SetValue("Publisher", "skibididomdomye123-ui");
            k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", folder); k.SetValue("URLInfoAbout", Home);
            k.SetValue("UninstallString", "\"" + un + "\" /uninstall /D=\"" + folder + "\""); k.SetValue("QuietUninstallString", "\"" + un + "\" /uninstall /S /D=\"" + folder + "\"");
            k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
            k.SetValue("EstimatedSize", (int)(new DirectoryInfo(folder).GetFiles().Sum(f => f.Length) / 1024));
        }
        Run(exe, "--register");
    }

    /// Asks a running Seek to close, with its tabs kept, and waits until it has.
    static void Leave()
    {
        var exe = Path.Combine(folder, "Seek.exe");
        if (!File.Exists(exe)) return;
        for (var i = 0; i < 60 && Running(exe); i++) { if (i == 0) Run(exe, "--quit"); Thread.Sleep(250); }
        if (Running(exe)) throw new Exception(T("Seek is still open. Close it and try again.", "Seek vẫn đang mở. Hãy đóng nó rồi thử lại."));
        // Its file can be held a moment longer than it runs.
        for (var i = 0; i < 20; i++) try { using (File.Open(exe, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return; } catch (IOException) { Thread.Sleep(250); }
    }
    static bool Running(string exe)
    {
        return Process.GetProcessesByName("Seek").Any(p => { try { return string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; } });
    }
    static void Run(string exe, string arg) { using (var p = Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = false })) p.WaitForExit(15000); }
    public static void Open() { Process.Start(new ProcessStartInfo(Path.Combine(folder, "Seek.exe")) { UseShellExecute = false, WorkingDirectory = folder }); }

    static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Full + ".lnk"); } }
    static string Desk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Full + ".lnk"); } }
    static void Link(string at, string exe)
    {
        var t = Type.GetTypeFromProgID("WScript.Shell"); var shell = Activator.CreateInstance(t);
        var l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { at });
        Action<string, string> put = (n, v) => l.GetType().InvokeMember(n, BindingFlags.SetProperty, null, l, new object[] { v });
        put("TargetPath", exe); put("WorkingDirectory", Path.GetDirectoryName(exe)); put("Description", "A small, quiet web browser");
        l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
    }

    static string Target(string at)
    {
        var t = Type.GetTypeFromProgID("WScript.Shell");
        var l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, Activator.CreateInstance(t), new object[] { at });
        return l.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, l, null) as string;
    }

    static int Uninstall()
    {
        var self = Assembly.GetExecutingAssembly().Location;
        if (string.Equals(Path.GetDirectoryName(self), folder, StringComparison.OrdinalIgnoreCase))
        {
            // A program can't take its own file away: a copy does the work.
            if (!silent)
            {
                var ask = MessageBox.Show(T("Remove Seek Browser?\n\nYour bookmarks, history and sign-ins stay, in case you come back.", "Gỡ Seek Browser?\n\nDấu trang, lịch sử và đăng nhập vẫn được giữ lại, phòng khi bạn quay lại."), Full, MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
                if (ask != DialogResult.OK) return 2;
            }
            var dir = Path.Combine(Path.GetTempPath(), "SeekBrowser-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            var copy = Path.Combine(dir, "Uninstall.exe"); File.Copy(self, copy);
            Process.Start(new ProcessStartInfo(copy, "/uninstall" + (silent ? " /S" : "") + (wipe ? " /wipe" : "") + " \"/D=" + folder + "\"") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
            return 0;
        }
        var exe = Path.Combine(folder, "Seek.exe");
        Leave();
        if (File.Exists(exe)) Run(exe, "--unregister");
        foreach (var n in Parts.Concat(new[] { "Uninstall.exe" }))
            for (var i = 0; i < 20; i++) try { File.Delete(Path.Combine(folder, n)); break; } catch (Exception) { Thread.Sleep(250); }
        try { Directory.Delete(folder); } catch (Exception) { } // only if nothing of yours is in it
        foreach (var l in new[] { Menu, Desk }) try { if (File.Exists(l) && string.Equals(Target(l), exe, StringComparison.OrdinalIgnoreCase)) File.Delete(l); } catch (Exception) { } // another copy of Seek keeps its own
        Registry.CurrentUser.DeleteSubKeyTree(Key, false);
        if (wipe) try { Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Full), true); } catch (Exception) { }
        if (!silent) MessageBox.Show(T("Seek Browser is removed.", "Đã gỡ Seek Browser."), Full);
        return 0;
    }

    // ---- Whether a file is Microsoft's

    static bool Genuine(string file)
    {
        var info = new WINTRUST_FILE_INFO { cb = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)), path = file };
        var at = Marshal.AllocHGlobal(Marshal.SizeOf(info)); Marshal.StructureToPtr(info, at, false);
        try
        {
            var d = new WINTRUST_DATA { cb = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)), ui = 2, revocation = 0, choice = 1, file = at, flags = 0x1000 };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            if (WinVerifyTrust((IntPtr)(-1), ref action, ref d) != 0) return false;
        }
        finally { Marshal.DestroyStructure(at, typeof(WINTRUST_FILE_INFO)); Marshal.FreeHGlobal(at); }
        var who = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
        return who.GetNameInfo(X509NameType.SimpleName, false) == "Microsoft Corporation";
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WINTRUST_FILE_INFO { public uint cb; public string path; public IntPtr h, subject; }
    [StructLayout(LayoutKind.Sequential)] struct WINTRUST_DATA { public uint cb; public IntPtr a, b; public uint ui, revocation, choice; public IntPtr file; public uint state; public IntPtr h, url; public uint flags, context; public IntPtr settings; }
    [DllImport("wintrust.dll")] static extern int WinVerifyTrust(IntPtr w, ref Guid action, ref WINTRUST_DATA d);

    // ---- What you see

    class Face : Form
    {
        public static bool Done;
        readonly Label line = new Label(); readonly Button go = new Button(); readonly CheckBox icon = new CheckBox(); readonly ProgressBar bar = new ProgressBar();
        bool busy;
        public Face()
        {
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96); Font = new Font("Segoe UI", 9.5f);
            Text = Full; ClientSize = new Size(440, 236); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.White;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            var mark = new PictureBox { Location = new Point(28, 28), Size = new Size(48, 48), SizeMode = PictureBoxSizeMode.Zoom }; if (Icon != null) mark.Image = new Icon(Icon, 48, 48).ToBitmap();
            var name = new Label { Text = Full, Font = new Font("Segoe UI Semibold", 15f), Location = new Point(87, 22), AutoSize = true };
            var what = new Label { Text = T("A small, quiet web browser. Version 1.04", "Trình duyệt web nhỏ, yên tĩnh. Bản 1.04"), ForeColor = Color.DimGray, Location = new Point(90, 56), AutoSize = true };
            line.SetBounds(28, 98, 384, 44);
            var miss = new[] { HasNet ? null : ".NET Framework 4.8", HasView ? null : "WebView2 Runtime" }.Where(x => x != null).ToArray();
            line.Text = miss.Length == 0 ? T("This PC has everything Seek needs.", "Máy này đã có đủ những thứ Seek cần.") : T("This PC is missing ", "Máy này còn thiếu ") + string.Join(T(" and ", " và "), miss) + T(". It will be fetched from Microsoft.", ". Bộ cài sẽ tải từ Microsoft.");
            bar.SetBounds(28, 148, 384, 6); bar.Visible = false;
            icon.Text = T("Put an icon on the desktop", "Tạo biểu tượng trên màn hình"); icon.Checked = true; icon.Location = new Point(28, 190); icon.AutoSize = true;
            go.Text = T("Install", "Cài đặt"); go.SetBounds(302, 182, 110, 34); go.Click += Go; AcceptButton = go;
            Controls.AddRange(new Control[] { mark, what, name, line, bar, icon, go }); what.BringToFront();
            FormClosing += (s, e) => { if (busy) e.Cancel = true; };
        }
        void Go(object sender, EventArgs e)
        {
            if (Done) { Open(); Close(); return; }
            busy = true; go.Enabled = icon.Enabled = false; bar.Visible = true; var desktop = icon.Checked;
            Action<Action> here = a => BeginInvoke(a);
            var t = new Thread(() =>
            {
                Exception bad = null;
                try { Install((text, p) => here(() => { line.Text = text; bar.Style = p < 0 ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous; if (p >= 0) bar.Value = Math.Min(100, p); }), desktop); }
                catch (Exception x) { bad = x; }
                here(() =>
                {
                    busy = false; go.Enabled = true; bar.Visible = false;
                    if (bad != null) { line.Text = bad.Message; icon.Enabled = true; go.Text = T("Try again", "Thử lại"); return; }
                    Done = true; icon.Visible = false; line.Text = T("Seek is ready.", "Seek đã sẵn sàng."); go.Text = T("Open Seek", "Mở Seek");
                });
            });
            t.SetApartmentState(ApartmentState.STA); t.Start();
        }
    }
}
