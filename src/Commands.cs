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
    class Command
    {
        public string Id, Title, Keys; readonly string first; public Action<Window> Run;
        public Command(string id, string title, string keys, Action<Window> run) { Id = id; Title = title; Keys = first = keys; Run = run; }

        /// The original's commands, with Ctrl for its ⌘ and Alt for its ⌥.
        public static readonly List<Command> All = new List<Command> {
            new Command("newTab", "New Tab", "Ctrl+T", w => w.NewTab()),
            new Command("newWindow", "New Window", "Ctrl+N", w => new Window(null).Show()),
            new Command("newPrivate", "New Private Tab", "Ctrl+Shift+N", w => w.NewTab(true)),
            new Command("address", "Open Address", "Ctrl+L", w => w.Edit()),
            new Command("switch", "Search Tabs", "Ctrl+K", w => w.Panels("tabs")),
            new Command("close", "Close Tab", "Ctrl+W", w => w.Leave(w.Active)),
            new Command("closeWindow", "Close Window", "Ctrl+Shift+W", w => w.Close()),
            new Command("reopen", "Reopen Closed Tab", "Ctrl+Shift+T", w => w.Reopen()),
            new Command("closed", "Recently Closed", null, w => w.ShowClosed()),
            new Command("closeSame", "Close Duplicate Tabs", null, w => w.CloseSame()),
            new Command("closeEmpty", "Close Empty Tabs", null, w => w.CloseEmpty()),
            new Command("sort", "Sort Tabs by Site", null, w => w.Sort()),
            new Command("openFile", "Open File", "Ctrl+O", w => w.OpenFile()),
            new Command("back", "Back", "Ctrl+[", w => w.Active.Back()),
            new Command("forward", "Forward", "Ctrl+]", w => w.Active.Forward()),
            new Command("reload", "Reload Page", "Ctrl+R", w => w.Reload(false)),
            new Command("reloadAll", "Reload Page From Origin", "Ctrl+Alt+R", w => w.Reload(true)),
            new Command("stop", "Stop Loading", null, w => { if (w.Active.Core != null) w.Active.Core.Stop(); }),
            new Command("fullscreen", "Full Screen", "F11", w => w.Whole()),
            new Command("memory", "Memory", "Shift+Esc", w => w.Panels("memory")),
            new Command("sleepRest", "Put Other Tabs to Sleep", null, w => w.SleepRest()),
            new Command("freeMemory", "Free Memory Now", null, w => w.FreeMemory()),
            new Command("next", "Next Tab", "Ctrl+Shift+]", w => w.Step(1)),
            new Command("previous", "Previous Tab", "Ctrl+Shift+[", w => w.Step(-1)),
            new Command("fold", "Fold the Sidebar", "Ctrl+Alt+S", w => w.Set("fold", !App.Store.Prefs.fold)),
            new Command("sidebar", "Tabs on the Side or on Top", "Ctrl+Shift+S", w => w.Set("sidebar", !App.Store.Prefs.sidebar)),
            new Command("split", "Split Current Page", "Ctrl+Alt+N", w => w.ToggleSplit()),
            new Command("addPane", "Add Page to Split View", null, w => w.SplitWith(null)),
            new Command("paneLeft", "Focus Left Page", "Ctrl+Alt+Left", w => w.Pane(-1)),
            new Command("paneRight", "Focus Right Page", "Ctrl+Alt+Right", w => w.Pane(1)),
            new Command("reader", "Reading Mode", "Ctrl+Shift+R", w => w.Read()),
            new Command("float", "Float Video", "Ctrl+Shift+P", w => w.Float()),
            new Command("hide", "Hide Elements", "Ctrl+Shift+H", w => w.Hide1()),
            new Command("hidden", "Hidden on This Site", "Ctrl+Shift+U", w => w.Panels("hidden")),
            new Command("dark", "Darken This Site", "Ctrl+Shift+D", w => w.Darken()),
            new Command("style", "Edit Site Style", null, w => w.Panels("style")),
            new Command("site", "About This Site", null, w => w.Panels("site")),
            new Command("find", "Find on Page", "Ctrl+F", w => w.Panels("find")),
            new Command("findNext", "Find Next", "Ctrl+G", w => w.Find(null, 1)),
            new Command("findPrevious", "Find Previous", "Ctrl+Shift+G", w => w.Find(null, -1)),
            new Command("duplicate", "Duplicate Tab", "Ctrl+Shift+K", w => { if (w.Active.Url != "") { var t = w.Add(new Tab { Url = w.Active.Url, Title = w.Active.Title, Private = w.Active.Private }, w.Active); w.Show(t); } }),
            new Command("copy", "Copy Address", "Ctrl+Shift+C", w => w.Copy(w.Active.Url)),
            new Command("copyClean", "Copy Address Without Tracking", null, w => w.Copy(Window.Clean(w.Active.Url))),
            new Command("translate", "Translate Page", "Ctrl+Alt+T", w => w.Translate()),
            new Command("default", "Make Seek the Default Browser", null, w => Defaults.Choose()),
            new Command("paste", "Paste and Go", "Ctrl+Shift+V", w => w.PasteAndGo()),
            new Command("mute", "Mute Tab", "Ctrl+Shift+M", w => w.Mute(w.Active)),
            new Command("pin", "Pin or Unpin Tab", null, w => w.Pin(w.Active, !w.Active.Pinned)),
            new Command("sleep", "Put Tab to Sleep", null, w => w.SleepNow(w.Active)),
            new Command("bookmark", "Bookmark This Page", "Ctrl+D", w => w.Bookmark(w.Active)),
            new Command("bookmarks", "Show Bookmarks", null, w => w.Panels("bookmarks")),
            new Command("bookmarkAll", "Bookmark All Tabs", null, w => w.BookmarkAll()),
            new Command("exportBookmarks", "Save Bookmarks to a File", null, w => w.ExportBookmarks()),
            new Command("history", "Show History", "Ctrl+Y", w => w.Panels("history")),
            new Command("downloads", "Show Downloads", "Ctrl+Shift+J", w => w.Panels("downloads")),
            new Command("extensions", "Extensions", null, w => w.Panels("extensions")),
            new Command("clear", "Clear Browsing Data", "Ctrl+Shift+Delete", w => w.Panels("clear")),
            new Command("print", "Print", "Ctrl+P", w => { if (w.Active.Core != null) w.Active.Core.ShowPrintUI(CoreWebView2PrintDialogKind.Browser); }),
            new Command("pdf", "Export as PDF", null, w => w.Pdf()),
            new Command("save", "Save Page As", "Ctrl+S", async w => { if (w.Active.Core != null) await w.Active.Core.ShowSaveAsUIAsync(); }),
            new Command("capture", "Capture Page", null, w => w.Capture()),
            new Command("look", "Toggle Dark Mode", null, w => w.Set("look", App.Dark ? "light" : "dark")),
            new Command("newSpace", "New Space", null, w => w.EditSpace(null)),
            new Command("zoomIn", "Zoom In", "Ctrl+=", w => w.Zoom(1.1)),
            new Command("zoomOut", "Zoom Out", "Ctrl+-", w => w.Zoom(1 / 1.1)),
            new Command("zoomReset", "Actual Size", "Ctrl+0", w => w.Zoom(0)),
            new Command("inspect", "Web Inspector", "Ctrl+Alt+I", w => { if (w.Active.Core != null) w.Active.Core.OpenDevToolsWindow(); }),
            new Command("setup", "Set up Seek", null, w => w.OpenSetup()),
            new Command("settings", "Settings", "Ctrl+,", w => w.OpenSettings()),
        };
        static Dictionary<string, Command> byKey = new Dictionary<string, Command>();
        /// Puts every command on its keys: the ones chosen in Settings, or its own.
        public static void Rekey()
        {
            string k; var d = new Dictionary<string, Command>();
            foreach (var c in All) c.Keys = App.Store.Keys.TryGetValue(c.Id, out k) ? k : c.first;
            foreach (var c in All.Where(c => c.Keys != null).OrderBy(c => c.Keys == c.first)) if (!d.ContainsKey(c.Keys)) d[c.Keys] = c; else c.Keys = null;
            // What hands already know from other Windows browsers.
            foreach (var p in new[] { "F5 reload", "Ctrl+F5 reloadAll", "F12 inspect", "Ctrl+Shift+I inspect", "Alt+Left back", "Alt+Right forward", "F6 address", "Alt+D address", "Ctrl+PageDown next", "Ctrl+PageUp previous", "Ctrl+F4 close", "F3 findNext", "Ctrl+J downloads", "Ctrl+H history", "Ctrl+Shift+= zoomIn", "Ctrl+Shift+B bookmark" })
            { var s = p.Split(' '); if (!d.ContainsKey(s[0])) d[s[0]] = Get(s[1]); }
            byKey = d;
        }
        public static Command Get(string id) { return All.FirstOrDefault(c => c.Id == id); }
        public static Command For(string keys) { Command c; return byKey.TryGetValue(keys, out c) ? c : null; }

        public static string Name(uint vk, bool ctrl, bool shift, bool alt)
        {
            string k;
            if (vk >= 'A' && vk <= 'Z' || vk >= '0' && vk <= '9') k = ((char)vk).ToString();
            else if (vk >= 0x70 && vk <= 0x7B) k = "F" + (vk - 0x6F);
            else switch (vk)
                {
                    case 0xDB: k = "["; break; case 0xDD: k = "]"; break; case 0xBC: k = ","; break;
                    case 0xBB: case 0x6B: k = "="; break; case 0xBD: case 0x6D: k = "-"; break; case 0x60: k = "0"; break;
                    case 0x25: k = "Left"; break; case 0x27: k = "Right"; break; case 0x2E: k = "Delete"; break;
                    case 0x21: k = "PageUp"; break; case 0x22: k = "PageDown"; break; case 0x09: k = "Tab"; break; case 0x1B: k = "Esc"; break;
                    default: return null;
                }
            return (ctrl ? "Ctrl+" : "") + (alt ? "Alt+" : "") + (shift ? "Shift+" : "") + k;
        }
    }

    partial class Window
    {
        public void KeyPressed(object sender, CoreWebView2AcceleratorKeyPressedEventArgs e)
        {
            if (e.KeyEventKind != CoreWebView2KeyEventKind.KeyDown && e.KeyEventKind != CoreWebView2KeyEventKind.SystemKeyDown) return;
            if (e.VirtualKey == 0x1B && Active != null && Active.Loading && Active.Core != null && sender == Active.Page) Active.Core.Stop(); // and the page hears it too
            // A page that saves its own work, an editor say, hears Ctrl+S first.
            if (e.VirtualKey == 'S' && Recording == null && Active != null && sender == Active.Page && Active.Url != "" && Native.Down(0x11) && !Native.Down(0x10) && !Native.Down(0x12) && Command.For("Ctrl+S") == Command.Get("save"))
            { e.IsBrowserAcceleratorKeyEnabled = false; if (e.PhysicalKeyStatus.WasKeyDown == 0) Offer(Active); return; }
            if (Press(e.VirtualKey)) e.Handled = true;
        }

        Tab offered; int offers;
        /// Ctrl+S is the page's if it wants it. Scripts.Keep says whether it did; a page that can't say, a PDF, is saved.
        async void Offer(Tab t)
        {
            offered = t; var mine = ++offers;
            await Task.Delay(500);
            if (mine == offers) Offered(t, false);
        }
        public void Offered(Tab t, bool taken)
        {
            if (offered == null || offered != t) return;
            offered = null;
            if (!taken && t == Active) Do(Command.Get("save"));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) { return Press((uint)(keyData & Keys.KeyCode)) || base.ProcessCmdKey(ref msg, keyData); }

        public bool Press(uint vk)
        {
            bool ctrl = Native.Down(0x11), shift = Native.Down(0x10), alt = Native.Down(0x12);
            // AltGr is Ctrl+Alt to Windows, and a letter to whoever pressed it.
            if (ctrl && alt && Native.Down(0xA5) && !Native.Down(0xA4)) return false;
            var name = Command.Name(vk, ctrl, shift, alt);
            if (name == null) return false;
            if (Recording != null) { var held = ctrl || alt || Regex.IsMatch(name, @"F\d+$"); BeginInvoke((Action)(() => Record(name, held))); return true; }
            Action act = null;
            if (name == "Ctrl+Tab") act = () => Cycle(1);
            else if (name == "Ctrl+Shift+Tab") act = () => Cycle(-1);
            else if (Regex.IsMatch(name, @"^Ctrl\+[1-9]$")) act = () => Jump(name[5] - '0');
            else if (Regex.IsMatch(name, @"^Alt\+[1-9]$")) act = () => GoSpace(App.Store.Spaces.ElementAtOrDefault(name[4] - '1'));
            else { var c = Command.For(name); if (c != null) act = () => Do(c); }
            if (act == null) return false;
            BeginInvoke(act);
            return true;
        }

        static readonly HashSet<string> Opens = new HashSet<string> { "address", "switch", "closed", "memory", "hidden", "style", "site", "bookmarks", "history", "downloads", "extensions", "clear", "newSpace" };
        public void Do(Command c)
        {
            if (c == null || Active == null) return;
            // The same again puts away what it opened.
            if (Over != null && Over.Visible) { Over.Shut(); if (Over.From == c.Id) { FocusPage(); return; } }
            if (Over != null) Over.From = Opens.Contains(c.Id) ? c.Id : null;
            try { c.Run(this); } catch (Exception x) { App.Log(x); Toast(x.Message); }
        }

        bool Web { get { return Active != null && Active.Core != null && Active.Url != ""; } }

        public void Edit()
        {
            if (Active.Empty) { shell.Page.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); Tell(new { t = "field" }); return; }
            if (Over.Visible && Over.View == "omni") { Over.Shut(); FocusPage(); return; }
            Over.Open("omni", new { url = Active.Setup ? "seek://setup" : Active.Url, engine = Address.EngineName, glyph = App.Store.Prefs.glyph }, 560);
        }

        public void Reload(bool origin)
        {
            if (!Web) { if (Active.Url != "") Show(Active); return; }
            Active.Reading = false;
            if (origin) Active.Core.CallDevToolsProtocolMethodAsync("Page.reload", "{\"ignoreCache\":true}"); else Active.Core.Reload();
        }

        public void Pane(int by) { var p = Panes; if (p.Count > 1) { Show(p[(p.IndexOf(Active) + by + p.Count) % p.Count]); } }

        public async void Read(Tab tab = null, bool quiet = false)
        {
            if (tab == null) { if (!Web) return; tab = Active; }
            try
            {
                var said = await tab.Core.ExecuteScriptAsync(Scripts.Reader(App.Dark));
                tab.Reading = said == "\"on\"" || said == "\"front\"";
                if (said == "\"none\"" && !quiet) Toast("There's no article to read here");
                Push();
            }
            catch (Exception x) { App.Log(x); }
        }

        public async void Float()
        {
            if (!Web) return;
            try { var s = await Scripts.AsClick(Active.Core, Scripts.Float); Active.Floating = s == "out"; if (s != "out" && s != "in") Toast("There's no video to float here"); }
            catch (Exception x) { App.Log(x); }
        }

        public async void Hide1()
        {
            if (!Web || !Address.IsWeb(Active.Url)) return;
            if (Hiding != null) { StopHiding(); Push(); return; }
            Hiding = Active; Push();
            List<Veil> had;
            await Active.Core.ExecuteScriptAsync(Scripts.Hide(App.Store.Hidden.TryGetValue(Active.SiteHost, out had) ? had : new List<Veil>()));
        }
        void StopHiding() { var t = Hiding; Hiding = null; if (t != null && t.Core != null) t.Core.ExecuteScriptAsync("window.__seekHide&&window.__seekHide()"); }

        public async void Darken()
        {
            if (!Web) return;
            var h = Active.SiteHost; var l = App.Store.Darkened;
            if (!l.Remove(h)) l.Add(h);
            Toast(L.F(l.Contains(h) ? "{0} is dark from now on" : "{0} is back to its own colours", h));
            App.Store.Touch(); await Tab.Redress();
        }

        /// Words: look for them. None: on to the next, or back.
        public async void Find(string words, int step)
        {
            if (!Web) return;
            if (words == null)
            {
                if (string.IsNullOrEmpty(finding) || finder == null) { OpenFind(); return; }
                if (sought == Active)
                    try { if (step > 0) Active.Core.Find.FindNext(); else Active.Core.Find.FindPrevious(); return; }
                    catch (Exception) { } // the engine let go of that search: look again
            }
            else finding = words;
            EndFind();
            if (finding == "") return;
            var mine = asked; var tab = Active;
            try
            {
                if (words != null) await Task.Delay(70); // the last words typed win
                if (mine != asked || finder == null || tab != Active || !Web) return;
                var f = tab.Core.Find; var o = App.Env.CreateFindOptions();
                o.FindTerm = finding; o.ShouldHighlightAllMatches = true; o.SuppressDefaultFindDialog = true;
                f.MatchCountChanged -= Counted; f.ActiveMatchIndexChanged -= Counted;
                f.MatchCountChanged += Counted; f.ActiveMatchIndexChanged += Counted;
                sought = tab;
                // A search begun soon after another works, but the engine may never say it has begun. Waiting
                // for that alone once left every later search waiting too.
                var begun = f.StartAsync(o);
                var _ = begun.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                await Task.WhenAny(begun, Task.Delay(1000));
                if (mine == asked) Counted(null, null);
            }
            catch (Exception x) { App.Log(x); }
        }
        /// What is looked for, the tab with that search in it, and how many times something was asked.
        string finding; Tab sought; int asked;
        void Counted(object s, object e)
        {
            if (finder == null || sought == null || sought != Active || sought.Core == null) return;
            try { var f = sought.Core.Find; finder.Found(f.MatchCount, f.ActiveMatchIndex); } catch (Exception) { }
        }
        /// The marks go, and the count with them. The words stay for the next time.
        public void EndFind()
        {
            var t = sought; sought = null; asked++;
            if (t != null && t.Core != null) try { t.Core.Find.Stop(); } catch (Exception) { }
            if (finder != null) finder.Unsaid();
        }
        /// Another page in that tab: what was found went with the one before.
        public void FoundGone(Tab t) { if (t == sought) EndFind(); }

        public void Copy(string text, string said = "Address copied") { if (string.IsNullOrEmpty(text)) return; try { Clipboard.SetText(text); Toast(said); } catch (Exception) { Toast("The clipboard is busy"); } }
        public void PasteAndGo() { string t = ""; try { t = Clipboard.GetText(); } catch (Exception) { } var u = Address.Go(Regex.Replace(t, @"\s+", " ")); if (u != null) { if (Active.Pinned) OpenTab(u, true); else { Active.Go(u); Show(Active); } } }
        public void Mute(Tab t) { if (t == null) return; t.Muted = !t.Muted; if (t.Core != null) t.Core.IsMuted = t.Muted; Push(); }
        public void Zoom(double by) { if (Web) Active.Zoom(by == 0 ? 1 : Math.Max(.3, Math.Min(4, Active.Page.ZoomFactor * by))); Toast(Web ? Math.Round(Active.Page.ZoomFactor * 100) + "%" : ""); }

        public void Bookmark(Tab t)
        {
            if (!Address.IsWeb(t.Url)) return;
            var had = App.Store.Bookmarks.RemoveAll(b => b.url == t.Url) > 0;
            if (!had) App.Store.Bookmarks.Insert(0, new Bookmark { id = Store.NewId(), title = t.Label, url = t.Url });
            Toast(had ? "Bookmark removed" : "Bookmarked"); App.Store.Touch(); App.Everyone(w => w.Push());
        }

        public void OpenFile()
        {
            using (var d = new OpenFileDialog { Filter = "Pages, pictures and PDFs|*.html;*.htm;*.mhtml;*.mht;*.pdf;*.svg;*.png;*.jpg;*.jpeg;*.gif;*.webp;*.txt;*.json;*.xml;*.mp4;*.webm;*.mp3|All files|*.*" })
                if (d.ShowDialog(this) == DialogResult.OK) OpenTab(new Uri(d.FileName).AbsoluteUri, true);
        }

        static string Safe(string name) { name = Regex.Replace(name, "[\\\\/:*?\"<>|\\x00-\\x1f]", " ").Trim(); return name.Length > 90 ? name.Substring(0, 90) : name == "" ? "Page" : name; }

        public async void Pdf()
        {
            if (!Web) return;
            var tab = Active;
            using (var d = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = Safe(tab.Label) + ".pdf" })
                if (d.ShowDialog(this) == DialogResult.OK) Toast(await tab.Core.PrintToPdfAsync(d.FileName) ? "Saved as PDF" : "That page couldn't be saved");
        }

        public async void Capture()
        {
            if (!Web) return;
            var tab = Active;
            try
            {
                using (var d = new SaveFileDialog { Filter = "Picture|*.png", FileName = Safe(tab.Label) + ".png" })
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        var m = Store.Read(await tab.Core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", "{\"format\":\"png\",\"captureBeyondViewport\":true}")) as Dictionary<string, object>;
                        File.WriteAllBytes(d.FileName, Convert.FromBase64String((string)m["data"]));
                        Toast("Picture saved");
                    }
            }
            catch (Exception x) { App.Log(x); Toast("That page couldn't be captured"); }
        }

        public void EditSpace(Space s)
        {
            Ask("space", new { title = s == null ? "New space" : "Edit space", name = s == null ? "" : s.name, color = s == null ? "#6ea8fe" : s.color, can = s != null && App.Store.Spaces.Count > 1 }, 340, m =>
            {
                if (m.ContainsKey("remove")) { RemoveSpace(s); return; }
                var name = ((string)m["name"]).Trim(); if (name == "") name = "Space";
                var color = Regex.IsMatch(m["color"] as string ?? "", "^#[0-9a-fA-F]{6}$") ? (string)m["color"] : "";
                if (s == null) { s = new Space { id = Store.NewId(), name = name, color = color }; App.Store.Spaces.Add(s); GoSpace(s); }
                else { s.name = name; s.color = color; }
                App.Store.Touch(); App.Everyone(w => { w.Redraw(); w.Push(); w.Panels("settings"); });
            });
        }

        void Ask(string view, object data, int width, Action<Dictionary<string, object>> then, int x = -1, int y = -1) { Over.Open(view, data, width, x, y); Over.Answer = then; }

        public void Set(string key, object value)
        {
            var f = typeof(Prefs).GetField(key);
            if (f == null) return;
            f.SetValue(App.Store.Prefs, Convert.ChangeType(value, f.FieldType));
            App.Store.Touch();
            if (key == "language") { App.Everyone(w => w.Relabel()); Panels("settings"); }
            App.Everyone(w => { if (key == "look") w.LookChanged(); w.Arrange(); w.Push(); });
            if (key == "block") { Shield.Refit(); Tab.Redress(); }
        }

        /// The column and the panel again, in the language just chosen.
        void Relabel()
        {
            if (shell.Page == null || Over == null) return;
            Over.Renew(); shellReady = false;
            shell.Page.CoreWebView2.NavigateToString(App.Page("shell.html"));
        }

        // ---- Speaking with the column

        public bool Tell(object o) { if (shellReady && shell.Page != null) try { shell.Page.CoreWebView2.PostWebMessageAsJson(Store.Write(o)); return true; } catch (Exception) { } return false; }
        public void Mark(string host, string data) { drawn.Add(host); Tell(new { t = "icon", host, data }); }
        /// That site has a new icon: it is handed over again where it is next shown.
        public void Remark(string host) { drawn.Remove(host); if (Over != null) Over.Remark(host); Push(); }
        public void Toast(string text) { if (string.IsNullOrEmpty(text)) return; if (App.Store.Prefs.fold || full != null || !App.Store.Prefs.sidebar) { Say(L.T(text), null, null); return; } toast = L.T(text); toastAt = Store.Now; Push(); }
        public void DownloadMoved() { Push(); if (Over != null && Over.What == "downloads") Panels("downloads"); }

        double pushedAt;
        /// Memory and processor, for the corner of the column.
        public void Gauge() { if (App.Store.Prefs.meter) Tell(new { t = "meter", mem = Size(Meter.Total), cpu = Percent(Meter.Load) }); }
        static string Percent(double share) { return (share * 100).ToString(share > 0 && share < .0995 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + "%"; }

        void Pushed() { pushing = false; pushedAt = Store.Now; State(); }

        /// Says how things stand, once, however many things just changed.
        public void Push()
        {
            if (pushing || !IsHandleCreated || IsDisposed) return;
            pushing = true;
            // In a burst, such as thirty tabs opened in a row, the column is drawn for the last of them and not for each.
            if (Store.Now - pushedAt > 40) { BeginInvoke((Action)Pushed); return; }
            var later = new Timer { Interval = 30 };
            later.Tick += (s, e) => { later.Dispose(); if (!IsDisposed) Pushed(); };
            later.Start();
        }

        public Dictionary<string, string> Icons1(IEnumerable<string> hosts) { return App.Store.Fresh(hosts, drawn); }

        object Row(Tab t)
        {
            return new { id = t.Id, label = t.Label, host = t.SiteHost, active = t == Active, loading = t.Loading, audible = t.Audible, muted = t.Muted, asleep = t.Asleep, priv = t.Private, blank = t.Blank, split = t.Split != null, away = t.Pinned && t.Home != null && Address.Site(Address.Host(t.Home)) != Address.Site(t.SiteHost) };
        }

        void State()
        {
            if (!shellReady || Active == null) return;
            Text = Active.Label + " — " + App.Name;
            var inset = WindowState == FormWindowState.Maximized || full != null ? 0 : Edge;
            var p = App.Store.Prefs; var rects = Rects(); var panes = Panes; var c = Card();
            var home = Active.Empty ? App.Store.Bookmarks.Take(8).ToList() : null;
            if (home != null && !Active.Private) { var had = new HashSet<string>(home.Select(b => Address.Host(b.url))); home.AddRange(Often().Where(b => had.Add(Address.Host(b.url))).Take(12 - home.Count)); }
            Tell(new
            {
                icons = App.Store.Fresh(Tabs.Select(t => t.SiteHost).Concat(home == null ? new string[0] : home.Select(b => Address.Host(b.url))), drawn),
                t = "state", alone = Tabs.Count == 1, dark = App.Dark, frame = Tint.Hex(Frame), mode = p.sidebar ? "side" : "top", fold = p.fold, width = p.width - inset, glyph = p.glyph, meter = p.meter,
                front = InFront, max = WindowState == FormWindowState.Maximized,
                card = new { x = c.X - inset, y = c.Y - inset, w = c.Width, h = c.Height },
                panes = panes.Select((t, i) => new { id = t.Id, blank = t.Url == "", x = rects[Math.Min(i, rects.Count - 1)].X - inset, w = rects[Math.Min(i, rects.Count - 1)].Width, on = t == Active }),
                spaces = App.Store.Spaces, space = SpaceId, pins = Here.Where(t => t.Pinned).Select(Row), tabs = Here.Where(t => !t.Pinned).Select(Row),
                playing = Tabs.Where(t => t != Active && t.Audible).Select(Row),
                back = Active.CanBack, forward = Active.CanForward, loading = Active.Loading, web = Address.IsWeb(Active.Url), blocked = Active.Blocked, paused = App.Store.Paused.Contains(Active.SiteHost) || !p.block,
                marked = App.Store.Bookmarks.Any(b => b.url == Active.Url), priv = Active.Private, blank = Active.Blank, setup = Active.Setup ? Choices() : null, active = Active.Id, hiding = Hiding != null, reading = Active.Reading,
                engine = Address.EngineName, loot = Downloads.Progress, lootAny = App.Store.Loot.Count > 0, exts = App.Store.Extensions.Count,
                toast = Store.Now - toastAt < 2600 ? toast : null, toastAt,
                keys = new { back = Command.Get("back").Keys, forward = Command.Get("forward").Keys, reload = Command.Get("reload").Keys, newTab = Command.Get("newTab").Keys, downloads = Command.Get("downloads").Keys, settings = Command.Get("settings").Keys },
                home = home == null ? null : home.Select(b => new { b.url, title = b.title, host = Address.Host(b.url) })
            });
        }

        static string S(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) ? v as string : null; }
        static int I(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && v != null ? (int)Convert.ToDouble(v) : 0; }

        public async void Said(string json)
        {
            try
            {
                var m = Store.Read(json) as Dictionary<string, object>;
                if (m == null) return;
                var id = S(m, "id");
                var tab = Tabs.FirstOrDefault(t => t.Id == id);
                if (S(m, "a") == "act" || S(m, "a") == "set") Recording = null;
                // A button pressed with its panel open: the press has already put the panel away.
                if (m.ContainsKey("held") && Over != null && Over.From == (id ?? "menu") && Store.Now - Over.ShutAt < I(m, "held") + 300) { Over.ShutAt = 0; return; }
                switch (S(m, "a"))
                {
                    case "down": if (Over != null && Over.Visible) Over.Shut(); break;
                    case "ready": shellReady = true; drawn.Clear(); State(); Over.Again(); if (Active != null && Active.Blank) FocusPage(); break;
                    case "do": Do(Command.Get(id)); break;
                    case "show": if (tab == Active && tab != null && !tab.Blank) Edit(); else Show(tab); break;
                    case "close": Leave(tab); break;
                    case "move": Move(tab, S(m, "before"), Convert.ToBoolean(m["pinned"])); break;
                    case "drag": Haul(); break;
                    case "tear": Tear(tab, I(m, "dx"), I(m, "dy"), true); break;
                    case "space": GoSpace(App.Store.Spaces.FirstOrDefault(s => s.id == id)); break;
                    case "width": App.Store.Prefs.width = Math.Max(160, Math.Min(440, I(m, "w"))); App.Store.Touch(); Arrange(); Push(); break;
                    case "share": Share(I(m, "i"), Convert.ToDouble(m["x"])); break;
                    case "window":
                        if (id == "close") Close();
                        else if (id == "min") WindowState = FormWindowState.Minimized;
                        else WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                        break;
                    case "menu": if (Over.Visible) Over.Shut(); Over.From = m.ContainsKey("what") ? null : "menu"; Menu(m, tab); break;
                    case "mute": Mute(tab); break;
                    case "pause": if (tab != null && tab.Core != null) await tab.Core.ExecuteScriptAsync(Scripts.Pause); break;
                    case "ask": Omni.Ask(this, m); break;
                    case "go": Chose(m); break;
                    case "setup": Setting(m); break;
                    case "find": Find(S(m, "q"), I(m, "step")); break;
                    case "set": Set(S(m, "key"), m["value"]); break;
                    case "act": await Act(m); break;
                }
            }
            catch (Exception x) { App.Log(x); Toast(x.Message); }
        }

        void Share(int i, double x)
        {
            var p = Panes; if (p.Count < 2) return;
            var r = Rects(); if (i < 0 || i + 1 >= r.Count) return;
            var s = shares[Active.Split]; var c = Card(); var room = c.Width - Gap * (p.Count - 1);
            var two = s[i] + s[i + 1]; var inset = WindowState == FormWindowState.Maximized ? 0 : Edge;
            var mine = Math.Max(.12, Math.Min(two - .12, (x + inset - r[i].X) / room));
            s[i] = mine; s[i + 1] = two - mine; Arrange(); Push();
        }

        void Chose(Dictionary<string, object> m)
        {
            var kind = S(m, "kind"); var value = S(m, "value") ?? "";
            var inNew = m.ContainsKey("fresh") && Convert.ToBoolean(m["fresh"]);
            if (Over.Visible) Over.Shut();
            if (kind == "sum") { Copy(value, "Copied"); return; }
            if (kind == "command") { Do(Command.Get(value)); return; }
            if (kind == "tab") { var t = Tabs.FirstOrDefault(x => x.Id == value); if (Active.Empty && t != null && t != Active && Here.Count() > 1) { var blank = Active; Show(t); Close(blank); } else Show(t); return; }
            var url = kind == "url" ? value : kind == "search" ? Address.Search(value) : Address.Go(value);
            if (url == null) return;
            if (Address.IsSetup(url)) { OpenSetup(); return; }
            if (inNew && !Active.Empty) { OpenTab(url, true, Active.Private); return; }
            // A pin stays on its own site; anywhere else opens beside it.
            if (Active.Pinned && Address.Site(Address.Host(url)) != Address.Site(Address.Host(Active.Home))) { OpenTab(url, true); return; }
            var tab = Active; tab.Go(url); Show(tab);
        }

        // ---- Menus

        void Menu(Dictionary<string, object> m, Tab t)
        {
            var rows = new List<KeyValuePair<string, Action>>();
            Action<string, Action> add = (l, a) => rows.Add(new KeyValuePair<string, Action>(L.T(l), a));
            Action line = () => { if (rows.Count > 0 && rows[rows.Count - 1].Key != "-") rows.Add(new KeyValuePair<string, Action>("-", null)); };
            var what = S(m, "what");
            if (what == "tab" && t != null)
            {
                if (Address.IsWeb(t.Url)) add(t.Pinned ? "Unpin" : "Pin", () => Pin(t, !t.Pinned));
                if (t.Pinned && t.Home != t.Url) add("Back to pinned page", () => { t.Go(t.Home); Show(t); });
                add("Rename…", () => Ask("name", new { title = "Rename tab", name = t.Name ?? t.Label }, 340, a => { var n = ((string)a["name"]).Trim(); t.Name = n == "" ? null : n; Push(); App.Store.Touch(); }));
                if (t.Url != "") add("Duplicate", () => Show(Add(new Tab { Url = t.Url, Title = t.Title, Private = t.Private }, t)));
                if (t.Url != "") add("Copy address", () => Copy(t.Url));
                line();
                if (t != Active && !t.Pinned) add("Open beside this page", () => SplitWith(t));
                if (Tabs.Count > 1 && !t.Pinned) add("Move to a new window", () => Tear(t, 0, 0, false));
                if (t.Split != null) add("Take out of split", () => { Unsplit(t); Arrange(); Push(); });
                if (Address.IsWeb(t.Url)) add(App.Store.Bookmarks.Any(b => b.url == t.Url) ? "Remove bookmark" : "Bookmark", () => Bookmark(t));
                if (t.Core != null) add(t.Muted ? "Unmute" : "Mute", () => Mute(t));
                if (t.Page != null && !t.Private) add("Put to sleep", () => SleepNow(t));
                if (Address.IsWeb(t.Url)) add(App.Store.Awake.Contains(t.SiteHost) ? "Let this site sleep" : "Keep this site awake", () => { if (!App.Store.Awake.Remove(t.SiteHost)) App.Store.Awake.Add(t.SiteHost); App.Store.Touch(); });
                line();
                foreach (var s in App.Store.Spaces.Where(s => s.id != t.SpaceId && !t.Private)) { var to = s; add(L.F("Move to {0}", to.name), () => { Unsplit(t); var next = t == Active ? Next(t) : null; t.SpaceId = to.id; if (t == Active) { if (next != null) Show(next); else NewTab(); } Arrange(); Push(); App.Store.Touch(); }); }
                line();
                add(t.Pinned ? "Remove" : "Close", () => Leave(t, true));
                if (Here.Count(x => x.Empty) > 1) add("Close Empty Tabs", CloseEmpty);
                if (!t.Pinned) add("Close others", () => LeaveAll(Here.Where(x => x != t && !x.Pinned).ToList()));
                if (!t.Pinned) add("Close below", () => LeaveAll(Here.Where(x => !x.Pinned).SkipWhile(x => x != t).Skip(1).ToList()));
            }
            else if (what == "space")
            {
                var s = App.Store.Spaces.FirstOrDefault(x => x.id == S(m, "id"));
                if (s != null) add(L.F("Edit {0}…", s.name), () => EditSpace(s));
                add("New space…", () => EditSpace(null));
            }
            else
            {
                foreach (var c in new[] { "newTab", "newWindow", "newPrivate", "-", "reader", "float", "hide", "dark", "split", "-", "find", "translate", "capture", "pdf", "print", "-", "bookmarks", "history", "downloads", "closed", "extensions", "memory", "-", "settings" })
                    if (c == "-") line(); else { var k = Command.Get(c); add(L.T(k.Title) + "\t" + k.Keys, () => Do(k)); }
            }
            if (rows.Count > 0 && rows[rows.Count - 1].Key == "-") rows.RemoveAt(rows.Count - 1);
            var inset = WindowState == FormWindowState.Maximized ? 0 : Edge;
            var at = PointToScreen(new System.Drawing.Point(Px(I(m, "x") + inset), Px(I(m, "y") + inset)));
            new Menu1(this, rows, what == null ? 280 : 240, at, m.ContainsKey("above") && Convert.ToBoolean(m["above"]), () => Over.ShutAt = Store.Now).Show(this);
        }
    }

    /// What comes up under the field as you type.
    static class Omni
    {
        static int turn;
        public static async void Ask(Window w, Dictionary<string, object> m)
        {
            var q = (m["q"] as string ?? "").Trim(); var n = m["n"]; var overlay = Convert.ToBoolean(m["over"]);
            var only = m.ContainsKey("tabs") && Convert.ToBoolean(m["tabs"]);
            Action<object> tell = o => { if (overlay) w.Over.Tell(o); else w.Tell(o); };
            var items = new List<object>(); var hosts = new List<string>(); var seen = new HashSet<string>(); string complete = null;
            Action<string, string, string, string, string> add = (kind, value, lead, after, key) => { if (!seen.Add(kind + value)) return; var h = kind == "url" ? Address.Host(value) : kind == "tab" ? Address.Host(after) : null; hosts.Add(h); items.Add(new { kind, value, lead, after, key, host = h }); };
            Func<Dictionary<string, string>> icons = () => overlay ? w.Over.Icons(hosts) : w.Icons1(hosts);
            var words = L.Plain(q).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Func<string, string, bool> hit = (a, b) => { var all = L.Plain((a ?? "") + " " + (b ?? "")); return words.All(all.Contains); };
            // A command answers to its name in either language.
            Func<Command, bool> called = k => new[] { k.Title, L.T(k.Title) }.Select(L.Plain).Any(p => p.Split(' ').Any(x => x.StartsWith(words[0])) && words.All(p.Contains));
            if (only)
            {
                foreach (var t in w.Tabs.Where(t => t != w.Active && !t.Blank && hit(t.Label, t.Url)).OrderByDescending(t => t.Seen).Take(9)) add("tab", t.Id, t.Label, t.Url, null);
                tell(new { t = "answers", n, icons = icons(), items }); return;
            }
            if (q == "")
            {
                foreach (var v in App.Store.History.Values.OrderByDescending(v => v.at).GroupBy(v => Address.Host(v.url)).Take(5).Select(g => g.First())) add("url", v.url, v.title ?? v.url, Address.Host(v.url), null);
                tell(new { t = "answers", n, icons = icons(), items = overlay || w.Active.Private ? new List<object>() : items }); return;
            }
            if (q.StartsWith(">"))
            {
                var c = L.Plain(q.Substring(1).Trim());
                foreach (var k in Command.All.Where(k => L.Plain(k.Title).Contains(c) || L.Plain(L.T(k.Title)).Contains(c)).Take(9)) add("command", k.Id, L.T(k.Title), null, k.Keys);
                tell(new { t = "answers", n, icons = icons(), items }); return;
            }
            var url = Address.ToUrl(q);
            var cut = q.IndexOf(' ');
            var site = cut > 0 ? App.Store.Shortcuts.FirstOrDefault(s => string.Equals(s.word, q.Substring(0, cut), StringComparison.OrdinalIgnoreCase)) : null;
            var typed = Regex.Replace(q.ToLowerInvariant(), @"^(https?://)?(www\.)?", "");
            var past = App.Store.History.Values.Where(v => hit(v.title, v.url)).Select(v =>
            {
                var bare = Regex.Replace(v.url.ToLowerInvariant(), @"^https?://(www\.)?", "");
                var age = (Store.Now - v.at) / 86400000.0;
                return new { v, bare, score = (bare.StartsWith(typed) ? 50 : 0) + Math.Min(30, v.n * 3) + 20 / (1 + age / 7) - (bare.TrimEnd('/').Count(c => c == '/')) * 2 };
            }).OrderByDescending(x => x.score).Take(7).ToList();
            var scheme = "https://";
            if (site == null && cut < 0 && typed.Length > 0)
            {
                var top = past.FirstOrDefault(x => x.bare.StartsWith(typed));
                if (top != null) { var host = top.bare.Split('/')[0]; complete = host.StartsWith(typed) ? host : top.bare; scheme = Regex.Match(top.v.url, @"^https?://(www\.)?").Value; }
            }
            if (complete == typed || !App.Store.Prefs.fill) complete = null;
            if (complete != null) add("url", scheme + complete, complete, L.T("Open"), null);
            if (site != null) add("text", q, q.Substring(cut + 1), L.F("Search {0}", Address.Host(site.url.Replace("%s", ""))), null);
            else if (url != null) add("url", url, q, L.T("Open"), null);
            add("search", q, q, L.F("Search {0}", Address.EngineName), null);
            var sum = Sum.Of(q); if (sum != null) add("sum", sum, "= " + sum, L.T("Copy"), null);
            if (q.Length > 1) foreach (var k in Command.All.Where(called).Take(2)) add("command", k.Id, L.T(k.Title), null, k.Keys);
            foreach (var t in w.Tabs.Where(t => t != w.Active && !t.Blank && hit(t.Label, t.Url)).Take(2)) { add("tab", t.Id, t.Label, t.Url, null); seen.Add("url" + t.Url); }
            foreach (var b in App.Store.Bookmarks.Where(b => hit(b.title, b.url)).Take(2)) add("url", b.url, b.title, Address.Host(b.url), null);
            foreach (var p in past) if (items.Count < 9) add("url", p.v.url, string.IsNullOrEmpty(p.v.title) ? p.v.url : p.v.title, Regex.Replace(p.v.url, @"^https?://(www\.)?", ""), null);
            tell(new { t = "answers", n, icons = icons(), items, complete });
            if (!App.Store.Prefs.suggest || w.Active.Private || site != null || !Suggest.Sendable(q)) return;
            var mine = ++turn;
            await Task.Delay(120);
            if (mine != turn) return;
            var more = await Suggest.For(q);
            if (mine != turn || more.Count == 0) return;
            foreach (var s in more) if (items.Count < 11) add("search", s, s, null, null);
            tell(new { t = "answers", n, icons = icons(), items, complete });
        }
    }
}
