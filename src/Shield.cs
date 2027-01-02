using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace Seek
{
    /// The ad blocker. The rules are handed to the engine, as a little extension written here, and the engine
    /// stops what they name by itself: Seek is asked nothing while a page loads. Its own short list is always
    /// there; EasyList and EasyPrivacy are fetched from their makers and put beside it. Extensions don't run in
    /// private tabs, so there Seek looks at requests to its own list itself.
    static class Shield
    {
        const string Called = "Seek Shields";
        static readonly string[] hosts = App.Resource("blocked.txt").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).Where(l => l != "" && l[0] != '#').ToArray();
        static readonly HashSet<string> listed = new HashSet<string>(hosts);
        static string Folder { get { return Path.Combine(App.DataDir, "Shields"); } }
        static string In(string file) { return Path.Combine(Folder, file); }

        // Where the lists come from; a test puts its own place here, or "off".
        static readonly string from = Environment.GetEnvironmentVariable("SEEK_LISTS") ?? "https://easylist.to/easylist/";
        static readonly TimeSpan age = TimeSpan.FromDays(4);

        public const string Cosmetic = "ins.adsbygoogle,[id^=\"google_ads_iframe\"],[id^=\"div-gpt-ad\"],[id^=\"taboola-\"],.OUTBRAIN,.trc_rbox_container,amp-ad,.adsbox,.textads,.banner-ads,.banner_ads,.afs_ads,.ad-zone,.ad-space{display:none!important}\n";

        static Task fitted; static bool without;

        /// Before a tab's first page: the rules are in place, or this tab is watched from here.
        public static async Task Guard(Tab tab, CoreWebView2 core)
        {
            if (!tab.Private)
            {
                if (fitted == null) fitted = Fit();
                Renew();
                await fitted;
                if (tab.Core != core) return; // closed meanwhile
                if (!without) { await Count(tab, core); return; }
            }
            core.WebResourceRequested += Check(tab);
            foreach (var h in hosts) core.AddWebResourceRequestedFilter("*://*" + h + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        }

        /// The engine notes in a page's log each thing it stopped. That is where the number on the shield comes from.
        static async Task Count(Tab tab, CoreWebView2 core)
        {
            try
            {
                core.GetDevToolsProtocolEventReceiver("Log.entryAdded").DevToolsProtocolEventReceived += (s, e) =>
                {
                    if (tab.Core != core || !e.ParameterObjectAsJson.Contains("ERR_BLOCKED_BY_CLIENT")) return;
                    tab.Blocked++; tab.Window.Push();
                };
                await core.CallDevToolsProtocolMethodAsync("Log.enable", "{}");
            }
            catch (Exception x) { App.Log(x); }
        }

        static bool Listed(string host)
        {
            while (host != "")
            {
                if (listed.Contains(host)) return true;
                var dot = host.IndexOf('.');
                host = dot < 0 ? "" : host.Substring(dot + 1);
            }
            return false;
        }

        static EventHandler<CoreWebView2WebResourceRequestedEventArgs> Check(Tab tab)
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
                // An answer saying no is still an answer, and a page can tell. Sent somewhere no request may go, it fails.
                e.Response = App.Env.CreateWebResourceResponse(null, 302, "Found", "Location: data:,");
                tab.Blocked++;
                tab.Window.Push();
            };
        }

        // ---- Handing the rules to the engine

        static Task turn = Task.CompletedTask;
        static Task Fit() { return turn = Next(turn); }

        /// The engine is asked through some tab's page, and answers nothing once that page is closed:
        /// then it is asked again through another.
        static async Task Next(Task before)
        {
            await before;
            while (true)
            {
                var t = App.Windows.SelectMany(w => w.Tabs).FirstOrDefault(x => x.Core != null && !x.Private);
                if (t == null) { fitted = null; return; } // the next tab sees to it
                var core = t.Core; var put = Put(core.Profile);
                while (!put.IsCompleted && t.Core == core) await Task.WhenAny(put, Task.Delay(100));
                if (put.IsCompleted && t.Core == core) return;
            }
        }

        static async Task Put(CoreWebView2Profile profile)
        {
            try
            {
                var have = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(x => x.Name == Called);
                if (!App.Store.Prefs.block) { if (have != null && have.IsEnabled) await have.EnableAsync(false); return; }
                var now = Stamp();
                if (have == null || !File.Exists(In("stamp")) || File.ReadAllText(In("stamp")) != now)
                {
                    Write();
                    have = await profile.AddBrowserExtensionAsync(Folder);
                    File.WriteAllText(In("stamp"), now);
                }
                if (!have.IsEnabled) await have.EnableAsync(true);
                without = false;
            }
            catch (Exception x) { App.Log(x); without = true; }
        }

        /// After the switch in Settings, or a site's own, was turned.
        public static Task Refit() { return fitted = Fit(); }

        static string Stamp()
        {
            return System.Windows.Forms.Application.ProductVersion + "|" + (File.Exists(In("lists.json")) ? File.GetLastWriteTimeUtc(In("lists.json")).Ticks : 0) + "|" + string.Join(",", App.Store.Paused.OrderBy(h => h, StringComparer.Ordinal));
        }

        static string Quote(string s) { return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }
        static string Array(IEnumerable<string> a) { return "[" + string.Join(",", a.Select(Quote)) + "]"; }

        static void Write()
        {
            Directory.CreateDirectory(Folder);
            var paused = App.Store.Paused.Where(h => Regex.IsMatch(h, "^[a-z0-9.-]+$")).ToList();
            File.WriteAllText(In("own.json"), "[{\"id\":1,\"priority\":10,\"action\":{\"type\":\"block\"},\"condition\":{\"domainType\":\"thirdParty\",\"requestDomains\":" + Array(hosts) + "}}]");
            File.WriteAllText(In("paused.json"), paused.Count == 0 ? "[]" : "[{\"id\":1,\"priority\":100,\"action\":{\"type\":\"allowAllRequests\"},\"condition\":{\"resourceTypes\":[\"main_frame\"],\"requestDomains\":" + Array(paused) + "}}]");
            var lists = File.Exists(In("lists.json")) && File.Exists(In("hide.css"));
            Func<string, string> set = id => "{\"id\":\"" + id + "\",\"enabled\":true,\"path\":\"" + id + ".json\"}";
            var plain = paused.Concat(lists && File.Exists(In("plain.txt")) ? File.ReadAllLines(In("plain.txt")) : new string[0]).Distinct().Select(h => "*://*." + h + "/*").ToList();
            File.WriteAllText(In("manifest.json"), "{\"manifest_version\":3,\"name\":\"" + Called + "\",\"version\":\"1\",\"permissions\":[\"declarativeNetRequest\"],\"host_permissions\":[\"<all_urls>\"]"
                + (lists ? ",\"content_scripts\":[{\"matches\":[\"http://*/*\",\"https://*/*\"]," + (plain.Count == 0 ? "" : "\"exclude_matches\":" + Array(plain) + ",") + "\"css\":[\"hide.css\"],\"run_at\":\"document_start\"}]" : "")
                + ",\"declarative_net_request\":{\"rule_resources\":[" + set("own") + "," + set("paused") + (lists ? "," + set("lists") : "") + "]}}");
        }

        // ---- The lists

        static bool renewing;
        static async void Renew()
        {
            if (from == "off" || renewing) return;
            renewing = true;
            await Task.Delay(4000); // whatever Seek was opened for comes first
            while (!App.Quitting)
            {
                try
                {
                    if (App.Store.Prefs.block && (!File.Exists(In("lists.json")) || DateTime.UtcNow - File.GetLastWriteTimeUtc(In("lists.json")) > age))
                    {
                        // Reading the lists takes a good deal of memory, and Windows never got all of it back from a
                        // Seek that went on running. So another one does it, and is gone with everything it took.
                        var took = App.Quitting ? null : helper = Process.Start(new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath, "--lists " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
                        if (took == null) return;
                        var code = await Task.Run(() => { took.WaitForExit(); return took.ExitCode; });
                        helper = null; took.Dispose();
                        if (code == 0 && !App.Quitting) { await Refit(); Ease.Stir(); }
                    }
                }
                catch (Exception x) { App.Log(x); }
                await Task.Delay(TimeSpan.FromMinutes(30));
            }
        }

        static volatile Process helper;
        public static void Stop() { var h = helper; try { if (h != null) h.Kill(); } catch (Exception) { } }

        /// That other Seek's whole life. It doesn't outlast the one that asked.
        public static bool Fetched(string asker)
        {
            try
            {
                var p = Process.GetProcessById(int.Parse(asker)); var hold = p.Handle;
                Task.Run(() => { p.WaitForExit(); Environment.Exit(1); });
                Task.Run(Fetch).Wait();
                return true;
            }
            catch (Exception x) { App.Log(x is AggregateException ? x.InnerException : x); return false; }
        }

        static async Task Fetch()
        {
            var all = new List<string>();
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) })
            {
                http.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");
                foreach (var name in new[] { "easylist.txt", "easyprivacy.txt" })
                {
                    var text = await http.GetStringAsync(from + name);
                    // A sign-in page of some hotel's network is no list.
                    if (!text.StartsWith("[Adblock") || text.Length < 200) throw new Exception("That was not a filter list: " + name);
                    all.AddRange(text.Split('\n'));
                }
            }
            string rules, hide; List<string> plain;
            Translate(all, out rules, out hide, out plain);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(In("hide.css"), hide);
            File.WriteAllLines(In("plain.txt"), plain);
            File.WriteAllText(In("lists.json"), rules); // last: with it there the others are too
        }

        static readonly Dictionary<string, string> kinds = new Dictionary<string, string> { { "script", "script" }, { "image", "image" }, { "stylesheet", "stylesheet" }, { "xmlhttprequest", "xmlhttprequest" }, { "subdocument", "sub_frame" }, { "ping", "ping" }, { "websocket", "websocket" }, { "media", "media" }, { "font", "font" }, { "object", "object" }, { "other", "other" } };

        /// From the lists' own way of writing to the engine's. What has no like there is left out.
        public static void Translate(IEnumerable<string> lines, out string rules, out string hide, out List<string> plain)
        {
            var any = new HashSet<string>(); var third = new HashSet<string>(); var bare = new HashSet<string>();
            var css = new StringBuilder(); var o = new StringBuilder("["); var id = 10;
            foreach (var raw in lines)
            {
                var l = raw.Trim();
                if (l == "" || l[0] == '!' || l[0] == '[') continue;
                if (l.StartsWith("##")) { if (l.IndexOfAny(new[] { '{', '}' }) < 0 && !l.Contains("/*")) css.Append(l, 2, l.Length - 2).Append("{display:none!important}\n"); continue; }
                if (l.Contains("##") || l.Contains("#@#") || l.Contains("#?#") || l.Contains("#$#")) continue; // for one site only
                var allow = l.StartsWith("@@"); if (allow) l = l.Substring(2);
                var opts = new string[0];
                var at = Regex.Match(l, @"\$(~?[a-z][a-z0-9-]*(=[^,]*)?(,~?[a-z][a-z0-9-]*(=[^,]*)?)*)$");
                if (at.Success) { opts = at.Groups[1].Value.Split(','); l = l.Substring(0, at.Index); }
                if (l.Length > 1 && l[0] == '/' && l[l.Length - 1] == '/') continue; // a regular expression
                var host = Regex.Match(l, @"^\|\|([a-z0-9-]+(\.[a-z0-9-]+)+)\^?$");
                if (allow && opts.Any(x => x == "generichide" || x == "elemhide")) { var h = Regex.Match(l, @"^\|\|([a-z0-9-]+(\.[a-z0-9-]+)+)[\^/]"); if (h.Success) bare.Add(h.Groups[1].Value); continue; }
                var yes = new List<string>(); var no = new List<string>(); var on = new List<string>(); var off = new List<string>();
                var party = ""; var skip = false; var whole = false; var typed = false; var strict = false; var strong = false;
                foreach (var x in opts)
                {
                    string kind; var not = x[0] == '~'; var k = not ? x.Substring(1) : x;
                    if (k == "third-party") party = not ? "firstParty" : "thirdParty";
                    else if (k == "match-case") strict = true;
                    else if (k == "important") strong = true;
                    else if (kinds.TryGetValue(k, out kind)) { if (not) no.Add(kind); else { yes.Add(kind); typed = true; } }
                    else if (k == "document" || k == "popup") { if (!not) { typed = true; whole |= k == "document" && allow; } }
                    else if (k.StartsWith("domain="))
                    {
                        foreach (var d in k.Substring(7).Split('|')) { var n = d.StartsWith("~"); var h = n ? d.Substring(1) : d; if (Regex.IsMatch(h, "^[a-z0-9.-]+$")) (n ? off : on).Add(h); else if (n) skip = true; } // an exception that can't be kept: better not stopped at all
                        if (on.Count == 0 && off.Count == 0) skip = true;
                    }
                    else skip = true;
                }
                if (skip || typed && yes.Count == 0 && !whole) continue;
                if (!allow && host.Success && opts.All(x => x == "third-party")) { (party == "" ? any : third).Add(host.Groups[1].Value); continue; }
                l = l.Trim('*');
                if (l.Any(c => c > 126 || c < 33) || l.StartsWith("||*") || l.Length < 3 && on.Count == 0) continue;
                if (o.Length > 1) o.Append(",\n");
                o.Append("{\"id\":").Append(id++).Append(",\"priority\":").Append((allow ? 20 : 10) + (strong ? 20 : 0)).Append(",\"action\":{\"type\":\"").Append(whole ? "allowAllRequests" : allow ? "allow" : "block").Append("\"},\"condition\":{");
                var c1 = new List<string>();
                if (l != "") c1.Add("\"urlFilter\":" + Quote(l));
                if (strict) c1.Add("\"isUrlFilterCaseSensitive\":true");
                if (party != "") c1.Add("\"domainType\":\"" + party + "\"");
                if (on.Count > 0) c1.Add("\"initiatorDomains\":" + Array(on.Distinct()));
                if (off.Count > 0) c1.Add("\"excludedInitiatorDomains\":" + Array(off.Distinct()));
                if (whole) c1.Add("\"resourceTypes\":[\"main_frame\",\"sub_frame\"]");
                else if (yes.Count > 0) c1.Add("\"resourceTypes\":" + Array(yes.Distinct()));
                else if (no.Count > 0) c1.Add("\"excludedResourceTypes\":" + Array(no.Concat(new[] { "main_frame" }).Distinct()));
                o.Append(string.Join(",", c1)).Append("}}");
            }
            var n1 = 1;
            foreach (var s in new[] { any, third })
                if (s.Count > 0) o.Append(o.Length > 1 ? ",\n" : "").Append("{\"id\":").Append(n1++).Append(",\"priority\":10,\"action\":{\"type\":\"block\"},\"condition\":{").Append(s == third ? "\"domainType\":\"thirdParty\"," : "").Append("\"requestDomains\":").Append(Array(s)).Append("}}");
            rules = o.Append("]").ToString(); hide = css.ToString(); plain = bare.ToList();
        }
    }

    /// What Seek and its engine are using between them, for the corner of the column and the memory panel.
    static class Meter
    {
        static System.Windows.Forms.Timer clock;
        static Dictionary<int, double> had = new Dictionary<int, double>(); static double then;
        /// Share of the whole processor, by process, over the last moment.
        public static Dictionary<int, double> Busy = new Dictionary<int, double>();
        public static long Total; public static double Load;
        static readonly int own = System.Diagnostics.Process.GetCurrentProcess().Id;

        public static void Begin()
        {
            clock = new System.Windows.Forms.Timer { Interval = 2000 };
            clock.Tick += (s, e) => { try { Look(); } catch (Exception x) { App.Log(x); } };
            clock.Start();
        }

        static void Look()
        {
            // Nobody reads it behind another app, and looking costs a little too.
            if (App.Quitting || App.Env == null || !App.Store.Prefs.meter || !Native.Front || !App.Windows.Any(w => w.WindowState != System.Windows.Forms.FormWindowState.Minimized)) { had.Clear(); return; }
            var now = Store.Now; var next = new Dictionary<int, double>(); var busy = new Dictionary<int, double>(); long all = 0; double load = 0;
            foreach (var id in App.Env.GetProcessInfos().Select(p => p.ProcessId).Concat(new[] { own }))
            {
                long m; double ms; if (!Native.Use(id, out m, out ms)) continue;
                all += m; next[id] = ms; double before;
                if (had.TryGetValue(id, out before) && now > then) { var b = Math.Max(0, (ms - before) / (now - then) / Environment.ProcessorCount); busy[id] = b; load += b; }
            }
            var first = had.Count == 0;
            had = next; then = now; Busy = busy; Total = all; if (!first) Load = Math.Min(1, load);
            App.Everyone(w => w.Gauge());
        }
    }
}
