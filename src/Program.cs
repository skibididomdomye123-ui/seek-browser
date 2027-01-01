using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: AssemblyTitle("Seek")]
[assembly: AssemblyProduct("Seek")]
[assembly: AssemblyDescription("A small, quiet web browser for Windows")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]
[assembly: AssemblyInformationalVersion("1.02")]

namespace Seek
{
    /// What the whole app shares: the engine, what is kept on disk, the open windows.
    static class App
    {
        public const string Name = "Seek";
        public static CoreWebView2Environment Env;
        public static Task Engine;
        public static Store Store;
        public static readonly List<Window> Windows = new List<Window>();
        public static string DataDir;
        public static bool Quitting, Ending;
        static readonly DateTime born = DateTime.UtcNow;
        static Mutex mutex;
        static SynchronizationContext ui;

        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // For the installer: how Windows is told of Seek, and told to forget it.
            if (args.Contains("--register")) { Defaults.Register(); return; }
            if (args.Contains("--unregister")) { Defaults.Unregister(); return; }
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            // Early versions kept everything in "Seek", a name other apps use too. Whoever began there stays there.
            var early = Path.Combine(local, "Seek");
            DataDir = Environment.GetEnvironmentVariable("SEEK_DATA")
                ?? (File.Exists(Path.Combine(early, "prefs.json")) && Directory.Exists(Path.Combine(early, "Engine")) ? early : Path.Combine(local, "Seek Browser"));
            DataDir = Path.GetFullPath(DataDir);
            Directory.CreateDirectory(DataDir);

            string id;
            using (var sha = SHA256.Create())
                id = "Seek-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(DataDir.ToLowerInvariant())), 0, 8).Replace("-", "");
            bool first;
            mutex = new Mutex(true, id, out first);
            // One Seek per data folder: a second start hands its address to the first.
            if (!first) { HandOver(id, args); return; }

            if (args.Contains("--quit")) return; // nothing is open

            Application.ThreadException += (s, e) => Log(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log(e.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (s, e) => { Log(e.Exception); e.SetObserved(); };

            Application.Idle += Started;
            pipe = id; arguments = args;
            Application.Run();
            GC.KeepAlive(mutex);
        }

        static string pipe; static string[] arguments;

        static async void Started(object sender, EventArgs e)
        {
            Application.Idle -= Started;
            ui = SynchronizationContext.Current;
            try
            {
                var options = new CoreWebView2EnvironmentOptions
                {
                    AreBrowserExtensionsEnabled = true,
                    // A page's scripts get 4 MB to put new things in before they tidy up, not 16 or 32 of which three are kept;
                    // and what a page loaded is kept on disk once nothing shows it, not in memory as well.
                    AdditionalBrowserArguments = "--js-flags=--max-semi-space-size=4" + (Chosen("\"lean\":(true)") != null ? ",--optimize-for-size" : "") + " --disable-features=MemoryCacheStrongReference " + Environment.GetEnvironmentVariable("SEEK_ENGINE_ARGS")
                };
                if (Chosen("\"language\":\"(vi|en)\"") != null) options.Language = Chosen("\"language\":\"(vi|en)\"");
                // The engine starts while the window is already being put up.
                Engine = Begin(options);
                Store = new Store(DataDir);
                Command.Rekey();
                SystemEvents.UserPreferenceChanged += (s, a) =>
                {
                    if (a.Category == UserPreferenceCategory.General) ui.Post(_ => Everyone(w => w.LookChanged()), null);
                };
                var old = Store.Session.windows.Where(w => w.tabs.Count > 0).ToList();
                if (old.Count == 0) old.Add(null);
                foreach (var w in old) new Window(w).Show();
                await Engine;
                foreach (var a in arguments) Open(a);
                Listen();
                Ease.Begin(); Meter.Begin();
            }
            catch (WebView2RuntimeNotFoundException)
            {
                if (MessageBox.Show(L.T("Seek uses the WebView2 engine that comes with Windows, and it isn't on this PC. Get it from Microsoft now? Open Seek again once it is in."), Name, MessageBoxButtons.YesNo) == DialogResult.Yes)
                    System.Diagnostics.Process.Start("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
                Application.Exit();
            }
            catch (Exception x)
            {
                Log(x);
                MessageBox.Show(L.T("Seek couldn't start.") + "\n\n" + x.Message, Name);
                Application.Exit();
            }
        }

        /// Chosen in Settings, and wanted before the rest of them is read: the engine takes it only as it starts.
        static string Chosen(string what) { try { var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(DataDir, "prefs.json")), what); return m.Success ? m.Groups[1].Value : null; } catch (IOException) { return null; } }

