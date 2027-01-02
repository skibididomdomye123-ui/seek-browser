using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Seek
{
    partial class Window
    {
        static Extensions.Offer offer; // one at a time, whichever window asked

        /// Opens one of the lists, or Settings, or a card about the site. Called again, it redraws it.
        public async void Panels(string view)
        {
            try
            {
                var s = App.Store; var host = Active.SiteHost;
                switch (view)
                {
                    case "tabs": Over.Open("omni", new { tabs = true, glyph = s.Prefs.glyph }, 560); break;
                    case "find": if (Web) OpenFind(); break;
                    case "history":
                        Over.Open("list", new { what = view, title = "History", empty = "Nowhere yet.", clear = "Clear…", rows = s.History.Values.OrderByDescending(v => v.at).Take(600).Select(v => new { id = v.url, title = string.IsNullOrEmpty(v.title) ? v.url : v.title, sub = Address.Host(v.url), host = Address.Host(v.url), v.at }) }, 600, -1, -1, s.History.Values.OrderByDescending(v => v.at).Take(600).Select(v => Address.Host(v.url))); break;
                    case "bookmarks":
                        Over.Open("list", new { what = view, title = "Bookmarks", empty = "Ctrl+D keeps the page you're on.", clear = "Save to a file…", rows = s.Bookmarks.Select(b => new { b.id, b.title, sub = Address.Host(b.url), host = Address.Host(b.url) }) }, 600, -1, -1, s.Bookmarks.Select(b => Address.Host(b.url))); break;
                    case "memory": await ShowMemory(); break;
                    case "downloads":
                        Over.Open("list", new { what = view, title = "Downloads", empty = "Nothing downloaded yet.", clear = s.Loot.Any(l => l.state != "going") ? "Clear list" : null, rows = s.Loot.Select(l => new { l.id, title = l.name, ask = Downloads.Asks(l.id), sub = Downloads.Asks(l.id) ? L.T("Waiting for you: keep or delete?") : l.state == "going" ? (l.total > 0 ? L.F("{0} of {1}", Size(l.got), Size(l.total)) : Size(l.got)) : l.state == "done" ? Size(l.got) + " · " + Address.Host(l.url) : L.T("Stopped"), going = l.state == "going" && !Downloads.Asks(l.id), l.at, share = l.total > 0 ? l.got / (double)l.total : 0 }) }, 560); break;
                    case "hidden":
                        List<Veil> veils; if (!s.Hidden.TryGetValue(host, out veils)) veils = new List<Veil>();
                        Over.Open("list", new { what = view, title = L.F("Hidden on {0}", host == "" ? L.T("this page") : host), empty = "Nothing. Ctrl+Shift+H, then click what you don't want to see.", clear = veils.Count > 0 ? "Show all again" : null, rows = Enumerable.Reverse(veils).Select(v => new { id = v.selector, title = v.label, sub = v.selector }) }, 520); break;
                    case "style": string css; if (host != "") { s.Styles.TryGetValue(host, out css); Over.Open("style", new { host, css = css ?? "" }, 520); } break;
                    case "site":
                        if (host == "") break;
                        Over.Open("site", new { host, safe = Active.Url.StartsWith("https:"), blocked = Active.Blocked, on = s.Prefs.block && !s.Paused.Contains(host), all = s.Prefs.block, dark = s.Darkened.Contains(host), awake = s.Awake.Contains(host), hidden = s.Hidden.ContainsKey(host) ? s.Hidden[host].Count : 0, styled = s.Styles.ContainsKey(host), may = await Given(host), zoom = Active.Page == null ? 100 : Math.Round(Active.Page.ZoomFactor * 100) }, 320, App.Store.Prefs.sidebar ? 12 : -1, App.Store.Prefs.sidebar ? (int)(ClientSize.Height / Scale1) - 430 : -1); break;
                    case "clear": Over.Open("clear", new { }, 360); break;
                    case "extensions": await ShowExtensions(null); break;
                    case "settings": if (settings != null) settings.Draw(true); break;
                }
            }
            catch (Exception x) { App.Log(x); Toast(x.Message); }
        }

        /// What you have told a site it may or may not do.
        async Task<List<CoreWebView2PermissionSetting>> Allowed(string host)
        {
            if (Active == null || Active.Core == null) return new List<CoreWebView2PermissionSetting>();
            return (await Active.Core.Profile.GetNonDefaultPermissionSettingsAsync()).Where(p => Address.Host(p.PermissionOrigin) == host).ToList();
        }
        async Task<string> Given(string host) { return string.Join(", ", (await Allowed(host)).Select(p => Talk.Wish(p.PermissionKind) + ": " + L.T(p.PermissionState == CoreWebView2PermissionState.Allow ? "yes" : "no"))); }

        static string Size(long n) { return n < 1000 ? n + " B" : n < 1e6 ? (n / 1e3).ToString("0") + " KB" : n < 1e9 ? (n / 1e6).ToString("0.0") + " MB" : (n / 1e9).ToString("0.00") + " GB"; }

        /// Extensions live with the pages' profile, so a page has to exist to ask it.
        async Task<CoreWebView2Profile> Profile()
        {
            var t = App.Windows.SelectMany(w => w.Tabs).FirstOrDefault(x => x.Core != null && !x.Private);
            if (t != null) return t.Core.Profile;
            if (keeper == null)
            {
                keeper = new Host { Visible = false, Size = new System.Drawing.Size(10, 10) };
                Controls.Add(keeper);
                keeper.Page = await App.Env.CreateCoreWebView2ControllerAsync(keeper.Handle);
                keeper.Page.IsVisible = false;
            }
            return keeper.Page.CoreWebView2.Profile;
        }
        Host keeper;

        public const string Strong = "ddkjiahejlhfcafbddmgiahcphecmpfh"; // uBlock Origin Lite, in the Chrome Web Store

        /// What each tab takes, as Task Manager counts it. Tabs of one site can share a process, and then its size.
        async Task ShowMemory(bool again = false)
        {
            var parts = new Dictionary<string, double[]>();
            Action<string, int, long> part = (k, pid, n) => { double[] a; if (!parts.TryGetValue(k, out a)) parts[k] = a = new double[2]; double b; a[0] += n; if (Meter.Busy.TryGetValue(pid, out b)) a[1] += b; };
            var size = new Dictionary<uint, long>(); long rest = Native.Memory(System.Diagnostics.Process.GetCurrentProcess().Id);
            foreach (var p in await App.Env.GetProcessExtendedInfosAsync())
            {
                var n = Native.Memory(p.ProcessInfo.ProcessId); var mine = false;
                foreach (var f in p.AssociatedFrameInfos)
                {
                    var top = f; while (top.ParentFrameInfo != null) top = top.ParentFrameInfo;
                    if (!App.Windows.Any(w => w.Tabs.Any(t => t.Core != null && t.Core.FrameId == top.FrameId))) continue;
                    mine = true;
                    long had; size.TryGetValue(top.FrameId, out had);
                    if (counted.Add(p.ProcessInfo.ProcessId + "-" + top.FrameId)) size[top.FrameId] = had + n;
                }
                if (!mine) rest += n; else shared += n;
                var kind = p.ProcessInfo.Kind;
                part(mine ? "Web pages" : kind == CoreWebView2ProcessKind.Gpu ? "Graphics" : kind == CoreWebView2ProcessKind.Utility ? "Network, sound and storage" : kind == CoreWebView2ProcessKind.Renderer && p.AssociatedFrameInfos.Count == 0 ? "Extensions and spare" : "Seek and its engine", p.ProcessInfo.ProcessId, n);
            }
            var self = System.Diagnostics.Process.GetCurrentProcess().Id; part("Seek and its engine", self, Native.Memory(self));
            counted.Clear(); var all = rest + shared; shared = 0;
            Func<Tab, long> of = t => { long n; return t.Core != null && size.TryGetValue(t.Core.FrameId, out n) ? n : 0; };
            var tabs = Tabs.Where(t => !t.Blank).OrderByDescending(of).ToList();
            if (again && Over.What != "memory") return;
            var data = new
            {
                what = "memory", title = L.F("Memory: {0}", Size(all)), empty = "No pages are open.", clear = tabs.Any(t => t.Page != null && !Panes.Contains(t)) ? "Put the others to sleep" : null,
                parts = parts.OrderByDescending(x => x.Value[0]).Select(x => new { name = x.Key, mem = Size((long)x.Value[0]), cpu = App.Store.Prefs.meter ? Percent(x.Value[1]) : null }),
                rows = tabs.Select(t => new { id = t.Id, title = t.Label, sub = t.Asleep ? L.T("Asleep") : Size(of(t)), host = t.SiteHost, can = t.Page != null && !t.Private && !Panes.Contains(t) })
            };
            if (again) Over.Tell(new { t = "fresh", data, icons = Over.Icons(tabs.Select(t => t.SiteHost)) });
            else Over.Open("list", data, 520, -1, -1, tabs.Select(t => t.SiteHost));
        }
        bool watching;
        /// The figures move for as long as they are looked at.
        public async void Watch()
        {
            if (watching) return; watching = true;
            try { do { await Task.Delay(2000); if (Over.What == "memory") await ShowMemory(true); } while (Over.What == "memory" && !IsDisposed); }
            catch (Exception x) { App.Log(x); }
            watching = false;
        }
        readonly HashSet<string> counted = new HashSet<string>(); long shared;

        /// Every tab but those on show. One with something typed, or on a call, is left alone.
        public async void SleepRest()
        {
            var n = 0;
            foreach (var t in Tabs.Where(t => t.Page != null && !t.Private && !t.Audible && t.Fetching == 0 && !Panes.Contains(t)).ToList()) if (await t.Doze(false)) n++;
            Toast(n == 0 ? "No other tab can sleep now" : n == 1 ? "One tab is asleep" : L.F("{0} tabs are asleep", n)); Push();
        }

        async Task ShowExtensions(string note)
        {
            var all = await (await Profile()).GetBrowserExtensionsAsync();
            if (Extensions.Doing == null) Extensions.Sweep(offer, all.Select(x => x.Id).ToList());
            Over.Open("extensions", new
            {
                note, busy = Extensions.Doing, rows = all.Where(x => App.Store.Extensions.Any(a => a.id == x.Id)).Select(x => new { id = x.Id, title = x.Name, on = x.IsEnabled, popup = App.Store.Extensions.First(a => a.id == x.Id).popup != null }),
                offer = offer == null ? null : new { offer.Name, wants = offer.Wants }
            }, 520);
        }

        async Task Act(Dictionary<string, object> m)
        {
            var s = App.Store; var id = S(m, "id"); var host = Active.SiteHost; var act = S(m, "act");
            switch (S(m, "what"))
            {
                case "history":
                    if (act == "open") { Over.Shut(); OpenTab(id, true); }
                    else if (act == "remove") { s.History.Remove(id); s.HistoryMoved = true; s.Touch(); }
                    else if (act == "clear") Panels("clear");
                    break;
                case "bookmarks":
                    if (act == "clear") { Over.Shut(); ExportBookmarks(); break; }
                    var b = s.Bookmarks.FirstOrDefault(x => x.id == id);
                    if (b == null) break;
                    if (act == "open") { Over.Shut(); OpenTab(b.url, true); } else if (act == "remove") { s.Bookmarks.Remove(b); s.Touch(); Push(); }
                    break;
                case "closed": Over.Shut(); Reopen(Convert.ToInt32(id)); break;
                case "keys":
                    if (act == "record") Recording = id; else { s.Keys.Clear(); Command.Rekey(); s.Touch(); Push(); Panels("settings"); }
                    break;
                case "memory":
                    var mt = Tabs.FirstOrDefault(x => x.Id == id);
                    if (act == "open") { Over.Shut(); Show(mt); }
                    else if (act == "sleep" && mt != null) { if (!await mt.Doze(true)) Toast("That tab can't sleep"); Push(); await Task.Delay(400); await ShowMemory(); }
                    else if (act == "clear") { SleepRest(); await Task.Delay(700); await ShowMemory(); }
                    break;
                case "downloads": Downloads.Act(this, id, act); if (act != "open" && act != "folder") { Panels("downloads"); Push(); } break;
                case "hidden":
                    List<Veil> l;
                    if (act == "clear" && MessageBox.Show(this, L.F("Show everything you hid on {0} again? Seek then forgets it.", host), App.Name, MessageBoxButtons.YesNo) == DialogResult.Yes) { s.Hidden.Remove(host); s.Touch(); await Tab.Redress(); Panels("hidden"); break; }
                    if (act != "remove" || !s.Hidden.TryGetValue(host, out l)) break;
                    l.RemoveAll(v => v.selector == id); if (l.Count == 0) s.Hidden.Remove(host);
                    s.Touch(); await Tab.Redress(); break;
                case "style":
                    var css = S(m, "css") ?? "";
                    if (css.Trim() == "") s.Styles.Remove(host); else s.Styles[host] = css;
                    s.Touch(); await Tab.Redress(); break;
                case "site":
                    if (act == "block") { if (!s.Paused.Remove(host)) s.Paused.Add(host); s.Touch(); await Shield.Refit(); await Tab.Redress(); Reload(false); Push(); }
                    else if (act == "awake") { if (!s.Awake.Remove(host)) s.Awake.Add(host); s.Touch(); }
                    else if (act == "dark") Darken();
                    else if (act == "may") { foreach (var p in await Allowed(host)) await Active.Core.Profile.SetPermissionStateAsync(p.PermissionKind, p.PermissionOrigin, CoreWebView2PermissionState.Default); Over.Shut(); Toast("The site has to ask again"); }
                    else if (act == "data" && Active.Core != null)
                    {
                        var u = new Uri(Active.Url);
                        await Active.Core.CallDevToolsProtocolMethodAsync("Storage.clearDataForOrigin", Store.Write(new { origin = u.GetLeftPart(UriPartial.Authority), storageTypes = "all" }));
                        foreach (var c in await Active.Core.CookieManager.GetCookiesAsync(Active.Url)) Active.Core.CookieManager.DeleteCookie(c);
                        Over.Shut(); Toast("Cookies and data cleared"); Reload(false);
                    }
                    break;
                case "clear":
                    CoreWebView2BrowsingDataKinds kinds = 0;
                    if (Convert.ToBoolean(m["cookies"])) kinds |= CoreWebView2BrowsingDataKinds.AllSite;
                    if (Convert.ToBoolean(m["cache"])) kinds |= CoreWebView2BrowsingDataKinds.DiskCache;
                    if (Convert.ToBoolean(m["passwords"])) kinds |= CoreWebView2BrowsingDataKinds.PasswordAutosave | CoreWebView2BrowsingDataKinds.GeneralAutofill;
                    if (Convert.ToBoolean(m["history"])) { App.Everyone(w => w.shut.Clear()); s.Forget(); kinds |= CoreWebView2BrowsingDataKinds.BrowsingHistory | CoreWebView2BrowsingDataKinds.DownloadHistory; }
                    Over.Shut();
                    if (kinds != 0) await (await Profile()).ClearBrowsingDataAsync(kinds);
                    s.Touch(); Toast("Cleared"); break;
                case "shortcut":
                    if (act == "remove") s.Shortcuts.RemoveAll(k => k.word == id);
                    else
                    {
                        var word = Regex.Replace(S(m, "word") ?? "", @"\s", ""); var to = Address.Template(S(m, "url"));
                        if (word == "" || to == null) { Note(L.T("Give it a word, and an address with %s where the search goes.")); return; }
                        s.Shortcuts.RemoveAll(k => string.Equals(k.word, word, StringComparison.OrdinalIgnoreCase)); s.Shortcuts.Add(new Shortcut { word = word, url = to });
                    }
                    s.Touch(); Panels("settings"); break;
                case "import": var n = Bring.Bookmarks(id); Note(n == 0 ? L.F("Nothing new in {0}.", id) : L.F("{0} bookmarks brought over from {1}.", n, id)); Push(); break;
                case "editSpace": EditSpace(s.Spaces.FirstOrDefault(x => x.id == id)); break;
                case "open": Panels(id); break;
                case "extensions": await ActExtension(m, id, act); break;
                case "default": Defaults.Choose(); break;
                case "update": await ActUpdate(act); break;
            }
        }

        async Task ActExtension(Dictionary<string, object> m, string id, string act)
        {
            string note = null;
            try
            {
                if (act == "strong") { await Get(Strong); return; }
                else if (act == "update") { await Renew(); return; }
                else if (act == "fetch") { await Get(S(m, "link")); return; }
                else if (act == "folder")
                {
                    using (var d = new FolderBrowserDialog { Description = "The folder with the extension's manifest.json", ShowNewFolderButton = false })
                        if (d.ShowDialog(this) == DialogResult.OK) offer = Extensions.Look(d.SelectedPath, null);
                }
                else if (act == "no") { if (offer != null) Extensions.Discard(offer.Folder); offer = null; }
                else if (act == "add" && offer != null) { var o = offer; offer = null; Extensions.Doing = L.F("Adding {0}…", o.Name); try { await ShowExtensions(null); await Extensions.Add(await Profile(), o); } finally { Extensions.Doing = null; } note = L.F("{0} is added. Reload a page to see it there.", o.Name); }
                else if (act == "popup") { Popup(App.Store.Extensions.First(x => x.id == id)); return; }
                else await Extensions.Act(await Profile(), id, act);
            }
            catch (Exception x) { App.Log(x); note = L.T(x.Message); }
            await ShowExtensions(note); Push();
        }

        /// From the store's own button.
        public async void Install(string id) { try { if (!closing) await Get(id); } catch (Exception x) { App.Log(x); Toast(x.Message); } }

        /// Fetches an extension, saying how far it is, and then asks about it. Going on with something else meanwhile is fine.
        async Task Get(string link)
        {
            if (Extensions.Doing != null) { await ShowExtensions("One extension at a time."); return; }
            string note = null;
            Extensions.Doing = L.T("Getting the extension…");
            try
            {
                if (offer != null) { Extensions.Discard(offer.Folder); offer = null; }
                await ShowExtensions(null);
                offer = await Extensions.Fetch(link, Moved());
            }
            catch (Exception x) { App.Log(x); note = L.T(x.Message); }
            finally { Extensions.Doing = null; }
            if (closing) return;
            await ShowExtensions(note); Push();
        }

        IProgress<long[]> Moved()
        {
            return new Progress<long[]>(p =>
                {
                    if (closing || Extensions.Doing == null) return;
                    Extensions.Doing = p == null ? L.T("Checking and unpacking…") : p[1] > 0 ? L.F("Getting the extension: {0} of {1}", Size(p[0]), Size(p[1])) : L.F("Getting the extension: {0}", Size(p[0]));
                    if (Over != null && Over.View == "extensions") Over.Tell(new { t = "busy", text = Extensions.Doing, share = p == null ? 1 : p[1] > 0 ? p[0] / (double)p[1] : 0 });
                    else Toast(p != null && p[1] > 0 ? L.F("Getting the extension: {0}", p[0] * 100 / p[1] + "%") : Extensions.Doing); // the column is narrow
                });
        }

        /// Brings the extensions from the store up to date. One that now wants more than it was given asks again.
        async Task Renew()
        {
            if (Extensions.Doing != null) { await ShowExtensions("One extension at a time."); return; }
            string note = null; var n = 0;
            Extensions.Doing = L.T("Looking for newer versions…");
            try
            {
                if (offer != null) { Extensions.Discard(offer.Folder); offer = null; }
                await ShowExtensions(null);
                var profile = await Profile();
                foreach (var x in App.Store.Extensions.ToList())
                {
                    if (!await Extensions.Older(x)) continue;
                    var had = Extensions.Look(x.folder, x.id).Wants;
                    var o = await Extensions.Fetch(x.id, Moved());
                    if (o.Wants.Except(had).Any()) { offer = o; note = "This one now asks for more than before."; break; }
                    var now = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Id == x.id);
                    var on = now == null || now.IsEnabled;
                    await Extensions.Add(profile, o); n++;
                    if (!on) { now = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Id == x.id); if (now != null) await now.EnableAsync(false); }
                }
                if (note == null) note = n == 0 ? "Your extensions are the newest." : L.F("Brought up to date: {0}", n);
            }
            catch (Exception x) { App.Log(x); note = L.T(x.Message); }
            finally { Extensions.Doing = null; }
            if (closing) return;
            await ShowExtensions(note == null ? null : L.T(note)); Push();
        }

        /// An extension's own little page, in a small window of its own.
        async void Popup(Added x)
        {
            try
            {
                Over.Shut();
                var f = new Form { Text = x.name, FormBorderStyle = FormBorderStyle.SizableToolWindow, StartPosition = FormStartPosition.CenterParent, Size = new System.Drawing.Size((int)(400 * Scale1), (int)(560 * Scale1)), BackColor = Ground, ShowInTaskbar = false };
                DarkEdge(f);
                var h = new Host { Dock = DockStyle.Fill }; f.Controls.Add(h);
                f.FormClosed += (s, e) => { if (h.Page != null) h.Page.Close(); };
                f.Show(this);
                h.Page = await App.Env.CreateCoreWebView2ControllerAsync(h.Handle);
                h.Page.Bounds = h.ClientRectangle;
                h.Page.CoreWebView2.WindowCloseRequested += (s, e) => f.Close();
                h.Page.CoreWebView2.NewWindowRequested += (s, e) => { e.Handled = true; OpenTab(e.Uri, true); };
                h.Page.CoreWebView2.Navigate("chrome-extension://" + x.id + "/" + x.popup.TrimStart('/'));
            }
            catch (Exception e) { App.Log(e); Toast("That extension's window didn't open"); }
        }
    }
}
