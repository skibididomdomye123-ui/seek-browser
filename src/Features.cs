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
    /// The ad blocker. Only requests to the hosts below are ever handed to Seek; the rest never leave the engine.
    static class Shield
    {
        static readonly HashSet<string> hosts = new HashSet<string>(App.Resource("blocked.txt")
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).Where(l => l != "" && l[0] != '#'));

        public const string Cosmetic = "ins.adsbygoogle,[id^=\"google_ads_iframe\"],[id^=\"div-gpt-ad\"],[id^=\"taboola-\"],.OUTBRAIN,.trc_rbox_container,amp-ad{display:none!important}\n";

        public static void Watch(CoreWebView2 core)
        {
            foreach (var h in hosts)
                core.AddWebResourceRequestedFilter("*://*" + h + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        }

        public static bool Listed(string host)
        {
            while (host != "")
            {
                if (hosts.Contains(host)) return true;
                var dot = host.IndexOf('.');
                host = dot < 0 ? "" : host.Substring(dot + 1);
            }
            return false;
        }

        public static EventHandler<CoreWebView2WebResourceRequestedEventArgs> Check(Tab tab)
        {
            return (s, e) =>
            {
                if (!App.Store.Prefs.block) return;
                Uri u;
                if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out u)) return;
                var page = Address.Host(tab.Nav);
                var host = u.Host.ToLowerInvariant();
                // Third parties only: a listed site you go to yourself opens.
                if (e.ResourceContext == CoreWebView2WebResourceContext.Document && e.RequestedSourceKind == CoreWebView2WebResourceRequestSourceKinds.Document && e.Request.Uri == tab.Nav) return;
                if (!Listed(host) || Address.Site(host) == Address.Site(page) || App.Store.Paused.Contains(page)) return;
                e.Response = App.Env.CreateWebResourceResponse(null, 403, "Blocked", "");
                tab.Blocked++;
                tab.Window.Push();
            };
        }
    }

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
        public static string Wear()
        {
            var s = App.Store; var sites = new Dictionary<string, string>();
            foreach (var h in s.Hidden) sites[h.Key] = string.Concat(h.Value.Select(v => v.selector + "{display:none!important}\n"));
            foreach (var h in s.Styles) sites[h.Key] = (sites.ContainsKey(h.Key) ? sites[h.Key] : "") + h.Value;
            return wear.Replace("__SITES__", Store.Write(sites)).Replace("__ALL__", Store.Write(s.Prefs.block ? Shield.Cosmetic : "")).Replace("__PAUSED__", Store.Write(s.Paused));
        }
        /// On the Chrome Web Store its own button asks an engine that always says no; here it asks Seek.
        public const string Shop = "\n;(()=>{if(location.host!=='chromewebstore.google.com'||top!==self)return;const p=window.chrome&&chrome.webstorePrivate,w=window.chrome&&chrome.webview;if(!p||!w)return;const say=w.postMessage.bind(w);p.beginInstallWithManifest3=(d,done)=>{say({seek:'install',id:String(d&&d.id)});if(done)setTimeout(()=>done('user_cancelled'));return Promise.resolve('user_cancelled')}})()";
        public static string Reader(bool dark) { return reader.Replace("__DARK__", dark ? "true" : "false"); }
        public static string Hide { get { return hide; } }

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

        static void Ended(string id)
        {
            CoreWebView2Controller page;
            if (!from.TryGetValue(id, out page)) return;
            from.Remove(id);
            if (!from.ContainsValue(page) && kept.Remove(page)) attic.BeginInvoke((Action)(() => { try { page.Close(); } catch (Exception) { } }));
        }

        public static void Start(Tab tab, CoreWebView2Controller page, CoreWebView2DownloadStartingEventArgs e)
        {
            var window = tab.Window;
            e.Handled = true;
            var op = e.DownloadOperation;
            // An extension on its way to an engine that doesn't take them from the store: Seek fetches it itself.
            var shop = e.ResultFilePath.EndsWith(".crx", StringComparison.OrdinalIgnoreCase) ? Regex.Match(op.Uri, "[?&]x=id(?:%3D|=)([a-p]{32})", RegexOptions.IgnoreCase) : Match.Empty;
            if (shop.Success) { e.Cancel = true; window.BeginInvoke((Action)(() => window.Install(shop.Groups[1].Value))); return; }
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
                l.state = op.State == CoreWebView2DownloadState.Completed ? "done" : op.State == CoreWebView2DownloadState.Interrupted ? "stopped" : "going";
                if (l.state != "going" && going.Remove(l.id)) { tab.Fetching--; Ended(l.id); }
                if (l.state == "done" && !window.IsDisposed) window.Toast(L.F("{0} is in Downloads", l.name));
                App.Everyone(w => w.DownloadMoved()); App.Store.Touch();
            };
            window.Toast(L.F("Downloading {0}", l.name));
            App.Everyone(w => w.DownloadMoved());
        }

        public static int Busy { get { return going.Count; } }
        /// With the last private tab goes the list of what came in through them. The files stay.
        public static void Forget() { if (App.Store.Loot.RemoveAll(l => l.priv && l.state != "going") > 0) App.Everyone(w => w.Push()); }

        public static double? Progress
        {
            get
            {
                var l = App.Store.Loot.Where(x => going.ContainsKey(x.id)).ToList();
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