        static async Task Begin(CoreWebView2EnvironmentOptions options) { Env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(DataDir, "Engine"), options); }

        public static void Everyone(Action<Window> act) { foreach (var w in Windows.ToList()) act(w); }

        public static void Open(string arg)
        {
            if (arg == "--quit") { Application.Exit(); return; } // a newer version is about to take its place
            var window = Windows.LastOrDefault(w => w.ContainsFocus) ?? Windows.LastOrDefault();
            if (window == null) return;
            if (!string.IsNullOrWhiteSpace(arg))
            {
                var url = File.Exists(arg) ? new Uri(Path.GetFullPath(arg)).AbsoluteUri : Address.ToUrl(arg);
                if (url != null) window.OpenTab(url, true);
            }
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
        }

        static void HandOver(string id, string[] args)
        {
            try
            {
                using (var p = new NamedPipeClientStream(".", id, PipeDirection.Out))
                {
                    p.Connect(3000);
                    Native.AllowSetForegroundWindow(-1);
                    var bytes = Encoding.UTF8.GetBytes(string.Join("\n", args.Select(a => File.Exists(a) ? Path.GetFullPath(a) : a)));
                    p.Write(bytes, 0, bytes.Length);
                }
            }
            catch (Exception) { }
        }

        static void Listen()
        {
            Task.Run(() =>
            {
                while (!Quitting)
                {
                    try
                    {
                        using (var p = new NamedPipeServerStream(pipe, PipeDirection.In))
                        {
                            p.WaitForConnection();
                            string said;
                            using (var r = new StreamReader(p, Encoding.UTF8)) said = r.ReadToEnd();
                            ui.Post(_ => { foreach (var a in said.Split('\n')) Open(a); }, null);
                        }
                    }
                    catch (Exception x) { Log(x); Thread.Sleep(500); }
                }
            });
        }

        public static void Closed(Window w)
        {
            Windows.Remove(w);
            if (Windows.Count > 0) { Store.Touch(); return; }
            Quitting = true;
            Application.Exit();
        }

        /// The engine itself stopped. Nothing it drew is left, so Seek starts again with the same tabs.
        public static void Restart()
        {
            if (Quitting) return;
            Quitting = true;
            Store.Save(true);
            // Twice in a row means starting again isn't the cure.
            if ((DateTime.UtcNow - born).TotalSeconds < 20)
                MessageBox.Show(L.T("The WebView2 engine keeps stopping. Your tabs are kept; try opening Seek again in a moment."), Name);
            else
            {
                mutex.ReleaseMutex(); mutex.Dispose();
                System.Diagnostics.Process.Start(Application.ExecutablePath);
            }
            Environment.Exit(1);
        }

