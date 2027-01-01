using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Seek
{
    /// How Windows knows of Seek: as a browser that links and pages can be opened with.
    static class Defaults
    {
        const string Full = "Seek Browser", Id = "SeekBrowserHTML", Client = @"Software\Clients\StartMenuInternet\SeekBrowser";
        static void Put(string key, string name, string value) { using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, value); }

        public static void Register()
        {
            var exe = Application.ExecutablePath; var open = "\"" + exe + "\" \"%1\"";
            Put(@"Software\Classes\" + Id, "", "Web page");
            Put(@"Software\Classes\" + Id + @"\DefaultIcon", "", "\"" + exe + "\",0");
            Put(@"Software\Classes\" + Id + @"\shell\open\command", "", open);
            Put(Client, "", Full);
            Put(Client + @"\DefaultIcon", "", "\"" + exe + "\",0");
            Put(Client + @"\shell\open\command", "", "\"" + exe + "\"");
            Put(Client + @"\Capabilities", "ApplicationName", Full);
            Put(Client + @"\Capabilities", "ApplicationDescription", "A small, quiet web browser");
            Put(Client + @"\Capabilities", "ApplicationIcon", "\"" + exe + "\",0");
            foreach (var u in new[] { "http", "https" }) Put(Client + @"\Capabilities\URLAssociations", u, Id);
            foreach (var f in new[] { ".htm", ".html", ".xhtml", ".svg", ".pdf" }) Put(Client + @"\Capabilities\FileAssociations", f, Id);
            Put(@"Software\RegisteredApplications", Full, Client + @"\Capabilities");
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        public static void Unregister()
        {
            foreach (var k in new[] { @"Software\Classes\" + Id, Client }) Registry.CurrentUser.DeleteSubKeyTree(k, false);
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true)) if (k != null) k.DeleteValue(Full, false);
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        public static bool Ours
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice")) return k != null && k.GetValue("ProgId") as string == Id; }
        }

        /// Only you can choose the default, in Windows' own settings; this takes you to the right page of them.
        public static void Choose()
        {
            Register();
            Process.Start(new ProcessStartInfo("ms-settings:defaultapps?registeredAppUser=" + Uri.EscapeDataString(Full)) { UseShellExecute = true });
        }
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);
    }

    /// New versions, looked for only when you ask.
    static class Updates
    {
        public const string Repo = "skibididomdomye123-ui/seek-browser";
        public class Found { public string Version, Page, Setup, Digest; public bool Newer; }
        /// Put there by the installer, and so able to be replaced by it.
        public static bool Installed { get { return File.Exists(Path.Combine(Application.StartupPath, "Uninstall.exe")); } }

        static HttpClient Client() { var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) }; c.DefaultRequestHeaders.Add("User-Agent", "Seek-Browser"); return c; }

        static Version Number(string s) { var m = Regex.Match(s ?? "", @"(\d+)\.(\d+)(?:\.(\d+))?"); return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0) : new Version(0, 0, 0); }

        public static async Task<Found> Look()
        {
            using (var http = Client())
            {
                Dictionary<string, object> m;
                try { m = Store.Read(await http.GetStringAsync("https://api.github.com/repos/" + Repo + "/releases/latest")) as Dictionary<string, object>; }
                catch (Exception x) { App.Log(x); throw new Exception("GitHub couldn't be reached. Try again later."); }
                var f = new Found { Version = ((string)m["tag_name"]).TrimStart('v'), Page = "https://github.com/" + Repo + "/releases/latest" };
                f.Newer = Number(f.Version) > Number(Application.ProductVersion);
                foreach (var a in ((object[])m["assets"]).OfType<Dictionary<string, object>>())
                {
                    var url = a["browser_download_url"] as string;
                    if (!Regex.IsMatch(a["name"] as string ?? "", @"setup.*\.exe$", RegexOptions.IgnoreCase) || !url.StartsWith("https://github.com/" + Repo + "/releases/download/")) continue;
                    object d; f.Setup = url; f.Digest = a.TryGetValue("digest", out d) ? d as string : null;
                }
                return f;
            }
        }

        /// Fetches the new setup, holds it to the checksum GitHub gives for it, and lets it take over.
        public static async Task Take(Found f)
        {
            var folder = Path.Combine(Path.GetTempPath(), "SeekBrowser-" + Store.NewId()); Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, "Setup.exe");
            byte[] got;
            using (var http = Client()) got = await http.GetByteArrayAsync(f.Setup);
            using (var sha = SHA256.Create())
                if (f.Digest == null || !string.Equals(f.Digest, "sha256:" + BitConverter.ToString(sha.ComputeHash(got)).Replace("-", ""), StringComparison.OrdinalIgnoreCase)) throw new Exception("The download isn't what GitHub says it should be, so it was not opened.");
            File.WriteAllBytes(file, got);
            Process.Start(new ProcessStartInfo(file, "/S /open /nodesktop \"/D=" + Application.StartupPath + "\"") { UseShellExecute = false });
        }
    }

    partial class Window
    {
        static Updates.Found found;

        async Task ActUpdate(string act)
        {
            Action<string, string, string> tell = (text, button, next) => { if (Over != null) Over.Tell(new { t = "update", text, button, next }); };
            try
            {
                if (act == "check")
                {
                    found = await Updates.Look();
                    if (!found.Newer) tell(L.T("This is the newest version."), null, null);
                    else tell(L.F("Version {0} is out.", found.Version), Updates.Installed && found.Setup != null ? L.T("Update now") : L.T("See it"), "take");
                }
                else if (act == "take" && found != null)
                {
                    if (!Updates.Installed || found.Setup == null) { Over.Shut(); OpenTab(found.Page, true); return; }
                    tell(L.T("Downloading. Seek closes and opens again by itself."), null, null);
                    await Updates.Take(found);
                }
            }
            catch (Exception x) { App.Log(x); tell(L.T(x.Message), L.T("Check for updates"), "check"); }
        }

        /// The address without the parts that only say where you came from.
        public static string Clean(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !Address.IsWeb(url) || u.Query.Length < 2) return url;
            var at = url.IndexOf('?'); var hash = url.IndexOf('#', at); var tail = hash < 0 ? "" : url.Substring(hash); var query = url.Substring(at + 1, (hash < 0 ? url.Length : hash) - at - 1);
            var video = Regex.IsMatch(u.Host, @"(^|\.)(youtube\.com|youtu\.be|spotify\.com)$");
            var left = query.Split('&').Where(p => !Regex.IsMatch(p, @"^(utm_\w+|fbclid|gclid|gclsrc|dclid|wbraid|gbraid|msclkid|yclid|twclid|ttclid|igshid|igsh|mc_cid|mc_eid|_hsenc|_hsmi|mkt_tok|vero_id|oly_\w+_id|ref_src|ref_url|__cft__\S*|__tn__)(=|$)", RegexOptions.IgnoreCase) && !(video && Regex.IsMatch(p, "^(si|pp)="))).ToList();
            return url.Substring(0, at) + (left.Count > 0 ? "?" + string.Join("&", left) : "") + tail;
        }

        public void Translate()
        {
            if (!Web || !Address.IsWeb(Active.Url)) return;
            var to = L.Language == "vi" ? "vi" : System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            Show(Add(new Tab { Private = Active.Private, Opener = Active, Url = "https://translate.google.com/translate?sl=auto&tl=" + to + "&u=" + Uri.EscapeDataString(Active.Url) }, Active));
        }

        public async void FreeMemory()
        {
            var was = Engine1();
            foreach (var t in Tabs.Where(t => t.Page != null && !t.Private && !t.Audible && !t.Floating && t.Fetching == 0 && !Panes.Contains(t)).ToList()) await t.Doze(false);
            await Task.Delay(300); Ease.Go(); await Task.Delay(300);
            var now = Engine1(); Toast(was > now ? L.F("{0} given back", Size(was - now)) : L.T("There was nothing to give back")); Push();
        }
        static long Engine1() { return App.Env.GetProcessInfos().Sum(p => Native.Memory(p.ProcessId)) + Native.Memory(Process.GetCurrentProcess().Id); }
    }
}
