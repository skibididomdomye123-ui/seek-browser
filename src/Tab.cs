using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Seek
{
    /// The bit of window a page is drawn in, with its corners cut round.
    class Host : Control
    {
        public CoreWebView2Controller Page;
        public int Corner;
        /// Gives the page all of the room there is, and shows it or not as the window is.
        public void Fill(bool seen)
        {
            if (Page == null) return;
            Page.Bounds = new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height));
            if (Page.IsVisible == seen) Page.IsVisible = !seen;
            Page.IsVisible = seen;
        }
        public Host() { SetStyle(ControlStyles.Selectable, false); TabStop = false; }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Shape();
            if (Page != null && Width > 0 && Height > 0) Page.Bounds = new Rectangle(0, 0, Width, Height);
        }
        public void Shape()
        {
            if (Width <= 0 || Height <= 0) return;
            var old = Region;
            if (Corner <= 0) Region = null;
            else using (var p = new GraphicsPath())
            {
                int d = Corner * 2, w = Width, h = Height;
                p.AddArc(0, 0, d, d, 180, 90); p.AddArc(w - d, 0, d, d, 270, 90);
                p.AddArc(w - d, h - d, d, d, 0, 90); p.AddArc(0, h - d, d, d, 90, 90);
                p.CloseFigure();
                Region = new Region(p);
            }
            if (old != null) old.Dispose();
        }
    }

    /// One page. It costs nothing until it is looked at: the engine behind it is made then.
    class Tab
    {
        public readonly string Id = Store.NewId();
        public Window Window;
        public string Nav = "", Url = "", Title = "", Name, SpaceId, Home;
        public bool Pinned, Private, Loading, Audible, Reading, Floating, Muted;
        int step; public double Seen = Store.Now; public double Light, Stayed, Began, Landed, Swept; // when it last handed back its memory, and when it was last found unfit for sleep
        public int Blocked, Fetching;
        public List<Tab> Split;
        public Tab Opener;
        public string FailedAt; public CoreWebView2WebErrorStatus FailedWhy; public double Failed;
        public int Spoke; public bool Hushed; // how often the page has put a question up, and that it may no more
        public Host Host;
        public CoreWebView2Controller Page;
        public CoreWebView2 Core { get { return Page == null ? null : Page.CoreWebView2; } }
        Task making;
        string startScript;
        double wakeScroll = -1;
        readonly List<string> back = new List<string>();
        List<string> ahead = new List<string>();
        // Going along the trail from before a sleep: where to, and that the next navigation is that one.
        string along; bool own; ulong trip;

        public bool Blank { get { return Url == "" && Page == null; } }
        /// seek://setup, drawn by the column's own page like an empty tab, so it costs no engine of its own.
        public bool Setup;
        public bool Empty { get { return Blank && !Setup; } }
        public bool Asleep { get { return Page == null && Url != ""; } }
        public string Label
        {
            get
            {
                if (!string.IsNullOrEmpty(Name)) return Name;
                if (!string.IsNullOrWhiteSpace(Title) && Title != "about:blank") return Title;
                return Setup ? L.T("Set up Seek") : Url == "" ? L.T("New tab") : Address.Host(Url) != "" ? Address.Host(Url) : Url;
            }
        }
        public string SiteHost { get { return Address.Host(Url); } }
        public bool CanBack { get { return Core != null && along == null && Core.CanGoBack || back.Count > 0; } }
        public bool CanForward { get { return Core != null && along == null && Core.CanGoForward || ahead.Count > 0; } }

        public async Task Ready()
        {
            var m = making ?? (making = Make());
            try { await m; }
            catch (Exception)
            {
                // Not kept, or the tab could never be opened again.
                if (making == m) { var h = Host; making = null; Host = null; Page = null; if (h != null) { Window.Controls.Remove(h); h.Dispose(); } }
                throw;
            }
        }

        async Task Make()
        {
            Host = new Host { Visible = false, BackColor = Window.Ground };
            Window.Controls.Add(Host);
            Host.BringToFront();
            var o = App.Env.CreateCoreWebView2ControllerOptions();
            o.IsInPrivateModeEnabled = Private;
            o.DefaultBackgroundColor = Color.White; // as every browser: a page without colours of its own is black on white
            var page = await App.Env.CreateCoreWebView2ControllerAsync(Host.Handle, o);
            if (Host == null || Host.IsDisposed) { page.Close(); return; }
            Page = page; Host.Page = page;
            page.Bounds = new Rectangle(0, 0, Math.Max(1, Host.Width), Math.Max(1, Host.Height));
            page.IsVisible = Host.Visible;
            page.AcceleratorKeyPressed += (s, e) => Window.KeyPressed(s, e); // whichever window it is in by then
            page.GotFocus += (s, e) => Window.Focused(this);
            page.ZoomFactorChanged += (s, e) =>
            {
                // Word of it comes late. What Seek set itself is noted where it is set; this is for the wheel.
                if (Page == page && Math.Abs(page.ZoomFactor - zoomSet) > .01) Zoomed(page.ZoomFactor);
            };
            var core = page.CoreWebView2;
            // A page can outlive its tab while a download finishes; the tab no longer listens to it then.
            Func<bool> mine = () => Page == page;
            core.Settings.IsPasswordAutosaveEnabled = !Private;
            core.Settings.IsGeneralAutofillEnabled = !Private;
            Talk.Mind(this, core, mine);
            if (Muted) core.IsMuted = true;
            core.Profile.PreferredColorScheme = App.Dark ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
            core.NavigationStarting += (s, e) => { if (mine()) Starting(s, e); };
            core.SourceChanged += (s, e) =>
            {
                if (!mine()) return;
                Url = core.Source == "about:blank" ? Url : core.Source;
                if (!Private && !e.IsNewDocument) App.Store.Visited(Url, core.DocumentTitle, true);
                Window.Push();
            };
            core.ContentLoading += (s, e) => { if (!mine()) return; Talk.Drop(this); Spoke = 0; Hushed = false; Loading = true; Window.FoundGone(this); Window.Push(); Tidy(); };
            core.DocumentTitleChanged += (s, e) =>
            {
                if (!mine()) return;
                Title = core.DocumentTitle;
                if (!Private) App.Store.Visited(Url, Title, false);
                Window.Push();
            };
            core.NavigationCompleted += (s, e) => { if (mine()) Completed(s, e); };
            core.FaviconChanged += async (s, e) => { try { if (mine()) await Icon(); } catch (Exception) { } };
            core.IsDocumentPlayingAudioChanged += (s, e) => { if (!mine()) return; Audible = core.IsDocumentPlayingAudio; Window.Push(); };
            core.IsMutedChanged += (s, e) => { if (!mine()) return; Muted = core.IsMuted; Window.Push(); };
            core.HistoryChanged += (s, e) => { if (mine()) Window.Push(); };
            core.NewWindowRequested += (s, e) => { if (mine()) NewWindow(s, e); else e.Handled = true; };
            core.WindowCloseRequested += (s, e) => { if (mine()) Window.BeginInvoke((Action)(() => Window.Close(this, true))); };
            core.ContainsFullScreenElementChanged += (s, e) => { if (mine()) Window.FullScreen(this, core.ContainsFullScreenElement); };
            core.SaveAsUIShowing += (s, e) => { if (mine()) Downloads.SaveAs(this, e); else e.Cancel = true; };
            core.IsDefaultDownloadDialogOpenChanged += (s, e) => { if (core.IsDefaultDownloadDialogOpen) core.CloseDefaultDownloadDialog(); }; // Seek has its own
            core.DownloadStarting += (s, e) => { if (mine()) Downloads.Start(this, page, e); else e.Cancel = true; };
            core.ProcessFailed += (s, e) =>
            {
                if (mine() && e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                    Window.BeginInvoke((Action)(() => 
                    {
                        // Once more by itself; a page that does it again at once would go on for ever.
                        var again = Store.Now - crashed < 20000; crashed = Store.Now; Sleep();
                        if (!again) { Window.Toast("That page stopped working"); Window.Show(Window.Active); return; }
                        Window.Arrange(); Window.Push(); Window.Say(L.T("This page keeps stopping"), "Try again", () => { crashed = 0; Window.Show(this); });
                    }));
            };
            core.WebMessageReceived += (s, e) => { if (mine()) Said(s, e); };
            core.ContextMenuRequested += (s, e) => { if (mine()) Window.PageMenu(this, e); };
            await Shield.Guard(this, core);
            if (Page != page) return;
            await Wardrobe();
        }

        double crashed;
        /// The way back from here, and a closed tab given its own again.
        public async Task<List<string>> Past()
        {
            try { return Core == null || along != null ? back.ToList() : back.Concat((await Trail())[0]).ToList(); } catch (Exception) { return back.ToList(); }
        }
        public void Return(List<string> trail, double y) { if (trail != null) back.AddRange(trail); if (y > 0) wakeScroll = y; }

        double zoomSet = 1;
        void Zoomed(double z)
        {
            zoomSet = z;
            if (Private || SiteHost == "") return;
            if (Math.Abs(z - 1) < .01) App.Store.Zoom.Remove(SiteHost); else App.Store.Zoom[SiteHost] = z;
            App.Store.Touch();
        }
        public void Zoom(double z) { Zoomed(z); Page.ZoomFactor = z; }

        void Starting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            Loading = true; Blocked = 0; Began = Store.Now;
            // A headline followed from reading mode opens in it too.
            if (!e.IsRedirected) readOn = Reading && e.IsUserInitiated && Address.Site(Address.Host(e.Uri)) == Address.Site(SiteHost);
            Reading = false; Nav = e.Uri;
            if (along != null && e.Uri == along) { trip = e.NavigationId; own = false; } else if (own) own = false; else if (!e.IsRedirected && e.NavigationKind == CoreWebView2NavigationKind.NewDocument) ahead.Clear();
            Dress(e.Uri);
            Window.Push();
        }

        bool readOn;

        /// What the lists hide on this site alone. Nothing has been drawn yet when it goes on.
        async void Tidy()
        {
            try { var host = Address.Host(Core.Source); var css = await Shield.For(host); if (css != "" && Core != null) await Core.ExecuteScriptAsync(Scripts.Tidy(host, css)); }
            catch (Exception x) { App.Log(x); }
        }

        async void Dress(string url)
        {
            try
            {
                var host = Address.Host(url);
                if (Core == null) return;
                double z;
                if (!App.Store.Zoom.TryGetValue(host, out z)) z = 1;
                zoomSet = z;
                if (Math.Abs(Page.ZoomFactor - z) > .01) Page.ZoomFactor = z;
                await Core.CallDevToolsProtocolMethodAsync("Emulation.setAutoDarkModeOverride", App.Store.Darkened.Contains(host) ? "{\"enabled\":true}" : "{}");
            }
            catch (Exception x) { App.Log(x); }
        }

        /// What you hid and restyled, by site. Handed over before the tab goes anywhere,
        /// so it is on before a page has drawn anything, however fast the page comes.
        async Task Wardrobe()
        {
            var id = await Core.AddScriptToExecuteOnDocumentCreatedAsync(Scripts.Wear() + Scripts.Shop + Scripts.Keep);
            var old = startScript; startScript = id;
            if (old != null && Core != null) Core.RemoveScriptToExecuteOnDocumentCreated(old);
        }

        /// The same again in every open page, after a change.
        public static async Task Redress()
        {
            foreach (var t in App.Windows.SelectMany(w => w.Tabs).Where(t => t.Core != null).ToList())
                try { if (t.Core.IsSuspended) t.Core.Resume(); await t.Wardrobe(); if (t.Core != null) { t.Dress(t.Url); await t.Core.ExecuteScriptAsync(Scripts.Wear() + Scripts.Bare(t.SiteHost)); } }
                catch (Exception x) { App.Log(x); }
        }

        async void Completed(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            Loading = false; Nav = Url; Stayed = 0; Landed = Store.Now; Ease.Stir();
            // Under load the word of a new title can come before the page it belongs to is counted as here.
            if (Core != null && Core.DocumentTitle != "") Title = Core.DocumentTitle;
            try
            {
                if (along != null && e.NavigationId == trip) // not the page before it, whose word can come late
                {
                    // The trail is Seek's to keep until the page goes somewhere new; the engine starts counting from here.
                    var mine = step;
                    await Core.CallDevToolsProtocolMethodAsync("Page.resetNavigationHistory", "{}");
                    if (mine == step) along = null; // or you have gone back again meanwhile, and that page does this itself
                }
                if (readOn && e.IsSuccess) Window.Read(this, true);
                readOn = false;
                if (e.IsSuccess && !Private) App.Store.Visited(Url, Title, true);
                if (wakeScroll > 0)
                {
                    var y = wakeScroll; wakeScroll = -1;
                    await Core.ExecuteScriptAsync("scrollTo(0," + y.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")");
                }
                await Icon();
            }
            catch (Exception) { }
            try { if (!e.IsSuccess && Core != null) { var said = Talk.Broken(this, e.WebErrorStatus, e.HttpStatusCode, Nav); if (said != null) await Core.ExecuteScriptAsync(said); } } catch (Exception x) { App.Log(x); }
            Window.Push(); App.Store.Touch();
        }

        async Task Icon()
        {
            var host = SiteHost;
            if (Core == null || host == "" || string.IsNullOrEmpty(Core.FaviconUri)) return;
            using (var s = await Core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png))
            {
                if (s == null) return;
                var m = new MemoryStream();
                await s.CopyToAsync(m);
                if (m.Length == 0 || m.Length > 80000 || host != SiteHost) return;
                var data = "data:image/png;base64," + Convert.ToBase64String(m.ToArray());
                if (Private) { Window.Mark(host, data); return; }
                string had;
                if (App.Store.Icons.TryGetValue(host, out had) && had == data) return;
                App.Store.Icons[host] = data; App.Store.IconsMoved = true;
                App.Everyone(w => w.Remark(host));
                App.Store.Touch();
            }
        }

        /// Sites let open windows by themselves, until Seek is closed.
        static readonly HashSet<string> popups = new HashSet<string>();

        async void NewWindow(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;
            if (!e.IsUserInitiated && !popups.Contains(SiteHost))
            {
                string host = SiteHost, to = e.Uri; var web = Address.IsWeb(to);
                Window.Say(L.F("A pop-up from {0} was stopped", host), web ? "Open" : "Allow", () => { popups.Add(host); if (web) Window.Show(Window.Add(new Tab { Private = Private, Opener = this, Url = to }, this)); });
                return;
            }
            var behind = Native.Down(0x11) && !Native.Down(0x10) || (Native.GetKeyState(0x04) & 0x8000) != 0;
            if (behind && Window.Crowded && Address.IsWeb(e.Uri))
            {
                // Enough pages are loaded already: this one waits, costing nothing, until it is looked at.
                Window.Add(new Tab { Private = Private, Opener = this, Url = e.Uri }, this); Window.Push();
                return;
            }
            var later = e.GetDeferral();
            try
            {
                var tab = Window.Add(new Tab { Private = Private, Opener = this, Url = string.IsNullOrEmpty(e.Uri) ? "about:blank" : e.Uri }, this);
                await tab.Ready();
                if (tab.Core != null) e.NewWindow = tab.Core;
                if (!behind) Window.Show(tab); else Window.Push();
            }
            catch (Exception x) { App.Log(x); }
            finally { later.Complete(); }
        }

        /// A page can say whether it took a Ctrl+S just pressed. Otherwise it can only speak while you are picking something to hide on it, and only about itself; the Web Store also when you press its button;
        /// and in reading mode, about how you like to read.
        void Said(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.WebMessageAsJson == "\"seek:save\"" || e.WebMessageAsJson == "\"seek:kept\"") { Window.Offered(this, e.WebMessageAsJson == "\"seek:kept\""); return; }
            var shop = e.Source.StartsWith("https://chromewebstore.google.com/");
            if (!shop && (Window.Hiding != this && !Reading || Address.Host(e.Source) != SiteHost)) return;
            Dictionary<string, object> m;
            try { m = Store.Read(e.WebMessageAsJson) as Dictionary<string, object>; } catch (Exception) { return; }
            if (m == null || !m.ContainsKey("seek")) return;
            var what = m["seek"] as string;
            if (what == "install") { if (shop && m.ContainsKey("id")) Window.Install(m["id"] as string); return; }
            if (what == "reader")
            {
                if (!Reading) return;
                object o; var p = App.Store.Prefs;
                if (m.TryGetValue("size", out o) && o is int) p.readSize = Math.Max(14, Math.Min(28, (int)o));
                if (m.TryGetValue("tone", out o) && new[] { "light", "sepia", "dark" }.Contains(o as string)) p.readTone = (string)o;
                if (m.ContainsKey("off")) { Reading = false; Window.Push(); }
                App.Store.Touch(); return;
            }
            if (Window.Hiding != this) return;
            if (what == "done") { Window.Hiding = null; Window.Push(); return; }
            if (what == "list") { Window.Hiding = null; Window.Push(); Window.Panels("hidden"); return; }
            var selector = m.ContainsKey("selector") ? m["selector"] as string : null;
            if (string.IsNullOrWhiteSpace(selector) || selector.Length > 600 || selector.IndexOfAny(new[] { '{', '}', '<' }) >= 0) return;
            List<Veil> list;
            if (!App.Store.Hidden.TryGetValue(SiteHost, out list)) App.Store.Hidden[SiteHost] = list = new List<Veil>();
            list.RemoveAll(v => v.selector == selector);
            var label = (m.ContainsKey("label") ? m["label"] as string : null) ?? selector;
            if (what == "hide") list.Add(new Veil { selector = selector, label = label.Length > 80 ? label.Substring(0, 80) : label });
            if (list.Count == 0) App.Store.Hidden.Remove(SiteHost);
            App.Store.Save(false);
            Wear(SiteHost);
        }
        async void Wear(string site) { try { var now = Scripts.Wear(); foreach (var t in App.Windows.SelectMany(w => w.Tabs).Where(t => t.Core != null && !t.Core.IsSuspended && t.SiteHost == site).ToList()) await t.Core.ExecuteScriptAsync(now); foreach (var t in App.Windows.SelectMany(w => w.Tabs).Where(t => t.Core != null).ToList()) { if (t.Core.IsSuspended) t.Core.Resume(); await t.Wardrobe(); } } catch (Exception x) { App.Log(x); } }

        public async void Go(string url)
        {
            if (Address.IsSetup(url)) { Window.OpenSetup(); return; }
            try
            {
                Setup = false; Url = url; Loading = true;
                await Ready();
                if (Core == null) return;
                Core.Navigate(url);
            }
            catch (ArgumentException) { Loading = false; Window.Toast("That address doesn't work"); }
            catch (Exception x) { Loading = false; App.Log(x); }
        }

        /// Brings a sleeping page back where it was.
        public async Task Wake() { var fresh = Page == null; await Ready(); if (fresh && Core != null && Url != "" && Url != "about:blank" && Core.Source == "about:blank") { own = true; Core.Navigate(Url); } }

        /// The pages the engine has before this one, and after it.
        async Task<List<string>[]> Trail()
        {
            var h = Store.Read(await Core.CallDevToolsProtocolMethodAsync("Page.getNavigationHistory", "{}")) as Dictionary<string, object>;
            if (h == null) return new[] { new List<string>(), new List<string>() };
            var at = Convert.ToInt32(h["currentIndex"]);
            var urls = ((object[])h["entries"]).Select(x => (string)((Dictionary<string, object>)x)["url"]).ToList();
            return new[] { urls.Take(at).Where(Address.IsWeb).ToList(), urls.Skip(at + 1).Where(Address.IsWeb).ToList() };
        }

        public async void Back()
        {
            try
            {
                if (Core == null || making != null && !making.IsCompleted) { if (Url == "") return; await Wake(); if (Core == null) return; } // asleep, or only just waking
                if (along == null && Core.CanGoBack) { Core.GoBack(); return; }
                if (back.Count == 0) { if (Opener != null && Window.Tabs.Contains(Opener)) { var o = Opener; Window.Close(this, true); Window.Show(o); } return; }
                var here = along ?? Url; var after = along == null ? (await Trail())[1] : new List<string>();
                if (Core == null || back.Count == 0) return;
                ahead.InsertRange(0, new[] { here }.Concat(after));
                var to = back[back.Count - 1]; back.RemoveAt(back.Count - 1);
                along = to; step++; own = true; Core.Navigate(to);
            }
            catch (Exception x) { App.Log(x); }
        }
        public async void Forward()
        {
            try
            {
                if (Core == null || making != null && !making.IsCompleted) { if (Url == "") return; await Wake(); if (Core == null) return; } // asleep, or only just waking
                if (along == null && Core.CanGoForward) { Core.GoForward(); return; }
                if (ahead.Count == 0) return;
                var here = along ?? Url; var before = along == null ? (await Trail())[0] : new List<string>();
                if (Core == null || ahead.Count == 0) return;
                back.AddRange(before.Concat(new[] { here }));
                var to = ahead[0]; ahead.RemoveAt(0);
                along = to; step++; own = true; Core.Navigate(to);
            }
            catch (Exception x) { App.Log(x); }
        }
        /// For a pin put down: it starts afresh from its own page.
        public void Fresh() { back.Clear(); ahead.Clear(); }

        /// Has the page's scripts clear away what they have finished with, which they would otherwise leave until they needed
        /// the room. The page stands still for it, a tenth of a second for a big one, so only when that can't be noticed.
        /// Nobody waits for the answer: a page that hangs never gives one.
        public async void Sweep()
        {
            Swept = Store.Now;
            try { if (Core != null && !Core.IsSuspended) await Core.CallDevToolsProtocolMethodAsync("HeapProfiler.collectGarbage", "{}"); }
            catch (Exception x) { App.Log(x); } // closed in between
        }

        /// The step before sleep: the page stays, whole, and stops running until it is looked at.
        public async Task Rest()
        {
            try
            {
                if (Core == null || Core.IsSuspended || Window.Showing(this)) return;
                var m = await Scripts.Look(Core);
                // A page that may use the microphone or camera could be on a call.
                if (m == null || Convert.ToBoolean(m["live"]) || Core == null || Window.Showing(this) || Page.IsVisible) return;
                await Core.TrySuspendAsync(); // may decline, and is asked again next time round
            }
            catch (Exception x) { App.Log(x); }
        }

        /// Gives the page's memory back, keeping its address, its place and the way back.
        public async Task<bool> Doze(bool asked)
        {
            if (Core == null || Private) return false;
            try
            {
                if (Url == "about:blank") return false; // written by the page that opened it, and nowhere else
                if (Core.IsSuspended) Core.Resume();
                var m = await Scripts.Look(Core);
                if (m == null || Core == null || !asked && (Window.Panes.Contains(this) || Convert.ToBoolean(m["typed"]) || Convert.ToBoolean(m["live"]))) { if (!Window.Panes.Contains(this)) Stayed = Store.Now; return false; }
                var y = Convert.ToDouble(m["y"]);
                if (along == null)
                {
                    var trail = await Trail();
                    if (Core == null) return false;
                    back.AddRange(trail[0]); ahead = trail[1].Concat(ahead).ToList();
                }
                Sleep();
                wakeScroll = y;
                return true;
            }
            catch (Exception x) { App.Log(x); return false; }
        }

        public void Sleep()
        {
            if (Window != null) Window.FullScreen(this, false);
            Talk.Drop(this);
            var p = Page; var h = Host; along = null; own = false;
            Page = null; Host = null; making = null; startScript = null;
            Loading = false; Audible = false; Reading = false; wakeScroll = -1;
            if (p != null && !Downloads.Keep(p)) try { p.Close(); } catch (Exception) { }
            if (h != null) { h.Page = null; if (Window != null) Window.Controls.Remove(h); h.Dispose(); }
        }
    }
}
