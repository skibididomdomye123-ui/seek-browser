using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace Seek
{
    static class Scripts
    {
        static readonly string wear = App.Resource("wear.js"), reader = App.Resource("reader.js"), hide = App.Resource("hide.js");
        const string rest = "(async()=>{const files=[...document.querySelectorAll('input[type=file]')];const b=files.some(i=>i.files.length)||files.length>0&&((typeof getEventListeners=='function'&&(getEventListeners(window).beforeunload||[]).length>0)||!!window.onbeforeunload);let t=false;for(const e of document.querySelectorAll('input,textarea')){if(['hidden','submit','button','checkbox','radio'].includes(e.type))continue;if(e.value!==e.defaultValue)t=true}if(document.activeElement&&document.activeElement.isContentEditable&&document.activeElement.textContent.trim())t=true;let l=false;for(const name of['microphone','camera'])try{if((await navigator.permissions.query({name})).state==='granted')l=true}catch(e){}return JSON.stringify({typed:t,live:l||b,y:scrollY})})()";
        /// What a page would lose by being put down; null when it can't say, and is then left alone.
        public static async Task<Dictionary<string, object>> Look(CoreWebView2 core)
        {
            var asked = AsClick(core, rest, false);
            if (await Task.WhenAny(asked, Task.Delay(3000)) != asked) return null;
            var said = await asked;
            return said == null ? null : Store.Read(said) as Dictionary<string, object>;
        }
        public const string Float = "(async()=>{if(document.pictureInPictureElement){await document.exitPictureInPicture();return 'in'}const v=[...document.querySelectorAll('video')].filter(v=>v.readyState>0&&v.videoWidth).sort((a,b)=>(!b.paused-!a.paused)||b.clientWidth*b.clientHeight-a.clientWidth*a.clientHeight)[0];if(!v)return 'none';v.disablePictureInPicture=false;await v.requestPictureInPicture();return 'out'})()";
        public const string FloatPlaying = "(async()=>{const v=[...document.querySelectorAll('video')].find(v=>!v.paused&&!v.ended&&!v.muted&&v.videoWidth&&v.clientWidth>200);if(v&&!document.pictureInPictureElement){await v.requestPictureInPicture();return 'out'}return 'none'})()";
        public const string Unfloat = "(async()=>{if(document.pictureInPictureElement)await document.exitPictureInPicture();return 'in'})()";
        public const string Pause = "document.querySelectorAll('video,audio').forEach(m=>m.pause())";
        public static string Tidy(string host, string css)
        {
            return "((h,c)=>{if(location.hostname.replace(/^www\\./,'')!==h)return;const s=new CSSStyleSheet();s.replaceSync(c);const put=()=>{try{if(!document.adoptedStyleSheets.includes(s))document.adoptedStyleSheets=[...document.adoptedStyleSheets,s]}catch(e){}};put();document.addEventListener('DOMContentLoaded',put);addEventListener('load',put)})(" + Store.Write(host) + "," + Store.Write(css) + ")";
        }
        /// Picking hides a thing at once, on the thing itself. What is no longer in the list is let go of there too.
        public static string Bare(string host)
        {
            List<Veil> had; return "\n;(k=>{const g=window.__seekGone;if(g)for(const x of[...g])if(!k.includes(x.s))x.back()})(" + Store.Write(App.Store.Hidden.TryGetValue(host, out had) ? had.Select(v => v.selector).ToList() : new List<string>()) + ")";
        }
        public static string Wear()
        {
            var s = App.Store; var sites = new Dictionary<string, string>();
            foreach (var h in s.Hidden) sites[h.Key] = string.Concat(h.Value.Select(v => v.selector + "{display:none!important}\n"));
            foreach (var h in s.Styles) sites[h.Key] = (sites.ContainsKey(h.Key) ? sites[h.Key] : "") + h.Value;
            return wear.Replace("__SITES__", Store.Write(sites)).Replace("__ALL__", Store.Write(s.Prefs.block ? Shield.Cosmetic : "")).Replace("__PAUSED__", Store.Write(s.Paused));
        }
        /// On the Chrome Web Store its own button asks an engine that always says no; here it asks Seek.
        /// Says, when Ctrl+S has been through the page, whether the page took it. From a frame by way of the page it is in.
        public const string Keep = "\n;(()=>{const w=window.chrome&&chrome.webview,main=top===self;if(main&&!w)return;const say=main?w.postMessage.bind(w):m=>top.postMessage(m,'*');addEventListener('keydown',e=>{if(e.isTrusted&&e.keyCode===83&&e.ctrlKey&&!e.shiftKey&&!e.altKey)setTimeout(()=>say(e.defaultPrevented?'seek:kept':'seek:save'))},true);if(main)addEventListener('message',e=>{if(e.data==='seek:kept'||e.data==='seek:save')say(e.data)})})()";
        public const string Shop = "\n;(()=>{if(location.host!=='chromewebstore.google.com'||top!==self)return;const p=window.chrome&&chrome.webstorePrivate,w=window.chrome&&chrome.webview;if(!p||!w)return;const say=w.postMessage.bind(w);p.beginInstallWithManifest3=(d,done)=>{say({seek:'install',id:String(d&&d.id)});if(done)setTimeout(()=>done('user_cancelled'));return Promise.resolve('user_cancelled')}})()";
        public static string Reader(bool dark)
        {
            var p = App.Store.Prefs;
            return reader.Replace("__PREFS__", Store.Write(new { size = p.readSize, tone = p.readTone, dark })).Replace("__WORDS__", Store.Write(new { mins = L.T("{0} min read"), smaller = L.T("Smaller text"), larger = L.T("Larger text"), light = L.T("Light"), sepia = L.T("Sepia"), dark = L.T("Dark"), close = L.T("Leave reading mode") + "   Esc" }));
        }
        /// Picking what to hide, with what was hidden here before, so that it can be taken back however long ago that was.
        public static string Hide(List<Veil> had)
        {
            return hide.Replace("__HAD__", Store.Write(had)).Replace("__WORDS__", Store.Write(new { pick = L.T("Click what you don't want to see"), gone = L.T("Hidden on this site"), back = L.T("Back again"), undo = L.T("Undo"), done = L.T("Done"), all = L.T("All hidden here ({0})"), like = L.T("Hide all {0} like it") }));
        }

        /// Runs as if you had clicked, which floating a video asks for.
        public static async Task<string> AsClick(CoreWebView2 core, string script, bool click = true)
        {
            var said = await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                Store.Write(new { expression = script, userGesture = click, includeCommandLineAPI = !click, awaitPromise = true, returnByValue = true }));
            var m = Store.Read(said) as Dictionary<string, object>;
            var r = m != null && m.ContainsKey("result") ? m["result"] as Dictionary<string, object> : null;
            return r != null && r.ContainsKey("value") ? r["value"] as string : null;
        }
    }

    static class Downloads
    {
        static readonly Dictionary<string, CoreWebView2DownloadOperation> going = new Dictionary<string, CoreWebView2DownloadOperation>();

        // Which page each download came from, and the pages kept only for theirs.
        static readonly Dictionary<string, CoreWebView2Controller> from = new Dictionary<string, CoreWebView2Controller>();
        static readonly HashSet<CoreWebView2Controller> kept = new HashSet<CoreWebView2Controller>();
        static System.Windows.Forms.Form attic;

        /// Closing a page would leave its downloads unheard of. One that has some going is
        /// kept out of sight, silent, until the last is in. False when there is nothing to keep.
        public static bool Keep(CoreWebView2Controller page)
        {
            if (App.Quitting || !from.ContainsValue(page)) return false;
            try
            {
                if (attic == null) attic = new System.Windows.Forms.Form { ShowInTaskbar = false };
                page.IsVisible = false;
                page.CoreWebView2.IsMuted = true;
                page.ParentWindow = attic.Handle;
                kept.Add(page);
                return true;
            }
            catch (Exception x) { App.Log(x); return false; }
        }

        // In whole, but SmartScreen doesn't vouch for the file, and the engine waits to be told whether to keep it. Until
        // then it is not done, and goes when Seek goes. Seek asks, and sees to what was answered.
        static readonly Dictionary<string, Question> asked = new Dictionary<string, Question>();
        static readonly HashSet<string> keeping = new HashSet<string>();
        public static bool Asks(string id) { return asked.ContainsKey(id); }
        public static int Asking { get { return asked.Count; } }

        static async void Question(Loot l, Window window)
        {
            CoreWebView2DownloadOperation op;
            long last = -1;
            while (true)
            {
                await Task.Delay(1000);
                if (!going.TryGetValue(l.id, out op)) return;
                try
                {
                    // By the file itself: word of the last bytes doesn't always come. It has its own name only once it is all there.
                    var f = new FileInfo(op.ResultFilePath); var size = f.Exists ? f.Length : 0;
                    if (size > 0 && size == last && size >= l.total && size >= op.BytesReceived && op.State == CoreWebView2DownloadState.InProgress) { l.got = size; break; }
                    last = size;
                }
                catch (Exception x) { App.Log(x); return; }
            }
            Ask(window, l);
        }

        static void Ask(Window w, Loot l)
        {
            Question q; if (asked.TryGetValue(l.id, out q)) Talk.Drop(q);
            if (w.IsDisposed) w = App.Windows.FirstOrDefault(); if (w == null) return;
            asked[l.id] = q = new Question { Window = w, Quiet = true, Name = "Keep this file?", Head = L.F("Keep {0}?", l.name), Text = L.F("It came from {0}. Microsoft SmartScreen doesn't know it, or takes it for harmful. Keep it only if you trust where it came from.", Address.Host(l.url)) };
            q.Answer("Not now", c => { }).Answer("Keep", c => Save(l)).Answer("Delete", c => { CoreWebView2DownloadOperation op; if (going.TryGetValue(l.id, out op)) op.Cancel(); });
            Talk.Put(q);
            App.Everyone(x => x.DownloadMoved());
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)] static extern bool CreateHardLink(string name, string of, IntPtr none);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);

        /// The engine takes no answer but in its own list, and its no does away with the file. So the file gets a second name first,
        /// which costs no room, and its own back after. Windows still knows it came from the web, and looks at it when it is opened.
        static async void Save(Loot l)
        {
            CoreWebView2DownloadOperation op; if (!going.TryGetValue(l.id, out op)) return;
            string path = op.ResultFilePath, aside = path + ".seek-" + l.id; keeping.Add(l.id);
            try
            {
                if (!CreateHardLink(aside, path, IntPtr.Zero)) await Task.Run(() => File.Copy(path, aside));
                op.Cancel();
                for (var i = 0; i < 100 && File.Exists(path); i++) await Task.Delay(50);
                if (File.Exists(path)) File.Delete(aside); else File.Move(aside, path);
                Mark(path, l.url);
                l.path = path; l.got = new FileInfo(path).Length; l.state = "done";
            }
            catch (Exception x) { App.Log(x); l.state = File.Exists(path) ? "done" : "stopped"; if (File.Exists(aside) && !File.Exists(path)) { l.path = aside; l.name = Path.GetFileName(aside); l.state = "done"; } }
            finally { keeping.Remove(l.id); }
            Came(l, App.Windows.FirstOrDefault());
            App.Everyone(w => w.DownloadMoved()); App.Store.Touch();
        }

        /// That it is from the web, should that have been lost: Windows goes by it.
        static void Mark(string path, string url)
        {
            var h = CreateFile(path + ":Zone.Identifier", 0x40000000, 0, IntPtr.Zero, 1, 0x80, IntPtr.Zero); // only when there is none
            using (var f = new Microsoft.Win32.SafeHandles.SafeFileHandle(h, true))
                if (!f.IsInvalid) using (var w = new StreamWriter(new FileStream(f, FileAccess.Write))) w.Write("[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=" + url + "\r\n");
        }

        static void Came(Loot l, Window w)
        {
            if (l.state == "done" && w != null && !w.IsDisposed) w.Say(L.F("{0} is in Downloads", l.name), "Show in folder", () => Act(w, l.id, "folder"));
        }

        static void Ended(string id)
        {
            Question q; if (asked.TryGetValue(id, out q)) { asked.Remove(id); Talk.Drop(q); }
            CoreWebView2Controller page;
            if (!from.TryGetValue(id, out page)) return;
            from.Remove(id);
            if (!from.ContainsValue(page) && kept.Remove(page)) attic.BeginInvoke((Action)(() => { try { page.Close(); } catch (Exception) { } }));
        }

        /// The engine tells nobody of a page it saves and would show a list of its own, so Seek asks where to,
        /// and keeps the file among its downloads like any other.
        public static async void SaveAs(Tab tab, CoreWebView2SaveAsUIShowingEventArgs e)
        {
            var window = tab.Window; var wait = e.GetDeferral(); e.SuppressDefaultDialog = true;
            try
            {
                var page = e.ContentMimeType.Contains("html"); var to = e.SaveAsFilePath;
                var told = Environment.GetEnvironmentVariable("SEEK_SAVE_TO"); // for tests: a folder, and nothing is asked
                if (told != null) { CoreWebView2SaveAsKind kind; if (!Enum.TryParse(Environment.GetEnvironmentVariable("SEEK_SAVE_KIND"), out kind)) kind = CoreWebView2SaveAsKind.SingleFile; e.Kind = kind; e.SaveAsFilePath = Path.Combine(told, Path.GetFileNameWithoutExtension(to) + (kind == CoreWebView2SaveAsKind.SingleFile ? ".mhtml" : ".html")); e.AllowReplace = true; Written(tab, e.SaveAsFilePath); return; }
                await Task.Yield(); // a window of its own can't come up inside the engine's call
                using (var d = new System.Windows.Forms.SaveFileDialog { Title = L.T("Save Page As"), FileName = page ? Path.GetFileNameWithoutExtension(to) + ".mhtml" : Path.GetFileName(to), InitialDirectory = Environment.GetEnvironmentVariable("SEEK_SAVE_IN") ?? Path.GetDirectoryName(to), AddExtension = true, DefaultExt = page ? "mhtml" : "" })
                {
                    // One file first: it is the page as it stands. The engine's other way keeps what the page's scripts have made and the scripts
                    // too, and opened again they make it all once more.
                    if (page) d.Filter = L.T("Web page in one file, as it looks now") + "|*.mhtml|" + L.T("Web page with its pictures and scripts") + "|*.html;*.htm|" + L.T("Only the page's own text") + "|*.html;*.htm";
                    else { var x = Path.GetExtension(to); d.Filter = (x == "" ? "" : "*" + x + "|*" + x + "|") + L.T("All files") + "|*.*"; }
                    string path;
                    while (true)
                    {
                        if (d.ShowDialog(window) != System.Windows.Forms.DialogResult.OK) { e.Cancel = true; return; }
                        path = page ? Ending(d.FileName, d.FilterIndex == 1) : d.FileName;
                        // The dialog asked about the name it knew.
                        if (path == d.FileName || !File.Exists(path) || System.Windows.Forms.MessageBox.Show(window, L.F("{0} is there already. Replace it?", Path.GetFileName(path)), App.Name, System.Windows.Forms.MessageBoxButtons.YesNo, System.Windows.Forms.MessageBoxIcon.Warning, System.Windows.Forms.MessageBoxDefaultButton.Button2) == System.Windows.Forms.DialogResult.Yes) break;
                        d.FileName = Path.GetFileName(path);
                    }
                    e.SaveAsFilePath = path; e.AllowReplace = true;
                    e.Kind = !page ? CoreWebView2SaveAsKind.Default : d.FilterIndex == 1 ? CoreWebView2SaveAsKind.SingleFile : d.FilterIndex == 2 ? CoreWebView2SaveAsKind.Complete : CoreWebView2SaveAsKind.HtmlOnly;
                    Written(tab, path);
                }
            }
            catch (Exception x) { App.Log(x); e.Cancel = true; }
            finally { wait.Complete(); }
        }

        /// The name with the ending that goes with what was chosen, whatever the dialog left there.
        static string Ending(string path, bool one)
        {
            var x = Path.GetExtension(path).ToLowerInvariant(); var single = x == ".mhtml" || x == ".mht"; var plain = x == ".html" || x == ".htm";
            if (one ? single : plain) return path;
            return (single || plain ? path.Substring(0, path.Length - x.Length) : path) + (one ? ".mhtml" : ".html");
        }

        /// Followed on the disk, for nothing else says when it is done: there, new, let go of, and no longer growing.
        static async void Written(Tab tab, string path)
        {
            var window = tab.Window; var since = DateTime.UtcNow.AddSeconds(-1);
            var l = new Loot { id = Store.NewId(), name = Path.GetFileName(path), path = path, url = tab.Url, state = "going", priv = tab.Private, at = Store.Now };
            App.Store.Loot.Insert(0, l); tab.Fetching++; App.Everyone(w => w.DownloadMoved());
            long last = -1;
            for (var i = 0; i < 400 && l.state == "going"; i++)
            {
                await Task.Delay(300);
                try
                {
                    var f = new FileInfo(path); if (!f.Exists || f.LastWriteTimeUtc < since) continue;
                    using (f.Open(FileMode.Open, FileAccess.Read, FileShare.Read)) { }
                    if (f.Length > 0 && f.Length == last) l.state = "done";
                    l.got = last = f.Length;
                }
                catch (IOException) { }
                catch (Exception x) { App.Log(x); break; }
            }
            if (l.state == "going") l.state = "stopped";
            tab.Fetching--;
            if (!window.IsDisposed) window.Toast(l.state == "done" ? L.F("{0} is saved", l.name) : L.T("That page couldn't be saved"));
            App.Everyone(w => w.DownloadMoved()); App.Store.Touch();
        }

        public static void Start(Tab tab, CoreWebView2Controller page, CoreWebView2DownloadStartingEventArgs e)
        {
            var window = tab.Window;
            e.Handled = true;
            var op = e.DownloadOperation;
            // An extension on its way to an engine that doesn't take them from the store: Seek fetches it itself.
            var shop = e.ResultFilePath.EndsWith(".crx", StringComparison.OrdinalIgnoreCase) ? Regex.Match(op.Uri, "[?&]x=id(?:%3D|=)([a-p]{32})", RegexOptions.IgnoreCase) : Match.Empty;
            if (shop.Success) { e.Cancel = true; window.BeginInvoke((Action)(() => window.Install(shop.Groups[1].Value))); return; }
            var told = Environment.GetEnvironmentVariable("SEEK_SAVE_TO"); if (told != null) e.ResultFilePath = Path.Combine(told, Path.GetFileName(e.ResultFilePath)); // for tests
            tab.Fetching++;
            var l = new Loot { id = Store.NewId(), name = Path.GetFileName(e.ResultFilePath), path = e.ResultFilePath, url = op.Uri, state = "going", priv = tab.Private, at = Store.Now, total = (long)(op.TotalBytesToReceive ?? 0) };
            App.Store.Loot.Insert(0, l);
            going[l.id] = op; from[l.id] = page;
            double shown = 0;
            op.BytesReceivedChanged += (s, a) =>
            {
                l.got = op.BytesReceived; l.total = (long)(op.TotalBytesToReceive ?? 0);
                if (Store.Now - shown < 150) return;
                shown = Store.Now;
                App.Everyone(w => w.DownloadMoved());
            };
            op.StateChanged += (s, a) =>
            {
                l.got = op.BytesReceived;
                l.path = op.ResultFilePath; l.name = Path.GetFileName(l.path);
                if (!keeping.Contains(l.id)) l.state = op.State == CoreWebView2DownloadState.Completed ? "done" : op.State == CoreWebView2DownloadState.Interrupted ? "stopped" : "going";
                if (op.State != CoreWebView2DownloadState.InProgress && going.Remove(l.id)) { tab.Fetching--; Ended(l.id); }
                Came(l, window);
                App.Everyone(w => w.DownloadMoved()); App.Store.Touch();
            };
            Question(l, window);
            window.Toast(L.F("Downloading {0}", l.name));
            App.Everyone(w => w.DownloadMoved());
        }

        public static int Busy { get { return going.Count - asked.Count; } }
        /// With the last private tab goes the list of what came in through them. The files stay.
        public static void Forget() { if (App.Store.Loot.RemoveAll(l => l.priv && l.state != "going") > 0) App.Everyone(w => w.Push()); }

        public static double? Progress
        {
            get
            {
                var l = App.Store.Loot.Where(x => going.ContainsKey(x.id) && !Asks(x.id)).ToList();
                if (l.Count == 0) return null;
                var total = l.Sum(x => x.total);
                return total > 0 ? Math.Min(1, l.Sum(x => x.got) / (double)total) : 0.1;
            }
        }

        public static void Act(Window w, string id, string what)
        {
            if (what == "clear") { App.Store.Loot.RemoveAll(x => x.state != "going"); App.Store.Touch(); return; }
            var l = App.Store.Loot.FirstOrDefault(x => x.id == id);
            if (l == null) return;
            CoreWebView2DownloadOperation op;
            if (what == "cancel") { if (going.TryGetValue(id, out op)) op.Cancel(); }
            else if (Asks(id)) Ask(w, l);
            else if (what == "remove") { App.Store.Loot.Remove(l); App.Store.Touch(); }
            else if (!File.Exists(l.path)) w.Toast("That file has moved or gone");
            else if (what == "folder") Process.Start("explorer.exe", "/select,\"" + l.path + "\"");
            else if (l.state == "done") try { Process.Start(new ProcessStartInfo(l.path) { UseShellExecute = true }); } catch (Exception x) { w.Toast(x.Message); }
        }
    }

    static class Suggest
    {
        static readonly HttpClient http = Client();
        static HttpClient Client() { var c = new HttpClient { Timeout = TimeSpan.FromSeconds(3) }; c.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0"); return c; }

        /// Never sent: an address, a path, an email, or something that looks like a secret.
        public static bool Sendable(string q)
        {
            return q.Length > 1 && q.Length < 100 && Address.ToUrl(q) == null && !q.Contains("@") && !q.Contains("://") && !q.Contains("\\")
                && !Regex.IsMatch(q, @"^[\w./-]*/[\w./-]*$") && !Regex.IsMatch(q, @"(?=\S*\d)(?=\S*[A-Za-z])\S{16,}") && !Regex.IsMatch(q, @"\d{9,}");
        }

        public static async Task<List<string>> For(string q)
        {
            string[] e;
            if (!Address.Engines.TryGetValue(App.Store.Prefs.engine, out e) || e[2] == null) return new List<string>();
            try
            {
                var bytes = await http.GetByteArrayAsync(e[2].Replace("%s", Uri.EscapeDataString(q)));
                var got = Store.Read(Encoding.UTF8.GetString(bytes)) as object[];
                return got == null || got.Length < 2 ? new List<string>() : ((object[])got[1]).OfType<string>().Where(s => s != q).Take(5).ToList();
            }
            catch (Exception) { return new List<string>(); }
        }
    }

    /// Extensions from the Chrome Web Store or a folder, run by the engine itself.
    static class Extensions
    {
        public class Offer { public string Name, Folder, Store; public List<string> Wants; }
        static string Root { get { return Path.Combine(App.DataDir, "Extensions"); } }

        /// What is being done at the moment, in words; null when nothing is.
        public static string Doing;

        /// In one of these a slow line is no reason to stop, only a silent one.
        static async Task<T> Heard<T>(Task<T> asked)
        {
            if (await Task.WhenAny(asked, Task.Delay(30000)) != asked) { asked.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted); throw new Exception("The store stopped answering. Try again."); }
            try { return await asked; }
            catch (Exception x) when (x is HttpRequestException || x is IOException || x is System.Net.WebException) { App.Log(x); throw new Exception("The store couldn't be reached. Check your connection and try again."); }
        }

        /// Some are close to a hundred megabytes: it goes to a file as it comes, and is never all in memory.
        public static async Task<Offer> Fetch(string link, IProgress<long[]> moved)
        {
            var m = Regex.Match(link ?? "", @"(?:^|/)([a-p]{32})(?:$|[/?#])");
            if (!m.Success) throw new Exception("Paste an extension's Chrome Web Store link.");
            var id = m.Groups[1].Value;
            var version = App.Env.BrowserVersionString.Split(' ')[0];
            return await Task.Run(async () =>
            {
                Directory.CreateDirectory(Root);
                var folder = Path.Combine(Root, id + "-" + Seek.Store.NewId());
                string crx = folder + ".crx", zip = folder + ".zip";
                try
                {
                    using (var http = new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan })
                    using (var r = await Heard(http.GetAsync("https://clients2.google.com/service/update2/crx?response=redirect&prodversion=" + version + "&acceptformat=crx3&x=id%3D" + id + "%26uc", HttpCompletionOption.ResponseHeadersRead)))
                    {
                        if (r.StatusCode != System.Net.HttpStatusCode.OK) throw new Exception("The store has no version of that extension that works here.");
                        var total = r.Content.Headers.ContentLength ?? 0;
                        using (var from = await r.Content.ReadAsStreamAsync())
                        using (var to = File.Create(crx))
                        {
                            var part = new byte[81920]; int n; long got = 0; double shown = 0;
                            while ((n = await Heard(from.ReadAsync(part, 0, part.Length))) > 0)
                            {
                                to.Write(part, 0, n); got += n;
                                if (Seek.Store.Now - shown > 300) { shown = Seek.Store.Now; moved.Report(new[] { got, total }); }
                            }
                            if (total > 0 && got < total) throw new Exception("The store stopped answering. Try again.");
                        }
                    }
                    moved.Report(null);
                    byte[] key;
                    Crx.Verify(crx, id, zip, out key);
                    Directory.CreateDirectory(folder);
                    ZipFile.ExtractToDirectory(zip, folder);
                    var meta = Path.Combine(folder, "_metadata");
                    if (Directory.Exists(meta)) Directory.Delete(meta, true);
                    var path = Path.Combine(folder, "manifest.json");
                    var manifest = Seek.Store.Read(File.ReadAllText(path)) as Dictionary<string, object>;
                    // Its own public key, so it keeps the id it has in the store.
                    manifest["key"] = Convert.ToBase64String(key);
                    manifest.Remove("update_url");
                    File.WriteAllText(path, Seek.Store.Write(manifest), new UTF8Encoding(false));
                    return Look(folder, id);
                }
                catch (Exception) { Discard(folder); throw; }
                finally { foreach (var f in new[] { crx, zip }) try { File.Delete(f); } catch (Exception) { } }
            });
        }

        /// Whether the store has a newer one than this. A folder of yours is yours to keep up.
        public static async Task<bool> Older(Added x)
        {
            if (!Path.GetFullPath(x.folder).StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
            var m = Seek.Store.Read(File.ReadAllText(Path.Combine(x.folder, "manifest.json"))) as Dictionary<string, object>;
            var have = m["version"] as string;
            using (var http = new HttpClient())
            {
                var said = await Heard(http.GetStringAsync("https://clients2.google.com/service/update2/crx?response=updatecheck&prodversion=" + App.Env.BrowserVersionString.Split(' ')[0] + "&acceptformat=crx3&x=id%3D" + x.id + "%26v%3D" + Uri.EscapeDataString(have) + "%26uc"));
                var tag = Regex.Match(said, "<updatecheck[^>]*>").Value; var v = Regex.Match(tag, " version=\"([\\d.]+)\"");
                Version a, b;
                return v.Success && Version.TryParse(Long(v.Groups[1].Value), out a) && Version.TryParse(Long(have), out b) && a > b;
            }
        }
        static string Long(string v) { return v.Contains(".") ? v : v + ".0"; }

        /// Clears away what was unpacked and never added. What the engine runs without Seek knowing of it is left.
        public static void Sweep(Offer open, IEnumerable<string> running)
        {
            var known = new HashSet<string>(App.Store.Extensions.Select(x => x.id));
            var used = new HashSet<string>(App.Store.Extensions.Select(x => x.folder).Concat(new[] { open == null ? null : open.Folder }).Where(f => f != null).Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            var others = running.Where(id => !known.Contains(id)).ToList();
            Task.Run(() =>
            {
                try
                {
                    if (!Directory.Exists(Root)) return;
                    foreach (var d in Directory.GetDirectories(Root)) if (!used.Contains(Path.GetFullPath(d)) && !others.Any(Path.GetFileName(d).StartsWith)) Discard(d);
                    foreach (var f in Directory.GetFiles(Root).Where(f => f.EndsWith(".crx") || f.EndsWith(".zip"))) File.Delete(f);
                }
                catch (Exception x) { App.Log(x); }
            });
        }

        public static Offer Look(string folder, string store)
        {
            var path = Path.Combine(folder, "manifest.json");
            if (!File.Exists(path)) throw new Exception("There is no manifest.json in that folder.");
            var m = Seek.Store.Read(File.ReadAllText(path)) as Dictionary<string, object>;
            var wants = new List<string>();
            foreach (var k in new[] { "permissions", "host_permissions" })
                if (m.ContainsKey(k) && m[k] is object[]) wants.AddRange(((object[])m[k]).OfType<string>());
            if (m.ContainsKey("content_scripts"))
                foreach (var c in ((object[])m["content_scripts"]).OfType<Dictionary<string, object>>())
                    if (c.ContainsKey("matches")) wants.AddRange(((object[])c["matches"]).OfType<string>());
            return new Offer { Name = Named(folder, m), Folder = folder, Store = store, Wants = wants.Distinct().ToList() };
        }

        static string Named(string folder, Dictionary<string, object> m)
        {
            var name = m.ContainsKey("name") ? m["name"] as string : "Extension";
            var k = Regex.Match(name ?? "", "^__MSG_(.+)__$");
            if (!k.Success) return name;
            try
            {
                var path = Path.Combine(folder, "_locales", (string)m["default_locale"], "messages.json");
                var all = Seek.Store.Read(File.ReadAllText(path)) as Dictionary<string, object>;
                var hit = all.First(p => string.Equals(p.Key, k.Groups[1].Value, StringComparison.OrdinalIgnoreCase));
                return (string)((Dictionary<string, object>)hit.Value)["message"];
            }
            catch (Exception) { return "Extension"; }
        }

        /// Only what Seek unpacked itself; a folder of yours is left alone.
        public static void Discard(string folder)
        {
            if (folder != null && Path.GetFullPath(folder).StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                try { Directory.Delete(folder, true); } catch (Exception) { }
        }

        public static async Task Add(CoreWebView2Profile profile, Offer o)
        {
            var got = await profile.AddBrowserExtensionAsync(o.Folder);
            var m = Seek.Store.Read(File.ReadAllText(Path.Combine(o.Folder, "manifest.json"))) as Dictionary<string, object>;
            string popup = null;
            foreach (var k in new[] { "action", "browser_action" })
            {
                var a = m.ContainsKey(k) ? m[k] as Dictionary<string, object> : null;
                if (a != null && a.ContainsKey("default_popup")) popup = a["default_popup"] as string;
            }
            var before = App.Store.Extensions.Where(x => x.id == got.Id && x.folder != o.Folder).Select(x => x.folder).ToList();
            App.Store.Extensions.RemoveAll(x => x.id == got.Id);
            App.Store.Extensions.Add(new Added { id = got.Id, name = got.Name, folder = o.Folder, popup = popup });
            App.Store.Save(false); // written down before the one it replaces is gone
            foreach (var old in before) Discard(old);
        }

        public static async Task Act(CoreWebView2Profile profile, string id, string what)
        {
            var x = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Id == id);
            if (x == null) return;
            if (what == "toggle") { await x.EnableAsync(!x.IsEnabled); return; }
            if (what != "remove") return;
            await x.RemoveAsync();
            var a = App.Store.Extensions.FirstOrDefault(e => e.id == id);
            App.Store.Extensions.RemoveAll(e => e.id == id);
            App.Store.Touch();
            if (a != null) Discard(a.folder);
        }
    }

    /// Checks that a store package was signed by the extension it says it is.
    static class Crx
    {
        static IEnumerable<KeyValuePair<int, byte[]>> Fields(byte[] b)
        {
            int i = 0;
            Func<long> varint = () => { long v = 0; int s = 0; while (true) { var c = b[i++]; v |= (long)(c & 127) << s; if (c < 128) return v; s += 7; } };
            while (i < b.Length)
            {
                var tag = varint();
                if ((tag & 7) != 2) throw new Exception("That package can't be read.");
                var n = (int)varint();
                var part = new byte[n]; Buffer.BlockCopy(b, i, part, 0, n); i += n;
                yield return new KeyValuePair<int, byte[]>((int)(tag >> 3), part);
            }
        }

        /// The package inside is written to a file of its own as it is checked; it is only good if this returns.
        public static void Verify(string file, string id, string inside, out byte[] key)
        {
            using (var crx = File.OpenRead(file))
            {
                var top = new byte[12];
                if (crx.Read(top, 0, 12) < 12 || Encoding.ASCII.GetString(top, 0, 4) != "Cr24" || BitConverter.ToInt32(top, 4) != 3) throw new Exception("The store sent something that isn't an extension.");
                var size = BitConverter.ToInt32(top, 8);
                if (size < 0 || size > crx.Length - 12) throw new Exception("That package can't be read.");
                var head = new byte[size];
                for (int at = 0, n; at < size; at += n) if ((n = crx.Read(head, at, size - at)) <= 0) throw new Exception("That package can't be read.");
                var fields = Fields(head).ToList();
                var signed = fields.First(f => f.Key == 10000).Value;
                using (var sha = SHA256.Create())
                using (var whole = SHA256.Create())
                foreach (var proof in fields.Where(f => f.Key == 2))
                {
                    var p = Fields(proof.Value).ToList();
                    var pub = p.First(f => f.Key == 1).Value;
                    var named = string.Concat(sha.ComputeHash(pub).Take(16).Select(x => "" + (char)('a' + (x >> 4)) + (char)('a' + (x & 15))));
                    if (named != id) continue;
                    foreach (var b in new[] { Encoding.ASCII.GetBytes("CRX3 SignedData\0"), BitConverter.GetBytes(signed.Length), signed }) whole.TransformBlock(b, 0, b.Length, null, 0);
                    using (var to = File.Create(inside))
                    {
                        var part = new byte[1 << 20]; int n;
                        while ((n = crx.Read(part, 0, part.Length)) > 0) { whole.TransformBlock(part, 0, n, null, 0); to.Write(part, 0, n); }
                    }
                    whole.TransformFinalBlock(new byte[0], 0, 0);
                    using (var rsa = RSA.Create())
                    {
                        rsa.ImportParameters(PublicKey(pub));
                        if (!rsa.VerifyHash(whole.Hash, p.First(f => f.Key == 2).Value, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) break;
                    }
                    key = pub;
                    return;
                }
            }
            throw new Exception("That package isn't signed by the extension it says it is.");
        }

        static RSAParameters PublicKey(byte[] der)
        {
            int i = 0;
            Func<int, int> open = tag =>
            {
                if (der[i++] != tag) throw new Exception("That package's key can't be read.");
                int n = der[i++];
                if (n > 127) { var c = n & 127; n = 0; while (c-- > 0) n = n << 8 | der[i++]; }
                return n;
            };
            open(0x30); var alg = open(0x30); i += alg; open(0x03); i++; open(0x30);
            Func<byte[]> number = () => { var n = open(0x02); var v = der.Skip(i).Take(n).SkipWhile(x => x == 0).ToArray(); i += n; return v; };
            return new RSAParameters { Modulus = number(), Exponent = number() };
        }
    }

    static class Bring
    {
        static readonly string[][] from = {
            new[] { "Chrome", @"Google\Chrome\User Data" }, new[] { "Edge", @"Microsoft\Edge\User Data" },
            new[] { "Brave", @"BraveSoftware\Brave-Browser\User Data" }, new[] { "Vivaldi", @"Vivaldi\User Data" } };

        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static IEnumerable<string> Files(string[] b)
        {
            var root = Path.Combine(Local, b[1]);
            if (!Directory.Exists(root)) return new string[0];
            return Directory.GetDirectories(root).Where(d => Regex.IsMatch(Path.GetFileName(d), @"^(Default|Profile \d+)$")).Select(d => Path.Combine(d, "Bookmarks")).Where(File.Exists);
        }
        public static List<string> Browsers { get { return from.Where(b => Files(b).Any()).Select(b => b[0]).ToList(); } }

        public static int Bookmarks(string name)
        {
            var n = 0;
            var b = from.FirstOrDefault(x => x[0] == name);
            if (b == null) return 0;
            var had = new HashSet<string>(App.Store.Bookmarks.Select(x => x.url));
            Action<object> walk = null;
            walk = o =>
            {
                var d = o as Dictionary<string, object>;
                if (d == null) return;
                object url, kids, title;
                if (d.TryGetValue("url", out url) && Address.IsWeb(url as string) && had.Add((string)url))
                {
                    d.TryGetValue("name", out title);
                    App.Store.Bookmarks.Add(new Bookmark { id = Store.NewId(), title = title as string ?? "", url = (string)url }); n++;
                }
                if (d.TryGetValue("children", out kids) && kids is object[]) foreach (var k in (object[])kids) walk(k);
            };
            foreach (var f in Files(b))
                try { foreach (var r in ((Dictionary<string, object>)((Dictionary<string, object>)Store.Read(File.ReadAllText(f)))["roots"]).Values) walk(r); }
                catch (Exception x) { App.Log(x); }
            App.Store.Touch();
            return n;
        }
    }
}
