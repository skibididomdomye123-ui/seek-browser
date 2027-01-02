using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Seek
{
    public class Prefs
    {
        public string look = "system";
        public string engine = "google";
        public string customEngine = "";
        public bool suggest = false;
        public bool sidebar = true;
        public int width = 232;
        public bool fold = false;
        public string glyph = "icons";
        public bool block = true;
        public bool meter = true;
        public bool sleep = true;
        public string pace = "normal";
        public bool autoFloat = true;
        public bool lean = false;
        public string start = "new"; // or "tabs": the ones that were open last time
        public int readSize = 18;
        public string readTone = "auto";
        public string language = "system";
        public bool fill = true;
        public int keep = 0; // pages kept loaded; 0 is as many as this PC has room for
    }
    public class Space { public string id; public string name; public string color; }
    public class Bookmark { public string id; public string title; public string url; }
    public class Visit { public string url; public string title; public int n; public double at; }
    public class Veil { public string selector; public string label; }
    public class Shortcut { public string word; public string url; }
    public class Loot { public string id; public string name; public string path; public string url; public string state; public double at; public long got; public long total; public bool priv; }
    public class Added { public string id; public string name; public string folder; public string popup; }
    public class SavedTab { public string url; public string title; public string name; public string space; public string home; public bool pinned; public bool active;
        // For having it back the same day; not written down.
        [ScriptIgnore] public List<string> trail; [ScriptIgnore] public double y; [ScriptIgnore] public int place; }
    public class SavedWindow { public List<SavedTab> tabs = new List<SavedTab>(); public string space; public int x, y, w, h; public bool max; }
    public class Session { public List<SavedWindow> windows = new List<SavedWindow>(); public List<SavedTab> closed = new List<SavedTab>(); }

    /// Everything Seek keeps, as small JSON files in its own folder.
    class Store
    {
        public readonly Prefs Prefs;
        public readonly Session Session;
        public readonly List<Space> Spaces;
        public readonly List<Bookmark> Bookmarks;
        public Dictionary<string, Visit> History { get { return history.Result; } }
        public readonly Dictionary<string, List<Veil>> Hidden;
        public readonly Dictionary<string, string> Styles;
        public readonly Dictionary<string, double> Zoom;
        public Dictionary<string, string> Icons { get { return icons.Result; } }
        // The two that grow are read and written away from the window, and only when they changed.
        readonly Task<Dictionary<string, Visit>> history; readonly Task<Dictionary<string, string>> icons;
        public bool HistoryMoved, IconsMoved;
        bool forgetting;
        Task writing = Task.FromResult(0);
        public readonly List<string> Paused, Darkened, Awake;
        public readonly List<Shortcut> Shortcuts;
        public readonly Dictionary<string, string> Keys; // by command, where they were changed
        public readonly List<Loot> Loot;
        public readonly List<Added> Extensions;

        readonly string dir;
        readonly Dictionary<string, string> written = new Dictionary<string, string>();
        readonly Timer timer = new Timer { Interval = 1200 };

        public Store(string folder)
        {
            dir = folder;
            First = !File.Exists(Path.Combine(dir, "prefs.json")) && !File.Exists(Path.Combine(dir, "prefs.json.old"));
            history = Task.Run(() => Load("history", () => new List<Visit>(), false).Where(v => v.url != null).GroupBy(v => v.url).ToDictionary(g => g.Key, g => g.First()));
            icons = Task.Run(() => Load("icons", () => new Dictionary<string, string>(), false));
            Prefs = Load("prefs", () => new Prefs());
            Session = Load("session", () => new Session());
            Spaces = Load("spaces", () => new List<Space>());
            if (Spaces.Count == 0) Spaces.Add(new Space { id = NewId(), name = "Home", color = "" });
            Bookmarks = Load("bookmarks", () => new List<Bookmark>());
            Hidden = Load("hidden", () => new Dictionary<string, List<Veil>>());
            Styles = Load("styles", () => new Dictionary<string, string>());
            Zoom = Load("zoom", () => new Dictionary<string, double>());
            Paused = Load("paused", () => new List<string>());
            Darkened = Load("darkened", () => new List<string>());
            Awake = Load("awake", () => new List<string>());
            Shortcuts = Load("shortcuts", () => new List<Shortcut> {
                new Shortcut { word = "w", url = "https://en.wikipedia.org/w/index.php?search=%s" },
                new Shortcut { word = "yt", url = "https://www.youtube.com/results?search_query=%s" },
                new Shortcut { word = "gh", url = "https://github.com/search?q=%s" } });
            Keys = Load("keys", () => new Dictionary<string, string>());
            Loot = Load("downloads", () => new List<Loot>());
            foreach (var l in Loot) if (l.state == "going") l.state = "stopped";
            Extensions = Load("extensions", () => new List<Added>());
            timer.Tick += (s, e) => { timer.Stop(); Save(false); };
        }

        public static string NewId() { return Guid.NewGuid().ToString("N").Substring(0, 12); }
        public static double Now { get { return (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds; } }
        static JavaScriptSerializer Json { get { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 }; } }
        public static string Write(object o) { return Json.Serialize(o); }
        public static object Read(string s) { return Json.DeserializeObject(s); }

        T Load<T>(string name, Func<T> fresh, bool remember = true) where T : class
        {
            var path = Path.Combine(dir, name + ".json");
            foreach (var p in new[] { path, path + ".old" })
                try
                {
                    if (!File.Exists(p)) continue;
                    var text = File.ReadAllText(p, Encoding.UTF8);
                    var got = Json.Deserialize<T>(text);
                    if (got != null) { if (remember && p == path) written[name] = text; return got; }
                }
                catch (Exception x) { App.Log(x); }
            return fresh();
        }

        void Keep(string name, object what)
        {
            var text = Write(what);
            string had;
            if (written.TryGetValue(name, out had) && had == text) return;
            if (Put(name, text)) written[name] = text;
        }

        bool Put(string name, string text)
        {
            var path = Path.Combine(dir, name + ".json");
            try
            {
                // Written beside and swapped in, so a crash never leaves half a file.
                File.WriteAllText(path + ".new", text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(path + ".new", path, path + ".old"); else File.Move(path + ".new", path);
                return true;
            }
            catch (Exception x) { App.Log(x); return false; }
        }

        /// Nothing was ever kept here: Seek has only just been installed.
        public bool First;
        public void Touch() { if (!timer.Enabled) timer.Start(); }

        /// The small files at once; the big two in the background, or waited for when Seek is closing.
        public void Save(bool last)
        {
            if (App.Windows.Count > 0 && !App.Ending) { Session.windows = App.Windows.Select(w => w.Saved()).ToList(); Session.closed = Window.AllShut(); }
            Keep("session", Session); Keep("prefs", Prefs); Keep("spaces", Spaces); Keep("bookmarks", Bookmarks);
            Keep("hidden", Hidden); Keep("styles", Styles); Keep("zoom", Zoom);
            Keep("paused", Paused); Keep("darkened", Darkened); Keep("awake", Awake);
            Keep("shortcuts", Shortcuts); Keep("keys", Keys); Keep("downloads", Loot.Where(l => !l.priv).Take(200).ToList()); Keep("extensions", Extensions);
            if (!HistoryMoved && !IconsMoved) { if (last) writing.Wait(5000); return; }
            Visit[] places = null; Dictionary<string, string> marks = null;
            if (HistoryMoved)
            {
                if (History.Count > 9000) foreach (var old in History.Values.OrderByDescending(v => v.at).Skip(8000).ToList()) History.Remove(old.url);
                places = History.Values.Select(v => new Visit { url = v.url, title = v.title, n = v.n, at = v.at }).ToArray();
            }
            if (IconsMoved)
            {
                if (Icons.Count > 600)
                {
                    var kept = new HashSet<string>(History.Values.OrderByDescending(v => v.at).Select(v => Address.Host(v.url)).Concat(Bookmarks.Select(b => Address.Host(b.url))).Distinct().Take(400));
                    foreach (var h in Icons.Keys.Where(h => !kept.Contains(h)).ToList()) Icons.Remove(h);
                }
                marks = new Dictionary<string, string>(Icons);
            }
            HistoryMoved = IconsMoved = false;
            var forget = forgetting; forgetting = false;
            writing = writing.ContinueWith(_ =>
            {
                if (places != null && !Put("history", Write(places.OrderByDescending(v => v.at).Take(8000).ToList()))) HistoryMoved = true;
                if (marks != null && !Put("icons", Write(marks))) IconsMoved = true;
                if (forget) foreach (var n in new[] { "history", "icons", "downloads", "session" }) try { File.Delete(Path.Combine(dir, n + ".json.old")); } catch (Exception x) { App.Log(x); }
            }, TaskScheduler.Default);
            if (last) writing.Wait(5000);
        }

        /// The icons for these sites that a page of Seek's hasn't been given yet.
        public Dictionary<string, string> Fresh(IEnumerable<string> hosts, HashSet<string> had)
        {
            var d = new Dictionary<string, string>(); string data;
            if (hosts != null) foreach (var h in hosts) if (!string.IsNullOrEmpty(h) && !had.Contains(h) && Icons.TryGetValue(h, out data)) { had.Add(h); d[h] = data; }
            return d;
        }

        /// Where you have been, from everywhere Seek notes it, and from the copies it keeps in case of a crash.
        public void Forget()
        {
            History.Clear(); Window.ForgetOften();
            var stay = new HashSet<string>(Bookmarks.Select(b => Address.Host(b.url)));
            foreach (var h in Icons.Keys.Where(h => !stay.Contains(h)).ToList()) Icons.Remove(h);
            Loot.RemoveAll(l => l.state != "going");
            HistoryMoved = IconsMoved = forgetting = true;
            Save(false);
        }

        public void Visited(string url, string title, bool count)
        {
            if (!Address.IsWeb(url)) return;
            Visit v;
            if (!History.TryGetValue(url, out v)) { if (!count) return; History[url] = v = new Visit { url = url }; }
            HistoryMoved = true;
            if (!string.IsNullOrWhiteSpace(title)) v.title = title;
            if (count) { v.n++; v.at = Now; }
            Touch();
        }
    }

    static class Address
    {
        public static readonly Dictionary<string, string[]> Engines = new Dictionary<string, string[]> {
            // name, search, suggestions
            { "google", new[] { "Google", "https://www.google.com/search?q=%s", "https://suggestqueries.google.com/complete/search?client=firefox&q=%s" } },
            { "duckduckgo", new[] { "DuckDuckGo", "https://duckduckgo.com/?q=%s", "https://duckduckgo.com/ac/?type=list&q=%s" } },
            { "bing", new[] { "Bing", "https://www.bing.com/search?q=%s", "https://api.bing.com/osjson.aspx?query=%s" } },
            { "ecosia", new[] { "Ecosia", "https://www.ecosia.org/search?q=%s", "https://ac.ecosia.org/autocomplete?type=list&q=%s" } },
            { "startpage", new[] { "Startpage", "https://www.startpage.com/sp/search?query=%s", null } },
            { "kagi", new[] { "Kagi", "https://kagi.com/search?q=%s", null } },
            { "brave", new[] { "Brave Search", "https://search.brave.com/search?q=%s", "https://search.brave.com/api/suggest?q=%s" } },
            { "qwant", new[] { "Qwant", "https://www.qwant.com/?q=%s", null } },
            { "custom", new[] { "Custom", "", null } },
        };

        public static string EngineName { get { string[] e; return Engines.TryGetValue(App.Store.Prefs.engine, out e) ? e[0] : "Google"; } }

        public static string Search(string words)
        {
            var p = App.Store.Prefs;
            string[] e;
            var template = Engines.TryGetValue(p.engine, out e) ? e[1] : Engines["google"][1];
            if (p.engine == "custom") template = Template(p.customEngine) ?? Engines["google"][1];
            return template.Replace("%s", Uri.EscapeDataString(words));
        }

        /// A search address as people bring it; null when it isn't one.
        public static string Template(string t)
        {
            t = (t ?? "").Trim().Replace("{searchTerms}", "%s");
            if (t == "") return null;
            if (!t.Contains("://")) t = "https://" + t;
            Uri u;
            return t.Contains("%s") && Uri.TryCreate(t.Replace("%s", "x"), UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http") ? t : null;
        }

        /// The address in what was typed, or null when it is words to search for.
        public static string ToUrl(string text)
        {
            text = (text ?? "").Trim();
            if (text == "" || Regex.IsMatch(text, @"^(javascript|vbscript):", RegexOptions.IgnoreCase)) return null;
            if (IsSetup(text)) return "seek://setup";
            Uri u;
            if (Regex.IsMatch(text, @"^(https?|file|chrome-extension|extension|ftp)://", RegexOptions.IgnoreCase) || Regex.IsMatch(text, @"^(about:blank|edge://|view-source:|mailto:)", RegexOptions.IgnoreCase))
                return !text.Contains(" ") || text.StartsWith("file", StringComparison.OrdinalIgnoreCase) ? text : Uri.TryCreate(text, UriKind.Absolute, out u) ? u.AbsoluteUri : null;
            if (Regex.IsMatch(text, @"^[a-zA-Z]:\\")) return Uri.TryCreate(text, UriKind.Absolute, out u) ? u.AbsoluteUri : null;
            if (Regex.IsMatch(text, @"\s")) return null;
            if (Regex.IsMatch(text, @"^(localhost|127\.0\.0\.1|\[::1\]|[\w-]+\.localhost)(:\d+)?([/?#].*)?$", RegexOptions.IgnoreCase)) return "http://" + text;
            if (Regex.IsMatch(text, @"^\d{1,3}(\.\d{1,3}){3}(:\d+)?([/?#].*)?$")) return "http://" + text;
            if (text.Contains("@")) return null;
            // node.js, notes.txt: names of things people look up, and no such endings on the web.
            if (Regex.IsMatch(text, @"^[^/:?#]+\.(js|jsx|tsx|mjs|css|scss|html?|json|xml|ya?ml|txt|csv|pdf|docx?|xlsx?|pptx?|png|jpe?g|gif|svg|webp|mp3|mp4|wav|mkv|exe|dll|msi|bat|cpp|hpp|php|sql|ini|cfg|log|bak|iso|rar|7z|asp|aspx|jsp|vue|lua)$", RegexOptions.IgnoreCase)) return null;
            if (Regex.IsMatch(text, @"^[\p{L}\p{N}_-]+(\.[\p{L}\p{N}_-]+)*\.\p{L}{2,}\.?(:\d+)?([/?#].*)?$") || Regex.IsMatch(text, @"^([\w-]+\.)+xn--[\w-]+([/?#:].*)?$"))
                return "https://" + text;
            return null;
        }

        public static string Go(string text)
        {
            text = (text ?? "").Trim();
            if (text == "") return null;
            var cut = text.IndexOf(' ');
            if (cut > 0)
            {
                var s = App.Store.Shortcuts.FirstOrDefault(k => string.Equals(k.word, text.Substring(0, cut), StringComparison.OrdinalIgnoreCase));
                if (s != null) return s.url.Replace("%s", Uri.EscapeDataString(text.Substring(cut + 1).Trim()));
            }
            return ToUrl(text) ?? Search(text);
        }

        public static bool IsSetup(string url) { return url != null && url.TrimEnd('/').Equals("seek://setup", StringComparison.OrdinalIgnoreCase); }
        public static bool IsWeb(string url) { return url != null && (url.StartsWith("http://") || url.StartsWith("https://")); }

        public static string Host(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out u)) return "";
            var h = u.Host.ToLowerInvariant();
            return h.StartsWith("www.") ? h.Substring(4) : h;
        }

        /// The site a host belongs to: bbc.co.uk for news.bbc.co.uk.
        public static string Site(string host)
        {
            var p = host.Split('.');
            if (p.Length <= 2 || Regex.IsMatch(host, @"^[\d.]+$")) return host;
            var two = p[p.Length - 1].Length == 2 && Regex.IsMatch(p[p.Length - 2], "^(co|com|net|org|gov|edu|ac|gob|or|ne|go)$");
            return string.Join(".", p.Skip(p.Length - (two ? 3 : 2)));
        }
    }

    static class Tint
    {
        public static Color Frame(string hex, bool dark)
        {
            var b = dark ? 0.075 : 0.955;
            if (string.IsNullOrEmpty(hex)) return Grey(b);
            Color c;
            try { c = ColorTranslator.FromHtml(hex); } catch (Exception) { return Grey(b); }
            var k = dark ? 0.24 : 0.42;
            Func<double, int> mix = v => (int)Math.Round(255 * (b * (1 - k)) + v * k);
            return Color.FromArgb(mix(c.R), mix(c.G), mix(c.B));
        }
        static Color Grey(double v) { var n = (int)Math.Round(v * 255); return Color.FromArgb(n, n, n); }
        public static string Hex(Color c) { return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2"); }
    }
}
