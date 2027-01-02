using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Seek
{
    /// A window: the column of tabs, drawn as a page of its own, and the real pages laid over it.
    partial class Window : Form
    {
        public readonly List<Tab> Tabs = new List<Tab>();
        public Tab Active;
        public Tab Hiding;
        public string SpaceId;
        readonly Dictionary<string, Tab> last = new Dictionary<string, Tab>();
        readonly List<SavedTab> shut = new List<SavedTab>();
        readonly Dictionary<List<Tab>, List<double>> shares = new Dictionary<List<Tab>, List<double>>();
        List<Tab> recent = new List<Tab>();
        Host shell;
        public Overlay Over;
        bool shellReady, pushing;
        Tab full;
        bool whole, wasMax, closing; // whole: F11, where full screen is the window's and not a page's
        readonly HashSet<string> drawn = new HashSet<string>(); // sites whose icon the column already has
        string toast; double toastAt;
        readonly Timer clock = new Timer { Interval = 5000 };
        readonly Timer cycling = new Timer { Interval = 40 };
        List<Tab> cycle; int cycleAt;

        const int Edge = 4, Gap = 8, Brim = 18; // Brim: above the page, to take the window by
        uint Dpi { get { var d = IsHandleCreated ? Native.GetDpiForWindow(Handle) : Native.GetDpiForSystem(); return d == 0 ? 96 : d; } }
        public float Scale1 { get { return Dpi / 96f; } }
        int Px(double dip) { return (int)Math.Round(dip * Scale1); }
        public Color Ground { get { return App.Dark ? Color.FromArgb(28, 28, 28) : Color.White; } }
        public Space Space { get { return App.Store.Spaces.FirstOrDefault(s => s.id == SpaceId) ?? App.Store.Spaces[0]; } }
        Color Frame { get { return Active != null && Active.Private ? (App.Dark ? Color.FromArgb(26, 20, 38) : Color.FromArgb(222, 216, 236)) : Tint.Frame(Space.color, App.Dark); } }

        public Window(SavedWindow saved)
        {
            Text = App.Name;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            MinimumSize = new Size(Px(480), Px(360));
            SpaceId = saved != null && App.Store.Spaces.Any(s => s.id == saved.space) ? saved.space : App.Store.Spaces[0].id;
            var area = Screen.PrimaryScreen.WorkingArea;
            var b = new Rectangle(0, 0, Math.Min(area.Width - Px(80), Px(1240)), Math.Min(area.Height - Px(60), Px(820)));
            b.X = area.X + (area.Width - b.Width) / 2 + App.Windows.Count * Px(26); b.Y = area.Y + (area.Height - b.Height) / 2 + App.Windows.Count * Px(26);
            if (saved != null && saved.w > 300 && Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(Rectangle.Inflate(new Rectangle(saved.x, saved.y, saved.w, saved.h), -60, -40))))
                b = new Rectangle(saved.x, saved.y, saved.w, saved.h);
            Bounds = b;
            if (saved != null && saved.max) { WindowState = FormWindowState.Maximized; wasMax = true; }
            App.Windows.Add(this);
            shell = new Host { BackColor = Frame };
            Controls.Add(shell);
            BackColor = Frame;
            if (saved != null)
                foreach (var t in saved.tabs)
                {
                    var tab = new Tab { Window = this, Url = t.url ?? "", Title = t.title ?? "", Name = t.name, Home = t.home, Pinned = t.pinned, SpaceId = App.Store.Spaces.Any(s => s.id == t.space) ? t.space : SpaceId };
                    Tabs.Add(tab);
                    if (t.active) last[tab.SpaceId] = tab;
                }
            clock.Tick += (s, e) => SleepOld(); clock.Start();
            cycling.Tick += (s, e) => { if ((Native.GetAsyncKeyState(0x11) & 0x8000) == 0) EndCycle(); };
        }

        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                var m = new Native.MARGINS { B = 1 };
                Native.DwmExtendFrameIntoClientArea(Handle, ref m);
                Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x27);
                DarkEdge(this);
                await App.Engine;
                var o = App.Env.CreateCoreWebView2ControllerOptions();
                o.ProfileName = "Shell"; o.DefaultBackgroundColor = Frame;
                var page = await App.Env.CreateCoreWebView2ControllerAsync(shell.Handle, o);
                shell.Page = page;
                Over = new Overlay(this);
                Quiet(page, () => { shellReady = false; page.CoreWebView2.NavigateToString(App.Page("shell.html")); });
                page.CoreWebView2.NewWindowRequested += Over.Adopt;
                page.CoreWebView2.Settings.IsNonClientRegionSupportEnabled = true;
                page.CoreWebView2.WebMessageReceived += (s, a) => Said(a.WebMessageAsJson);
                page.CoreWebView2.NavigateToString(App.Page("shell.html"));
                Arrange(); shell.Fill(true);
                Tab start;
                if (!last.TryGetValue(SpaceId, out start)) start = Here.LastOrDefault(t => !t.Pinned);
                var first = App.Store.First; App.Store.First = false;
                if (start != null) Show(start);
                // A link that came in first is what is looked at; the choices wait beside it.
                if (first) { OpenSetup(start == null); App.Store.Touch(); } else if (start == null) NewTab();
            }
            catch (Exception x) { App.Log(x); }
        }

        /// For the browser's own pages: no menus, no zoom, and nowhere else to go.
        public void Quiet(CoreWebView2Controller page, Action again)
        {
            page.CoreWebView2.ProcessFailed += (a, e) =>
            {
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) BeginInvoke((Action)App.Restart);
                else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) BeginInvoke((Action)(() => { try { again(); } catch (Exception x) { App.Log(x); } }));
            };
            var s = page.CoreWebView2.Settings;
            s.AreDefaultContextMenusEnabled = false; s.IsZoomControlEnabled = false; s.IsStatusBarEnabled = false;
            s.AreBrowserAcceleratorKeysEnabled = false; s.IsSwipeNavigationEnabled = false; s.IsPinchZoomEnabled = false;
            s.IsGeneralAutofillEnabled = false; s.IsPasswordAutosaveEnabled = false;
            page.CoreWebView2.NewWindowRequested += (a, e) => e.Handled = true;
            page.CoreWebView2.NavigationStarting += (a, e) => { if (!e.Uri.StartsWith("data:") && e.Uri != "about:blank") e.Cancel = true; };
            page.AcceleratorKeyPressed += KeyPressed;
        }

        // ---- The tabs

        public IEnumerable<Tab> Here { get { return Tabs.Where(t => t.SpaceId == SpaceId); } }

        public Tab Add(Tab tab, Tab after)
        {
            tab.Window = this;
            if (tab.SpaceId == null) tab.SpaceId = after != null ? after.SpaceId : SpaceId;
            var at = after == null || after.Pinned ? -1 : Tabs.IndexOf(after);
            if (at >= 0)
            {
                // Links opened one after another keep their order beside their page.
                while (tab.Opener != null && at + 1 < Tabs.Count && Tabs[at + 1].Opener == tab.Opener) at++;
                if (after.Split != null) at = Math.Max(at, after.Split.Max(t => Tabs.IndexOf(t)));
            }
            if (at < 0) Tabs.Add(tab); else Tabs.Insert(at + 1, tab);
            App.Store.Touch();
            return tab;
        }

        public Tab OpenTab(string url, bool front, bool priv = false)
        {
            if (Address.IsSetup(url)) { OpenSetup(); return Active; }
            var tab = Active != null && Active.Empty && Active.Private == priv && front ? Active : Add(new Tab { Private = priv }, null);
            tab.Go(url);
            if (front) Show(tab); else Push();
            return tab;
        }

        public void NewTab(bool priv = false)
        {
            // Always another one, as often as it is asked for: an empty tab costs nothing.
            Show(Add(new Tab { Private = priv }, null));
        }

        public async void Show(Tab tab)
        {
            if (tab == null || !Tabs.Contains(tab)) return;
            var was = Active;
            if (was != null && was != tab) { was.Seen = Store.Now; StopHiding(); if (nudge != null) nudge.End(); }
            if (was != tab && was != null && was.Core != null && (tab.Split == null || !tab.Split.Contains(was)) && App.Store.Prefs.autoFloat && was.Audible)
                FloatQuietly(was, true);
            if (full != null && full != tab) { if (whole && tab.Url != "") full = tab; else FullScreen(full, false); }
            if (was != tab) EndFind();
            Active = tab; SpaceId = tab.SpaceId; last[SpaceId] = tab;
            if (cycle == null) { recent.Remove(tab); recent.Insert(0, tab); }
            tab.Seen = Store.Now; tab.Stayed = 0; Ease.Stir();
            Arrange(); Push(); Redraw();
            App.Store.Touch();
            try
            {
                foreach (var t in Panes) if (t.Url != "" && t.Page == null) await t.Wake();
                if (Active != tab) return;
                if (tab.Floating) FloatQuietly(tab, false);
                Arrange(); Push(); FocusPage();
            }
            catch (Exception x) { App.Log(x); }
        }

        async void FloatQuietly(Tab t, bool away)
        {
            try
            {
                var said = await Scripts.AsClick(t.Core, away ? Scripts.FloatPlaying : Scripts.Unfloat);
                t.Floating = away && said == "out";
            }
            catch (Exception) { }
        }

        public void Close(Tab tab, bool really = false)
        {
            if (tab == null || !Tabs.Contains(tab)) return;
            var next = tab == Active ? Next(tab) : null;
            if (tab.Pinned && !really)
            {
                // A pin is put down, not thrown away.
                if (tab.Home != null) { tab.Url = tab.Home; }
                Unsplit(tab); tab.Sleep(); tab.Fresh();
                if (next != null) Show(next); else if (tab == Active) NewTab(); else Push();
                return;
            }
            if (!tab.Private && tab.Url != "" && tab.Url != "about:blank")
            {
                shut.Add(new SavedTab { url = tab.Url, title = tab.Title, name = tab.Name, space = tab.SpaceId, pinned = tab.Pinned, home = tab.Home, place = Tabs.IndexOf(tab) + 1 });
                if (shut.Count > 40) shut.RemoveAt(0);
            }
            if (Hiding == tab) Hiding = null;
            Unsplit(tab);
            Tabs.Remove(tab); recent.Remove(tab);
            foreach (var k in last.Where(p => p.Value == tab).Select(p => p.Key).ToList()) last.Remove(k);
            tab.Sleep();
            if (tab.Private && !App.Windows.Any(w => w.Tabs.Any(t => t.Private))) Downloads.Forget();
            if (tab == Active) { Active = null; if (next != null) Show(next); else NewTab(); }
            else { Arrange(); Push(); }
            App.Store.Touch();
        }

        Tab Next(Tab tab)
        {
            if (tab.Split != null) return tab.Split.FirstOrDefault(t => t != tab);
            var row = Here.Where(t => !t.Pinned).ToList();
            var at = row.IndexOf(tab);
            if (at < 0) return recent.FirstOrDefault(t => t != tab && t.SpaceId == SpaceId) ?? row.FirstOrDefault();
            if (tab.Opener != null && row.Contains(tab.Opener) && (at + 1 >= row.Count || row[at + 1].Opener != tab.Opener)) return tab.Opener;
            return at + 1 < row.Count ? row[at + 1] : at > 0 ? row[at - 1] : null;
        }

        /// Tabs that were open when Seek was last closed, to be had again one by one.
        public void Shut(IEnumerable<SavedTab> tabs) { shut.AddRange(tabs); if (shut.Count > 40) shut.RemoveRange(0, shut.Count - 40); }

        public static List<SavedTab> AllShut() { var all = App.Windows.SelectMany(w => w.shut).ToList(); return all.Skip(Math.Max(0, all.Count - 40)).ToList(); }

        public void Reopen(int at = -1, bool quiet = false)
        {
            if (at < 0) at = shut.Count - 1;
            if (at < 0 || at >= shut.Count) { Toast("Nothing to reopen"); return; }
            var s = shut[at]; shut.RemoveAt(at);
            var tab = Add(new Tab { Url = s.url, Title = s.title, Name = s.name, Pinned = s.pinned, Home = s.home, SpaceId = App.Store.Spaces.Any(x => x.id == s.space) ? s.space : SpaceId }, null);
            if (s.place > 0 && s.place <= Tabs.Count) { Tabs.Remove(tab); Tabs.Insert(s.place - 1, tab); } // where it was
            tab.Return(s.trail, s.y);
            var empty = Active; // it takes the place of the empty tab it was asked for from
            if (!quiet) { Show(tab); if (empty != null && empty != tab && empty.Empty && empty.Split == null && empty.Private == tab.Private && empty.SpaceId == tab.SpaceId) Close(empty, true); }
        }

        public void Step(int by)
        {
            var row = Here.Where(t => t.Pinned).Concat(Here.Where(t => !t.Pinned)).ToList();
            if (row.Count > 0) Show(row[(row.IndexOf(Active) + by + row.Count) % row.Count]);
        }

        public void Jump(int n)
        {
            var row = Here.Where(t => t.Pinned).Concat(Here.Where(t => !t.Pinned)).ToList();
            if (row.Count > 0) Show(n == 9 ? row[row.Count - 1] : n <= row.Count ? row[n - 1] : Active);
        }

        /// Ctrl+Tab: the tab you were on last, and further back while Ctrl is held.
        public void Cycle(int by)
        {
            if (cycle == null)
            {
                cycle = recent.Where(t => Tabs.Contains(t) && t.SpaceId == SpaceId).Concat(Here.Where(t => !recent.Contains(t))).ToList();
                cycleAt = 0; cycling.Start();
            }
            if (cycle.Count < 2) return;
            cycleAt = (cycleAt + by + cycle.Count) % cycle.Count;
            Show(cycle[cycleAt]);
        }
        void EndCycle() { cycling.Stop(); cycle = null; if (Active != null) { recent.Remove(Active); recent.Insert(0, Active); } }

        public void Pin(Tab tab, bool on)
        {
            if (on && !Address.IsWeb(tab.Url)) return;
            tab.Pinned = on; tab.Home = on ? tab.Url : null;
            if (on) Unsplit(tab);
            Tabs.Remove(tab);
            var pins = Tabs.FindLastIndex(t => t.SpaceId == tab.SpaceId && t.Pinned);
            Tabs.Insert(pins + 1, tab);
            Arrange(); Push(); App.Store.Touch();
        }

        public void Move(Tab tab, string before, bool pinned)
        {
            if (tab == null) return;
            if (pinned != tab.Pinned) { if (pinned && !Address.IsWeb(tab.Url)) return; tab.Pinned = pinned; tab.Home = pinned ? tab.Url : null; if (pinned) Unsplit(tab); }
            Tabs.Remove(tab);
            var at = Tabs.FindIndex(t => t.Id == before);
            if (at < 0) Tabs.Add(tab); else Tabs.Insert(at, tab);
            Arrange(); Push(); App.Store.Touch();
        }

        public void GoSpace(Space s)
        {
            if (s == null) return;
            SpaceId = s.id;
            Tab t;
            if (!last.TryGetValue(s.id, out t) || !Tabs.Contains(t)) t = Here.LastOrDefault(x => !x.Pinned);
            if (t != null) Show(t); else NewTab();
        }

        public void RemoveSpace(Space s)
        {
            if (App.Store.Spaces.Count < 2) return;
            App.Store.Spaces.Remove(s);
            App.Everyone(w =>
            {
                foreach (var t in w.Tabs.Where(t => t.SpaceId == s.id)) t.SpaceId = App.Store.Spaces[0].id;
                if (w.SpaceId == s.id) w.GoSpace(App.Store.Spaces[0]);
                w.Arrange(); w.Push(); w.Redraw(); w.Panels("settings");
            });
            App.Store.Touch();
        }

        // ---- Split view

        public List<Tab> Panes { get { return Active == null ? new List<Tab>() : Active.Split ?? new List<Tab> { Active }; } }

        public void SplitWith(Tab other)
        {
            if (Active == null || Active.Pinned) { Toast("Unpin this tab to split it"); return; }
            var group = Active.Split;
            if (group != null && group.Count >= 4) { Toast("Four pages is the most"); return; }
            if (other == null) other = Add(new Tab { Private = Active.Private }, Active);
            if (other == Active || other.Pinned || group != null && group.Contains(other)) return;
            if (other.Private != Active.Private) { Toast("A private tab can't share a split"); return; }
            Unsplit(other);
            if (group == null) Active.Split = group = new List<Tab> { Active };
            group.Insert(group.IndexOf(Active) + 1, other);
            other.Split = group; other.SpaceId = Active.SpaceId;
            shares[group] = group.Select(t => 1.0 / group.Count).ToList();
            Tabs.Remove(other); Tabs.Insert(Tabs.IndexOf(Active) + 1, other);
            Show(other);
        }

        public void Unsplit(Tab tab)
        {
            var g = tab.Split;
            if (g == null) return;
            tab.Split = null; g.Remove(tab);
            if (g.Count < 2) { foreach (var t in g) t.Split = null; shares.Remove(g); }
            else shares[g] = g.Select(t => 1.0 / g.Count).ToList();
        }

        public void ToggleSplit()
        {
            if (Active == null) return;
            if (Active.Split == null) { SplitWith(null); return; }
            foreach (var t in Active.Split.ToList()) t.Split = null;
            Arrange(); Push();
        }

        public void Focused(Tab tab)
        {
            // Just after one comes up, the page can still be saying it had the focus before.
            if (Over != null && Over.Visible && !Over.Fresh) Over.Shut();
            if (tab == Active || Active == null || Active.Split == null || !Active.Split.Contains(tab)) return;
            EndFind();
            Active = tab; last[SpaceId] = tab; recent.Remove(tab); recent.Insert(0, tab); Push();
        }

        // ---- Where everything goes

        RectangleF Card()
        {
            var p = App.Store.Prefs;
            float w = ClientSize.Width / Scale1, h = ClientSize.Height / Scale1;
            if (full != null) return new RectangleF(0, 0, w, h);
            float x = p.sidebar ? (p.fold ? 76 : p.width) : Gap, y = p.sidebar ? Brim : p.fold ? 22 : 48;
            return new RectangleF(x, y, Math.Max(50, w - x - Gap), Math.Max(50, h - y - Gap));
        }

        List<RectangleF> Rects()
        {
            var c = Card(); var panes = Panes;
            if (panes.Count < 2 || full != null) return new List<RectangleF> { c };
            List<double> s;
            if (!shares.TryGetValue(Active.Split, out s) || s.Count != panes.Count) shares[Active.Split] = s = panes.Select(t => 1.0 / panes.Count).ToList();
            var room = c.Width - Gap * (panes.Count - 1);
            var x = c.X; var list = new List<RectangleF>();
            for (var i = 0; i < panes.Count; i++) { var w = (float)(room * s[i]); list.Add(new RectangleF(x, c.Y, w, c.Height)); x += w + Gap; }
            return list;
        }

        public void Arrange()
        {
            if (shell == null) return;
            if (WindowState == FormWindowState.Minimized)
            {
                // Nobody is looking: nothing is drawn until the window is back.
                Talk.Show(this);
                foreach (var h in Controls.OfType<Host>()) if (h.Page != null && h.Page.IsVisible)
                    {
                        h.Page.IsVisible = false;
                        if (!h.Page.CoreWebView2.IsDocumentPlayingAudio) h.Page.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                    }
                return;
            }
            if (shell.Page != null && !shell.Page.IsVisible) { shell.Page.IsVisible = true; shell.Page.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; }
            var inset = WindowState == FormWindowState.Maximized || full != null ? 0 : Px(Edge);
            shell.Bounds = new Rectangle(inset, inset, Math.Max(1, ClientSize.Width - inset * 2), Math.Max(1, ClientSize.Height - inset * 2));
            shell.SendToBack();
            var rects = Rects(); var panes = full != null ? new List<Tab> { full } : Panes;
            foreach (var t in Tabs)
            {
                if (t.Host == null) continue;
                var at = panes.IndexOf(t);
                var seen = at >= 0 && t.Url != "";
                if (seen)
                {
                    var r = rects[at];
                    t.Host.Corner = full != null ? 0 : Px(8);
                    var b = Rectangle.FromLTRB(Px(r.Left), Px(r.Top), Px(r.Right), Px(r.Bottom));
                    if (t.Host.Bounds != b) t.Host.Bounds = b; else t.Host.Shape();
                }
                if (t.Host.Visible != seen) t.Host.Visible = seen;
                if (t.Page != null && t.Page.IsVisible != seen)
                {
                    t.Page.IsVisible = seen;
                    t.Core.MemoryUsageTargetLevel = seen || t.Audible ? CoreWebView2MemoryUsageTargetLevel.Normal : CoreWebView2MemoryUsageTargetLevel.Low;
                }
            }
            if (Over != null && Over.Visible) Over.Place();
            if (finder != null) finder.Place();
            if (nudge != null && nudge.Visible) nudge.Place();
            Talk.Show(this);
        }

        public RectangleF CardDip { get { return Card(); } }

        void Redraw()
        {
            if (BackColor == Frame) return;
            BackColor = Frame; shell.BackColor = Frame;
            if (shell.Page != null) shell.Page.DefaultBackgroundColor = Frame;
        }

        public void LookChanged()
        {
            DarkEdge(this);
            if (Over != null) { DarkEdge(Over); Over.Look(); }
            if (settings != null) settings.Draw(true);
            if (finder != null) finder.Close();
            foreach (var t in Tabs.Where(t => t.Core != null))
            {
                t.Core.Profile.PreferredColorScheme = App.Dark ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
                t.Host.BackColor = Ground;
            }
            Redraw(); Push();
        }

        public static void DarkEdge(Form f) { var on = App.Dark ? 1 : 0; Native.DwmSetWindowAttribute(f.Handle, 20, ref on, 4); }

        /// A page that asked to fill the screen, or the window for F11. Ends with the tab it was for.
        public void FullScreen(Tab tab, bool on)
        {
            if (closing || (on ? full == tab : full == null || full != tab)) return;
            if (on && full != null) { full = tab; Arrange(); Push(); return; }
            if (on)
            {
                before = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; beforeState = WindowState;
                full = tab;
                WindowState = FormWindowState.Normal;
                var b = Screen.FromHandle(Handle).Bounds;
                var none = 1; Native.DwmSetWindowAttribute(Handle, 33, ref none, 4);
                Bounds = b; TopMost = Form.ActiveForm == this;
            }
            else
            {
                full = null; whole = false; TopMost = false;
                var round = 0; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);
                Bounds = before; WindowState = beforeState;
            }
            Arrange(); Push();
        }

        public void Whole()
        {
            if (full == null) { if (Active.Url == "") return; whole = true; FullScreen(Active, true); return; }
            var t = full;
            FullScreen(t, false);
            if (t.Core != null && t.Core.ContainsFullScreenElement) t.Core.ExecuteScriptAsync("document.exitFullscreen()");
        }
        Rectangle before; FormWindowState beforeState;

        public void FocusPage()
        {
            if (Over != null && Over.View != null) return; // up, or on its way
            var f = Form.ActiveForm as Sheet; if (f != null && f.Visible && f.Owner == this) return; // a page that has just come in does not take it from the menu or Settings
            if (Form.ActiveForm != this && Form.ActiveForm != Over) return;
            try
            {
                if (Active != null && Active.Page != null && Active.Url != "") Active.Page.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
                else if (shell.Page != null) { shell.Page.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); Tell(new { t = "field" }); }
            }
            catch (Exception) { }
        }

        /// Whether anyone can see the tab: it is one of the pages laid out, in a window that is up.
        public bool Showing(Tab t) { return WindowState != FormWindowState.Minimized && Panes.Contains(t); }

        /// How many pages are kept loaded: the number chosen in Settings, or what suits this PC.
        static int Room { get { var n = App.Store.Prefs.keep; return n > 0 ? n : Native.Installed < 5 ? 3 : Native.Installed < 9 ? 4 : Native.Installed < 20 ? 5 : 8; } }
        static int Loaded { get { return App.Windows.Sum(w => w.Tabs.Count(t => t.Page != null)); } }
        public bool Crowded { get { return App.Store.Prefs.sleep && Loaded >= Room; } }

        /// Left alone eight seconds a page hands back what it isn't using, and after 45 it stops running; left for the time
        /// chosen in Settings it gives its memory back. Past the room there is, the longest unseen go after
        /// two minutes, past twice that after half a minute, and with Windows short of memory after one.
        async void SleepOld()
        {
            if (!App.Store.Prefs.sleep || sweeping) return;
            sweeping = true;
            try
            {
                string test = Environment.GetEnvironmentVariable("SEEK_SLEEP_SECONDS"), testRest = Environment.GetEnvironmentVariable("SEEK_REST_SECONDS");
                var wait = test != null ? double.Parse(test) * 1000 : (App.Store.Prefs.pace == "sooner" ? 2 : App.Store.Prefs.pace == "later" ? 30 : 5) * 60000.0;
                var rest = testRest != null ? double.Parse(testRest) * 1000 : 45000.0;
                var still = double.Parse(Environment.GetEnvironmentVariable("SEEK_IDLE_SECONDS") ?? "20") * 1000;
                if (Native.MemoryShort) wait = Math.Min(wait, 60000);
                var many = Loaded - Room;
                foreach (var t in Tabs.OrderBy(t => t.Seen).ToList())
                {
                    if (Showing(t))
                    {
                        t.Seen = Store.Now; t.Light = t.Seen;
                        // Once for each page that comes in, when nobody has touched anything for a while and nothing plays.
                        if (t.Core != null && !t.Loading && !t.Audible && !t.Floating && t.Swept < t.Landed && t.Seen - t.Landed > 10000 && Native.Idle > still) t.Sweep();
                        continue;
                    }
                    if (t.Page == null || t.Audible || t.Floating || t.Loading || t.Fetching > 0 || Talk.Waits(t)) continue;
                    // Just left. Pages of one site run together, so not beside one that is being looked at.
                    if (t.Swept < t.Seen && Store.Now - t.Seen > 2000 && !App.Windows.Any(w => w.Tabs.Any(o => o.Core != null && w.Showing(o) && Address.Site(o.SiteHost) == Address.Site(t.SiteHost)))) { t.Sweep(); t.Light = 0; } // which stirs all of it: handed back as soon as may be
                    if (t.Pinned && t.SpaceId == SpaceId || App.Store.Awake.Contains(t.SiteHost)) continue;
                    var away = Store.Now - t.Seen;
                    if (away >= (many > Room ? Math.Min(wait, 30000) : many > 0 ? Math.Min(wait, 2 * 60000) : wait) && !t.Private && !Panes.Contains(t) && Store.Now - t.Stayed > 60000 && await t.Doze(false)) { many--; Push(); }
                    else if (away >= rest) await t.Rest();
                }
                await Settle();
            }
            finally { sweeping = false; }
        }
        bool sweeping;

        /// The engine hands a hidden page's memory back to Windows, then takes much of it up again a little
        /// later and keeps it. Once every page in a process is at rest nothing there runs, so it is handed
        /// back for good; a page looked at again takes what it needs.
        static async Task Settle()
        {
            try
            {
                // A page left a moment ago still runs, and takes back what it goes on using.
                var left = App.Windows.SelectMany(w => w.Tabs.Where(t => t.Core != null && Store.Now - t.Light > 15000 && !t.Loading && !t.Audible && !t.Floating && !w.Showing(t) && Store.Now - t.Seen > 8000)).ToList();
                var still = new HashSet<uint>(App.Windows.SelectMany(w => w.Tabs).Where(t => t.Core != null && t.Core.IsSuspended).Concat(left).Select(t => t.Core.FrameId));
                foreach (var t in left) t.Light = Store.Now;
                if (still.Count == 0) return;
                foreach (var p in await App.Env.GetProcessExtendedInfosAsync())
                {
                    if (p.ProcessInfo.Kind != CoreWebView2ProcessKind.Renderer || p.AssociatedFrameInfos.Count == 0) continue;
                    var all = true;
                    foreach (var f in p.AssociatedFrameInfos) { var top = f; while (top.ParentFrameInfo != null) top = top.ParentFrameInfo; if (!still.Contains(top.FrameId)) { all = false; break; } }
                    if (all && Native.Memory(p.ProcessInfo.ProcessId) > 6000000) Native.Trim(p.ProcessInfo.ProcessId);
                }
            }
            catch (Exception x) { App.Log(x); }
        }

        public async void SleepNow(Tab t)
        {
            if (t == Active) { var next = Next(t); if (next == null) return; Show(next); }
            if (!await t.Doze(true)) Toast("That tab can't sleep"); else Toast("Asleep until you come back");
            Arrange(); Push();
        }

        // ---- What is kept

        public SavedWindow Saved()
        {
            var b = WindowState == FormWindowState.Normal && full == null ? Bounds : full != null ? before : RestoreBounds;
            return new SavedWindow
            {
                space = SpaceId, x = b.X, y = b.Y, w = b.Width, h = b.Height, max = full != null ? beforeState == FormWindowState.Maximized : WindowState == FormWindowState.Maximized || WindowState == FormWindowState.Minimized && wasMax,
                tabs = Tabs.Where(t => !t.Private && t.Url != "" && t.Url != "about:blank").Select(t => new SavedTab { url = t.Url, title = t.Title, name = t.Name, space = t.SpaceId, home = t.Home, pinned = t.Pinned, active = last.ContainsValue(t) }).ToList()
            };
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel) return;
            if (e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing || e.CloseReason == CloseReason.ApplicationExitCall)
            {
                // Windows closes them one by one; what comes back is all of them, as they were.
                if (!App.Ending) { App.Store.Save(true); App.Ending = true; }
                return;
            }
            if (e.CloseReason == CloseReason.UserClosing && !sure && Tabs.Any(t => t.Core != null)) { e.Cancel = true; LeaveWindow(); return; }
            if (App.Windows.Count == 1 && Downloads.Busy > 0 && !Anyway(Downloads.Busy == 1 ? "A file is still downloading. Close Seek and stop it?" : L.F("{0} files are still downloading. Close Seek and stop them?", Downloads.Busy))) { e.Cancel = true; return; }
            if (App.Windows.Count == 1 && Downloads.Asking > 0 && !Anyway("A downloaded file is waiting for you to keep it. Close Seek and lose it?")) { e.Cancel = true; return; }
            if (App.Windows.Count == 1) App.Store.Save(true);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            closing = true; clock.Stop(); cycling.Stop();
            Talk.Gone(this);
            if (Over != null) Over.End();
            if (App.Windows.Count == 1) App.Leave(); // nothing is kept going past the last window
            else if (!App.Quitting && !App.Ending) { var rest = App.Windows.First(w => w != this); rest.Shut(shut.Concat(Saved().tabs)); }
            foreach (var t in Tabs.ToList()) t.Sleep();
            if (shell.Page != null) shell.Page.Close();
            shell.Page = null;
            App.Closed(this);
        }

        // ---- The window's own edge, drawn by nobody

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (WindowState != FormWindowState.Minimized && full == null) wasMax = WindowState == FormWindowState.Maximized; Arrange(); Push(); }
        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            foreach (var h in Controls.OfType<Host>()) if (h.Page != null) h.Page.NotifyParentWindowPositionChanged();
            if (Over != null && Over.Visible) Over.Place();
            if (finder != null) finder.Place();
            if (nudge != null && nudge.Visible) nudge.Place();
            Talk.Show(this);
            Hover();
        }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (full != null) TopMost = true; Push(); BeginInvoke((Action)FocusPage); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (full != null) TopMost = false; BeginInvoke((Action)Push); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x83 && m.WParam != IntPtr.Zero) // WM_NCCALCSIZE: the page goes to the edge
            {
                if (WindowState == FormWindowState.Maximized && full == null || ((int)(long)GetStyle() & 0x01000000) != 0)
                {
                    var r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT));
                    var d = Dpi;
                    var pad = Native.GetSystemMetricsForDpi(92, d);
                    int x = Native.GetSystemMetricsForDpi(32, d) + pad, y = Native.GetSystemMetricsForDpi(33, d) + pad;
                    r.L += x; r.R -= x; r.T += y; r.B -= y;
                    Marshal.StructureToPtr(r, m.LParam, false);
                }
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == 0x84 && WindowState == FormWindowState.Normal && full == null) // WM_NCHITTEST
            {
                var p = PointToClient(new Point((short)((long)m.LParam & 0xffff), (short)((long)m.LParam >> 16 & 0xffff)));
                int b = Px(Edge + 2), c = Px(14), w = ClientSize.Width, h = ClientSize.Height;
                bool l = p.X < b, r = p.X >= w - b, t = p.Y < b, o = p.Y >= h - b;
                if (l || r || t || o)
                {
                    bool L = p.X < c, R = p.X >= w - c, T = p.Y < c, B = p.Y >= h - c;
                    m.Result = (IntPtr)(T && L ? 13 : T && R ? 14 : B && L ? 16 : B && R ? 17 : l ? 10 : r ? 11 : t ? 12 : 15);
                    return;
                }
            }
            base.WndProc(ref m);
            if (m.Msg == 0x231) Lifted(); else if (m.Msg == 0x232) PutDown(); // WM_ENTERSIZEMOVE, WM_EXITSIZEMOVE
            if (m.Msg == 0x2E0) { MinimumSize = new Size(Px(480), Px(360)); Arrange(); Push(); } // WM_DPICHANGED
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        IntPtr GetStyle() { return IsHandleCreated ? GetWindowLongPtr(Handle, -16) : IntPtr.Zero; }
    }

    /// The one small window everything else comes up in: the address, menus, settings, lists.
    class Overlay : Form
    {
        readonly Window owner;
        readonly Host host = new Host();
        public string View, What; // the kind of card, and which list it is
        public bool Fresh { get { return Store.Now - shownAt < 500; } }
        Rectangle wanted; // in the window's own units: x, y, width, height; x below zero is "centred on the page"
        int turn;
        readonly HashSet<string> drawn = new HashSet<string>();
        TaskCompletionSource<bool> ready = new TaskCompletionSource<bool>();
        public Action<Dictionary<string, object>> Answer;
        public string From; bool asked; public double ShutAt; // what opened it last, and when it went away

        public Overlay(Window window)
        {
            owner = window;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None; BackColor = owner.Ground; Owner = owner; Size = new Size(10, 10);
            Controls.Add(host);
        }

        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }

        /// The column opens this page itself, so the two share one process and its memory.
        public async void Adopt(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            var later = e.GetDeferral();
            try { await Prepare(); if (host.Page != null) e.NewWindow = host.Page.CoreWebView2; }
            catch (Exception x) { App.Log(x); }
            finally { later.Complete(); }
        }

        async Task Prepare()
        {
            // The column was drawn again, and this one with it.
            if (Visible) Shut();
            if (host.Page != null) { host.Page.Close(); host.Page = null; }
            if (ready.Task.IsCompleted) ready = new TaskCompletionSource<bool>();
            drawn.Clear();
            var round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);
            Window.DarkEdge(this);
            host.Bounds = new Rectangle(0, 0, 10, 10);
            var made = host.Handle;
            var o = App.Env.CreateCoreWebView2ControllerOptions();
            o.ProfileName = "Shell"; o.DefaultBackgroundColor = owner.Ground;
            var page = await App.Env.CreateCoreWebView2ControllerAsync(made, o);
            if (IsDisposed) { page.Close(); return; }
            host.Page = page; Idle(true);
            owner.Quiet(page, () => { });
            page.CoreWebView2.WebMessageReceived += (s, e) => Said(e.WebMessageAsJson);
        }

        /// Out of sight it is neither drawn nor given more memory than it needs.
        void Idle(bool on)
        {
            if (host.Page == null) return;
            if (on) host.Page.IsVisible = false;
            host.Page.CoreWebView2.MemoryUsageTargetLevel = on ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
        }

        public void Look()
        {
            BackColor = owner.Ground; if (host.Page != null) host.Page.DefaultBackgroundColor = owner.Ground;
            Tell(new { t = "look", dark = App.Dark });
        }

        public void Tell(object o) { if (host.Page != null) try { host.Page.CoreWebView2.PostWebMessageAsJson(Store.Write(o)); } catch (Exception) { } }

        /// The pages are about to be drawn again, in other words: what is opened meanwhile waits for them.
        public void Renew() { if (Visible) Shut(); if (ready.Task.IsCompleted) ready = new TaskCompletionSource<bool>(); asked = false; }
        /// The column is there, newly drawn: what it had opened before went with it.
        public void Again() { Renew(); if (host.Page != null) { host.Page.Close(); host.Page = null; } if (View != null) Fetch(); }
        /// The page for this window is made when it is first wanted, and not before.
        void Fetch() { if (!asked) asked = owner.Tell(new { t = "panel", html = App.Page("panel.html") }); }

        /// Draws the view first, hears how tall it came out, and only then appears.
        public async void Open(string view, object data, int width, int x = -1, int y = -1, IEnumerable<string> hosts = null)
        {
            View = view; What = data == null || data.GetType().GetProperty("what") == null ? null : data.GetType().GetProperty("what").GetValue(data) as string; var mine = ++turn;
            if (What == "memory") owner.Watch();
            if (!ready.Task.IsCompleted) { Fetch(); await ready.Task; if (mine != turn || View == null) return; }
            Idle(false);
            wanted = new Rectangle(x, y, width, wanted.Height);
            var s = owner.Scale1;
            if (!Visible) host.Bounds = new Rectangle(0, 0, (int)(width * s), (int)(700 * s));
            else host.Width = (int)(width * s);
            Tell(new { t = "view", view, data, dark = App.Dark, turn, icons = Icons(hosts), room = (int)(owner.ClientSize.Height / s) - 60 });
        }

        public Dictionary<string, string> Icons(IEnumerable<string> hosts) { return App.Store.Fresh(hosts, drawn); }
        public void Remark(string h) { drawn.Remove(h); }

        void Said(string json)
        {
            var m = Store.Read(json) as Dictionary<string, object>;
            if (m == null) return;
            var a = m["a"] as string;
            if (a == "ready") { ready.TrySetResult(true); return; }
            if (a == "size")
            {
                if (Convert.ToInt32(m["turn"]) != turn || View == null) return;
                wanted.Height = Convert.ToInt32(m["h"]);
                Place();
                if (!Visible) { Show(); Place(); host.Fill(true); }
                if (Convert.ToBoolean(m["first"])) { shownAt = Store.Now; Take(); Tell(new { t = "shown" }); }
            }
            else if (a == "shut") { Shut(); owner.FocusPage(); }
            else if (a == "answer") { var f = Answer; Answer = null; Shut(); if (f != null) f(m); owner.FocusPage(); } // not before: what it does may open another
            else owner.Said(json);
        }

        double shownAt;
        void Take() { Activate(); if (host.Page != null) host.Page.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); }

        public void Place()
        {
            var s = owner.Scale1; var card = owner.CardDip;
            int w = (int)Math.Round(wanted.Width * s), h = (int)Math.Round(wanted.Height * s);
            float x = wanted.X, y = wanted.Y;
            if (x < 0) { x = card.X + (card.Width - wanted.Width) / 2; y = View == "omni" ? card.Y + card.Height * 0.24f : card.Y + Math.Max(10, (card.Height - wanted.Height) * 0.4f); }
            var p = owner.PointToScreen(new Point((int)(x * s), (int)(y * s)));
            var area = Screen.FromHandle(owner.Handle).WorkingArea;
            p.X = Math.Max(area.Left + 4, Math.Min(p.X, area.Right - w - 4)); p.Y = Math.Max(area.Top + 4, Math.Min(p.Y, area.Bottom - h - 4));
            Bounds = new Rectangle(p.X, p.Y, w, h);
            host.Bounds = new Rectangle(0, 0, w, h);
        }

        public void Shut()
        {
            View = What = null; Answer = null;
            if (Visible) { Hide(); ShutAt = Store.Now; }
            Idle(true);
            Tell(new { t = "gone" });
        }

        protected override void OnDeactivate(EventArgs e) 
        {
            base.OnDeactivate(e); owner.Push();
            // Asked a moment later: until this is over, Windows still calls this window the active one
            // when it is Seek's own window that was clicked.
            if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)(async () =>
            {
                if (!Visible || Form.ActiveForm == this) return;
                if (Store.Now - shownAt < 500)
                {
                    // Just up, the focus is still being handed about and for a moment nobody has it: see where
                    // it lands. A press on the page underneath says so itself.
                    var mine = turn;
                    await Task.Delay(200);
                    if (mine != turn || IsDisposed || !Visible || Form.ActiveForm == this) return;
                    if (Native.Front) { Take(); return; }
                }
                Shut();
            }));
        }
        public void End() { if (host.Page != null) host.Page.Close(); host.Page = null; Dispose(); }
    }
}