        public static bool Dark
        {
            get
            {
                if (Store.Prefs.look == "dark") return true;
                if (Store.Prefs.look == "light") return false;
                try
                {
                    return (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) as int? ?? 1) == 0;
                }
                catch (Exception) { return false; }
            }
        }

        public static void Log(Exception x)
        {
            if (x == null) return;
            try
            {
                var path = Path.Combine(DataDir, "log.txt");
                if (File.Exists(path) && new FileInfo(path).Length > 500000) File.Delete(path);
                File.AppendAllText(path, DateTime.Now.ToString("s") + " " + x + "\r\n");
            }
            catch (Exception) { }
        }

        public static string Resource(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
        }

        /// One of the browser's own pages, with the parts it shares put in.
        public static string Page(string name)
        {
            return Resource(name).Replace("/*@base.css*/", Resource("base.css")).Replace("/*@omni.js*/", Resource("omni.js")).Replace("/*@words*/{}", Store.Write(L.Words));
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct MARGINS { public int L, R, T, B; }
        [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern int GetSystemMetricsForDpi(int index, uint dpi);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
        [DllImport("kernel32.dll")] static extern IntPtr CreateMemoryResourceNotification(int kind);
        [DllImport("kernel32.dll")] static extern bool QueryMemoryResourceNotification(IntPtr h, out bool on);
        static readonly IntPtr low = CreateMemoryResourceNotification(0);
        /// Whether Windows says it is running out of memory.
        public static bool MemoryShort { get { bool on; return low != IntPtr.Zero && QueryMemoryResourceNotification(low, out on) && on; } }
        [StructLayout(LayoutKind.Sequential)] struct MEMORY
        {
            public uint cb, faults; public UIntPtr peak, set, a, b, c, d, pagefile, peakPagefile, commit, own; public ulong shared;
        }
        [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")] static extern bool GetProcessMemoryInfo(IntPtr h, ref MEMORY m, uint cb);
        /// The memory only this process uses, as Task Manager counts it.
        public static long Memory(int pid)
        {
            try
            {
                using (var p = System.Diagnostics.Process.GetProcessById(pid))
                {
                    var m = new MEMORY(); m.cb = (uint)Marshal.SizeOf(m);
                    return GetProcessMemoryInfo(p.Handle, ref m, m.cb) ? (long)m.own : p.WorkingSet64;
                }
            }
            catch (Exception) { return 0; }
        }
        /// That, and the processor time it has had so far, in milliseconds.
        public static bool Use(int pid, out long memory, out double busy)
        {
            memory = 0; busy = 0;
            try
            {
                using (var p = System.Diagnostics.Process.GetProcessById(pid))
                {
                    var m = new MEMORY(); m.cb = (uint)Marshal.SizeOf(m);
                    memory = GetProcessMemoryInfo(p.Handle, ref m, m.cb) ? (long)m.own : p.WorkingSet64;
                    busy = p.TotalProcessorTime.TotalMilliseconds;
                    return true;
                }
            }
            catch (Exception) { return false; } // gone in between
        }
        [StructLayout(LayoutKind.Sequential)] struct STATUS { public uint size, load; public ulong all, free, c, d, e, f, g; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref STATUS s);
        /// How much memory the PC has, in GB.
        public static readonly double Installed = Measure();
        static double Measure() { var s = new STATUS(); s.size = (uint)Marshal.SizeOf(s); return GlobalMemoryStatusEx(ref s) ? s.all / 1073741824.0 : 8; }
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr h, IntPtr min, IntPtr max);
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSizeEx(IntPtr h, IntPtr min, IntPtr max, uint how);
        /// The same a little at a time, for what is in use: held for a moment to less than it has, a process lets go
        /// of what it touched longest ago and keeps the rest, where Trim takes everything and lets it come back.
        public static void Squeeze(int pid)
        {
            var h = OpenProcess(0x1100, false, pid);
            if (h == IntPtr.Zero) return;
            try
            {
                for (var i = 0; i < 6; i++)
                {
                    long has; using (var p = System.Diagnostics.Process.GetProcessById(pid)) has = p.WorkingSet64;
                    var less = Math.Max(60L << 20, has / 10 * 9);
                    if (less >= has || !SetProcessWorkingSetSizeEx(h, (IntPtr)(1 << 20), (IntPtr)less, 6)) break; // 6: a ceiling that holds, a floor that doesn't
                    System.Threading.Thread.Sleep(200);
                }
            }
            catch (Exception) { } // gone in between
            finally { SetProcessWorkingSetSizeEx(h, (IntPtr)(1 << 20), (IntPtr)(1400L << 20), 10); CloseHandle(h); } // 10: free to grow again
        }
        /// Gives the memory a process isn't touching back to Windows.
        public static void Trim(int pid)
        {
            var h = OpenProcess(0x1100, false, pid); // set quota, ask about it
            if (h == IntPtr.Zero) return;
            SetProcessWorkingSetSize(h, (IntPtr)(-1), (IntPtr)(-1));
            CloseHandle(h);
        }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint size, at; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref INPUT i);
        /// How long ago, in milliseconds, anybody touched the keyboard or the mouse.
        public static uint Untouched { get { var i = new INPUT { size = 8 }; return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.at) : 0; } }
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll", EntryPoint = "PostMessageW")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint which);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        /// Whether the main mouse button is down at this moment, whichever side it is on.
        public static bool Pressed { get { return (GetAsyncKeyState(System.Windows.Forms.SystemInformation.MouseButtonsSwapped ? 2 : 1) & 0x8000) != 0; } }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        /// Whether no other app has come in front.
        public static bool Front { get { int pid; var h = GetForegroundWindow(); if (h == IntPtr.Zero) return true; GetWindowThreadProcessId(h, out pid); return pid == System.Diagnostics.Process.GetCurrentProcess().Id; } }
        public static bool Down(int vk) { return (GetKeyState(vk) & 0x8000) != 0; }
    }
}
