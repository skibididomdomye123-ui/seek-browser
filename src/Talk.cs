using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace Seek
{
    /// What a page, or the engine for it, wants to know from you. It waits with its page and holds up no other.
    class Question
    {
        public Tab Tab; public Window Window; // one of a page, or of a whole window
        public string Head, Text, Name;
        public bool Quiet; // comes up without taking the keyboard, for you may be typing
        public List<Func<float, Field>> Fields = new List<Func<float, Field>>();
        public List<KeyValuePair<string, Action<Card>>> Answers = new List<KeyValuePair<string, Action<Card>>>(); // the last is the one Enter takes
        public Action Dropped; // nobody will answer any more; also what Esc does
        public Card Card;
        public Window Where { get { return Tab != null ? Tab.Window : Window; } }
        public Question Answer(string word, Action<Card> run) { Answers.Add(new KeyValuePair<string, Action<Card>>(word, run)); return this; }
    }

    class Card : Sheet
    {
        readonly Question q; public readonly List<Field> Fields = new List<Field>();
        protected override bool ShowWithoutActivation { get { return q.Quiet || !App.Windows.Any(w => w.ContainsFocus); } }
        public Card(Window w, Question about) : base(w)
        {
            q = about; AccessibleName = Text = L.T(q.Name); AccessibleRole = AccessibleRole.Dialog;
            int wide = Px(340), y = Px(18);
            Handle1(this);
            if (q.Head != null) { var h = Words(q.Head, Ink.Face(13, S, true), Ink.Text, wide); h.Location = new Point(Px(20), y); Controls.Add(h); y = h.Bottom + Px(6); }
            if (!string.IsNullOrEmpty(q.Text))
            {
                var t = Words(q.Text, Ink.Face(12.5, S), q.Head == null ? Ink.Text : Ink.Muted, wide); var most = Px(260);
                if (t.Height <= most) { t.Location = new Point(Px(20), y); Controls.Add(t); y = t.Bottom; }
                else
                {
                    var room = new Scroll(S) { BackColor = Ink.Ground, Bounds = new Rectangle(Px(20), y, wide + Px(12), most) };
                    room.Inside.BackColor = Ink.Ground; room.Inside.Size = t.Size; room.Inside.Controls.Add(t); room.Bar(); Controls.Add(room); y = room.Bottom;
                }
                y += Px(4);
            }
            foreach (var make in q.Fields) { var f = make(S); f.Width = wide; f.Box.Width = wide - Px(22); f.Location = new Point(Px(20), y + Px(8)); Controls.Add(f); Fields.Add(f); y = f.Bottom; }
            y += Px(16); var x = Px(20) + wide + Px(4); var n = 0;
            foreach (var a in Enumerable.Reverse(q.Answers))
            {
                var run = a.Value; var b = new Tap(L.T(a.Key), n == 0 ? Tap.As.Solid : Tap.As.Small, S, () => Finish(run)); b.Height = Px(30);
                x -= b.Width; b.Location = new Point(x, y); x -= Px(8); b.TabIndex = 10 + n; Controls.Add(b);
                if (n++ == 0) { AcceptButton = b; ActiveControl = Fields.Count > 0 ? (Control)Fields[0].Box : b; }
            }
            ClientSize = new Size(wide + Px(40), y + Px(30) + Px(16));
        }
        Label Words(string t, Font f, Color c, int wide)
        {
            if (t.Length > 4000) t = t.Substring(0, 4000) + "…"; // a page can say as much as it likes
            var l = new Label { Text = t, Font = f, ForeColor = c, BackColor = Ink.Ground, UseMnemonic = false, Size = new Size(wide, TextRenderer.MeasureText(t, f, new Size(wide, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height + Px(3)) };
            Handle1(l); return l;
        }
        void Finish(Action<Card> run) { if (Talk.Remove(q)) Talk.End(q, () => run(this)); }
        public void Place()
        {
            var host = q.Tab == null ? null : q.Tab.Host; var w = q.Where; Rectangle on;
            if (host != null) on = host.RectangleToScreen(host.ClientRectangle);
            else { var c = w.CardDip; on = w.RectangleToScreen(new Rectangle(Px(c.X), Px(c.Y), Px(c.Width), Px(c.Height))); }
            Put(new Point(on.X + (on.Width - Width) / 2, q.Tab != null ? on.Y + Px(12) : on.Bottom - Height - Px(18)));
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape) { Finish(c => { if (q.Dropped != null) q.Dropped(); }); return true; } return base.ProcessCmdKey(ref m, k); }
        protected override void OnFormClosing(FormClosingEventArgs e) { base.OnFormClosing(e); if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Finish(c => { if (q.Dropped != null) q.Dropped(); }); } }
    }

    /// All that is being asked, and the places where the engine would have asked by itself, in the look of Edge.
    static class Talk
    {
        static readonly List<Question> all = new List<Question>();
        public static bool Waits(Tab t) { return all.Any(q => q.Tab == t); }

        public static void Put(Question q)
        {
            if (q.Where == null || q.Where.IsDisposed) { if (q.Dropped != null) q.Dropped(); return; }
            all.Add(q); Show(q.Where);
            var t = q.Tab;
            if (t != null && !t.Window.Showing(t)) t.Window.Say(L.F("{0} is waiting for an answer", t.Label), "Show", () => { if (t.Window != null && t.Window.Tabs.Contains(t)) t.Window.Show(t); });
        }
        public static bool Remove(Question q) { return all.Remove(q); }
        /// The answer goes first, then the card, then the next of them comes up.
        public static void End(Question q, Action last)
        {
            try { if (last != null) last(); } catch (Exception x) { App.Log(x); }
            var c = q.Card; q.Card = null; var w = q.Where; var back = c != null && c.ContainsFocus;
            if (c != null) { c.Hide(); c.Dispose(); }
            if (w == null || w.IsDisposed) return;
            Show(w);
            if (back && !all.Any(o => o.Card != null && o.Card.ContainsFocus)) { w.Activate(); var t = w.Active; if (t != null && t.Page != null) try { t.Page.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch (Exception) { } }
        }
        /// The page that asked has gone.
        public static void Drop(Tab t) { foreach (var q in all.Where(q => q.Tab == t).ToList()) if (Remove(q)) End(q, q.Dropped); }
        public static void Drop(Question q) { if (q != null && Remove(q)) End(q, null); }
        public static void Gone(Window w) { foreach (var q in all.Where(q => q.Window == w).ToList()) if (Remove(q)) End(q, q.Dropped); }

        static bool showing;
        /// The first question of each page that can be seen, and no other.
        public static void Show(Window w)
        {
            if (showing || all.Count == 0) return;
            showing = true;
            try
            {
                var had = new HashSet<object>();
                foreach (var q in all.Where(q => q.Where == w).ToList())
                {
                    var on = w.WindowState != FormWindowState.Minimized && w.Visible && (q.Tab == null || w.Showing(q.Tab)) && had.Add((object)q.Tab ?? w);
                    if (q.Card != null && q.Card.Owner != w) { q.Card.Dispose(); q.Card = null; } // the tab has moved to another window
                    if (!on) { if (q.Card != null && q.Card.Visible) q.Card.Hide(); continue; }
                    if (q.Card == null) q.Card = new Card(w, q);
                    q.Card.Place(); if (!q.Card.Visible) q.Card.Show();
                }
            }
            catch (Exception x) { App.Log(x); }
            finally { showing = false; }
        }

        static string From(string url) { var h = Address.Host(url); return h != "" ? h : L.T("This page"); }
        static void Done(CoreWebView2Deferral d, Action set) { try { set(); } catch (Exception) { } try { d.Complete(); } catch (Exception) { } } // it may have closed meanwhile

        /// Everything the engine would put up in its own look for a page, put up in Seek's.
        public static void Mind(Tab tab, CoreWebView2 core, Func<bool> mine)
        {
            core.Settings.AreDefaultScriptDialogsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsBuiltInErrorPageEnabled = false;
            core.ScriptDialogOpening += (s, e) => { if (mine()) Dialog(tab, e); else if (e.Kind == CoreWebView2ScriptDialogKind.Beforeunload) e.Accept(); };
            core.PermissionRequested += (s, e) => { if (mine()) Permission(tab, e); };
            core.BasicAuthenticationRequested += (s, e) => { if (mine()) SignIn(tab, e); else e.Cancel = true; };
            core.LaunchingExternalUriScheme += (s, e) => { e.Cancel = true; if (mine()) Outside(tab, e.Uri, e.InitiatingOrigin); };
            core.ServerCertificateErrorDetected += (s, e) => { try { Certificate(e); } catch (Exception x) { App.Log(x); } };
            core.StatusBarTextChanged += (s, e) => { if (mine() && tab.Window != null) tab.Window.Under(tab, core.StatusBarText); };
        }

        static void Dialog(Tab tab, CoreWebView2ScriptDialogOpeningEventArgs e)
        {
            var leave = e.Kind == CoreWebView2ScriptDialogKind.Beforeunload; var alert = e.Kind == CoreWebView2ScriptDialogKind.Alert; var prompt = e.Kind == CoreWebView2ScriptDialogKind.Prompt;
            if (tab.Hushed && !leave) { if (alert) e.Accept(); return; }
            var d = e.GetDeferral();
            var q = new Question { Tab = tab, Name = "A page asks", Head = leave ? L.T("Leave this page?") : L.F("{0} says", From(e.Uri)), Text = leave ? L.T("What you wrote here may not be saved.") : e.Message };
            q.Dropped = () => Done(d, () => { if (alert) e.Accept(); });
            if (prompt) { var given = e.DefaultText; q.Fields.Add(f => new Field(L.T("Answer"), "", given, 340, f)); }
            // A page that goes on and on can be stopped.
            if (!leave && ++tab.Spoke > 1) q.Answer("Stop it asking", c => { tab.Hushed = true; q.Dropped(); });
            if (leave) q.Answer("Leave", c => Done(d, e.Accept)).Answer("Stay", c => q.Dropped());
            else { if (!alert) q.Answer("Cancel", c => q.Dropped()); q.Answer("OK", c => Done(d, () => { if (prompt) e.ResultText = c.Fields[0].Box.Text; e.Accept(); })); }
            Put(q);
        }

        static readonly Dictionary<CoreWebView2PermissionKind, string> wishes = new Dictionary<CoreWebView2PermissionKind, string>
        {
            { CoreWebView2PermissionKind.Camera, "Use your camera" }, { CoreWebView2PermissionKind.Microphone, "Use your microphone" }, { CoreWebView2PermissionKind.Geolocation, "Know where you are" },
            { CoreWebView2PermissionKind.Notifications, "Send you notifications" }, { CoreWebView2PermissionKind.ClipboardRead, "See what you have copied" }, { CoreWebView2PermissionKind.MultipleAutomaticDownloads, "Download several files" },
            { CoreWebView2PermissionKind.FileReadWrite, "Change files you opened with it" }, { CoreWebView2PermissionKind.LocalFonts, "See the fonts on this PC" }, { CoreWebView2PermissionKind.MidiSystemExclusiveMessages, "Control your MIDI devices" },
            { CoreWebView2PermissionKind.WindowManagement, "Place windows on your screens" }, { CoreWebView2PermissionKind.LocalNetwork, "Reach devices on your network" }, { CoreWebView2PermissionKind.LoopbackNetwork, "Reach programs on this PC" },
        };
        public static string Wish(CoreWebView2PermissionKind k) { string w; return wishes.TryGetValue(k, out w) ? L.T(w) : k.ToString(); }

        static void Permission(Tab tab, CoreWebView2PermissionRequestedEventArgs e)
        {
            string wish;
            if (!wishes.TryGetValue(e.PermissionKind, out wish)) return; // of the rest the engine asks nobody
            var d = e.GetDeferral(); e.Handled = true;
            var q = new Question { Tab = tab, Quiet = true, Name = "A site asks", Head = L.F("{0} wants to", From(e.Uri)), Text = L.T(wish) };
            // Not answered is no for now; only an answer is kept, and can be taken back from the site's card.
            q.Dropped = () => Done(d, () => { e.SavesInProfile = false; e.State = CoreWebView2PermissionState.Deny; });
            q.Answer("Not now", c => q.Dropped()).Answer("Allow", c => Done(d, () => e.State = CoreWebView2PermissionState.Allow)).Answer("Block", c => Done(d, () => e.State = CoreWebView2PermissionState.Deny));
            Put(q);
        }

        static void SignIn(Tab tab, CoreWebView2BasicAuthenticationRequestedEventArgs e)
        {
            var d = e.GetDeferral(); var safe = e.Uri.StartsWith("https:");
            var q = new Question { Tab = tab, Name = "Sign in", Head = L.F("Sign in to {0}", From(e.Uri)), Text = safe ? null : L.T("The connection isn't encrypted: others may read what you send.") };
            q.Fields.Add(f => new Field(L.T("Name"), L.T("Name"), "", 340, f));
            q.Fields.Add(f => { var p = new Field(L.T("Password"), L.T("Password"), "", 340, f); p.Box.UseSystemPasswordChar = true; return p; });
            q.Dropped = () => Done(d, () => e.Cancel = true);
            q.Answer("Cancel", c => q.Dropped()).Answer("Sign in", c => Done(d, () => { e.Response.UserName = c.Fields[0].Box.Text; e.Response.Password = c.Fields[1].Box.Text; }));
            Put(q);
        }

        [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int AssocQueryString(int flags, int what, string of, string extra, StringBuilder o, ref int n);
        // Ways into Windows itself that no page has any business with.
        static readonly Regex never = new Regex(@"^(file|javascript|vbscript|data|about|blob|res|shell|ms-msdt|search|search-ms|ms-officecmd|ms-appinstaller|ms-cxh|ms-cxh-full|hcp|its|mk|mhtml|ms-help|ms-its|nntp|afp|disk|disks|ie\.http|ldap|view-source|microsoft-edge|seek)$", RegexOptions.IgnoreCase);

        static void Outside(Tab tab, string url, string from)
        {
            var m = Regex.Match(url ?? "", @"^([a-z][a-z0-9+.-]*):", RegexOptions.IgnoreCase);
            if (!m.Success || never.IsMatch(m.Groups[1].Value)) { tab.Window.Toast("That link can't be opened"); return; }
            var kind = m.Groups[1].Value.ToLowerInvariant(); string app = null;
            using (var k = Registry.ClassesRoot.OpenSubKey(kind)) if (k != null && k.GetValue("URL Protocol") != null) { var n = 260; var o = new StringBuilder(n); app = AssocQueryString(0, 4, kind, null, o, ref n) == 0 && o.Length > 0 ? o.ToString() : kind; }
            if (app == null) { tab.Window.Toast(L.F("Nothing on this PC opens {0} links", kind)); return; }
            var q = new Question { Tab = tab, Name = "Open an app", Head = L.F("Open {0}?", app), Text = L.F("{0} wants to open this link in it:", From(string.IsNullOrEmpty(from) ? tab.Url : from)) + "\n" + (url.Length > 200 ? url.Substring(0, 200) + "…" : url) };
            q.Answer("Cancel", c => { }).Answer("Open", c =>
            {
                try { Process.Start(new ProcessStartInfo(url.Replace("\"", "%22").Replace(" ", "%20")) { UseShellExecute = true }); } catch (Exception x) { tab.Window.Toast(x.Message); }
            });
            Put(q);
        }

        // A router or a printer signs its own certificate. Nothing on the web gets this choice.
        static readonly Regex home = new Regex(@"^(localhost|[^.:]+|.+\.local|127\.\d+\.\d+\.\d+|10\.\d+\.\d+\.\d+|192\.168\.\d+\.\d+|172\.(1[6-9]|2\d|3[01])\.\d+\.\d+)$", RegexOptions.IgnoreCase);
        static readonly HashSet<string> trusted = new HashSet<string>(); // host and certificate, until Seek is closed
        static readonly Dictionary<string, string> shown = new Dictionary<string, string>();
        static void Near(Tab tab, string url)
        {
            Uri u; string key; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !home.IsMatch(u.Host) || !shown.TryGetValue(u.Host, out key)) return;
            var q = new Question { Tab = tab, Quiet = true, Name = "A device of your own?", Head = L.F("Is {0} a device of yours?", u.Host), Text = L.T("Routers and printers often sign their own certificate. Open it only if you know it.") };
            q.Answer("Open it", c => { trusted.Add(key); if (tab.Core != null) tab.Core.Navigate(url); }).Answer("Cancel", c => { });
            Put(q);
        }
        static void Certificate(CoreWebView2ServerCertificateErrorDetectedEventArgs e)
        {
            Uri u; if (!Uri.TryCreate(e.RequestUri, UriKind.Absolute, out u) || !home.IsMatch(u.Host)) return; // not opened, as is usual
            var key = u.Host + " " + e.ServerCertificate.ToX509Certificate2().Thumbprint; shown[u.Host] = key;
            if (trusted.Contains(key)) e.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
        }

        /// In place of the engine's page for a site that didn't come. Null when there is a page to see after all.
        public static string Broken(Tab tab, CoreWebView2WebErrorStatus why, int code, string url)
        {
            // The engine gives up a second time a moment later, and then knows no more than that it was cut off: the first reason is the one.
            if (why == CoreWebView2WebErrorStatus.ConnectionAborted && tab.FailedAt == url && Store.Now - tab.Failed < 5000) why = tab.FailedWhy;
            else { tab.FailedAt = url; tab.FailedWhy = why; tab.Failed = Store.Now; }
            var host = From(url); string head, text;
            switch (why)
            {
                case CoreWebView2WebErrorStatus.OperationCanceled: return null;
                case CoreWebView2WebErrorStatus.HostNameNotResolved: head = L.F("{0} can't be found", host); text = L.T("Check the address for a slip, or your connection."); break;
                case CoreWebView2WebErrorStatus.Disconnected: head = L.T("You're offline"); text = L.T("The page comes by itself once the connection is back."); break;
                case CoreWebView2WebErrorStatus.Timeout: head = L.F("{0} took too long to answer", host); text = L.T("It may be busy. Try again in a while."); break;
                case CoreWebView2WebErrorStatus.CannotConnect: case CoreWebView2WebErrorStatus.ServerUnreachable: head = L.F("{0} doesn't answer", host); text = L.T("It may be down, or something on the way stops it."); break;
                case CoreWebView2WebErrorStatus.ConnectionAborted: case CoreWebView2WebErrorStatus.ConnectionReset: head = L.F("The connection to {0} was cut", host); text = L.T("Try again in a while."); break;
                case CoreWebView2WebErrorStatus.RedirectFailed: head = L.F("{0} sends you round in circles", host); text = L.T("Clearing its cookies may help: press the lock beside the address."); break;
                case CoreWebView2WebErrorStatus.CertificateExpired: case CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect: case CoreWebView2WebErrorStatus.CertificateIsInvalid: case CoreWebView2WebErrorStatus.CertificateRevoked: case CoreWebView2WebErrorStatus.ClientCertificateContainsErrors:
                    head = L.F("{0} can't be trusted", host);
                    text = L.T(why == CoreWebView2WebErrorStatus.CertificateExpired ? "Its certificate has run out, or this PC's clock is wrong." : why == CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect ? "Its certificate belongs to another site." : why == CoreWebView2WebErrorStatus.CertificateRevoked ? "Its certificate has been taken back." : "Its certificate isn't one this PC trusts.") + " " + L.T("Somebody may be in between, so nothing was sent.");
                    Near(tab, url); break;
                case CoreWebView2WebErrorStatus.Unknown: if (code >= 400) goto default; goto case CoreWebView2WebErrorStatus.CannotConnect;
                default: head = L.F("{0} can't be shown", host); text = code >= 400 ? L.F("It answered with error {0}.", code) : L.T("Try again in a while."); break;
            }
            return "(()=>{if(location.protocol!=='chrome-error:')return;const w=" + Store.Write(new { head, text, again = L.T("Try again"), off = why == CoreWebView2WebErrorStatus.Disconnected }) + @";
const d=document,e=(t,x,c)=>{const n=d.createElement(t);n.textContent=x;n.style.cssText=c;return n},k=matchMedia('(prefers-color-scheme:dark)').matches;
d.documentElement.style.cssText='height:100%;background:'+(k?'#1c1c1c':'#fff');const b=d.body;b.textContent='';b.style.cssText='margin:0;height:100%;display:flex;flex-direction:column;align-items:center;justify-content:center;font:15px/1.5 Segoe UI,sans-serif;text-align:center;color:'+(k?'#ededed':'#171717');
const r=e('button',w.again,'font:inherit;font-size:13px;color:inherit;border:0;border-radius:99px;padding:8px 18px;margin:22px 0 60px;cursor:pointer;background:'+(k?'#2d2d2d':'#efefef'));r.onclick=()=>location.reload();
b.append(e('h1',w.head,'font-size:20px;font-weight:600;margin:0 24px 6px'),e('p',w.text,'margin:0 24px;color:'+(k?'#949494':'#757575')),r);if(w.off)addEventListener('online',()=>location.reload());})()";
        }
    }

    /// Where a link goes, at the foot of its page.
    class Foot : Form
    {
        readonly Window owner; readonly Timer late = new Timer { Interval = 120 }; string text = "";
        public Foot(Window w)
        {
            owner = w; Owner = w; ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true;
            late.Tick += (s, e) => { late.Stop(); Hide(); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x080000A0; return p; } } // the mouse goes through it
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); var round = 3; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); Window.DarkEdge(this); }
        public void Tell(Rectangle on, string what)
        {
            if (string.IsNullOrEmpty(what)) { if (Visible) late.Start(); return; }
            late.Stop(); text = what; var s = owner.Scale1; BackColor = Ink.Ground; AccessibleName = Text = what;
            var size = new Size(Math.Min(Ink.Wide(text, Ink.Face(11.5, s)) + (int)(18 * s), on.Width / 2), (int)(24 * s));
            var at = new Rectangle(new Point(on.X + (int)(6 * s), on.Bottom - size.Height - (int)(6 * s)), size);
            var near = at; near.Inflate((int)(20 * s), (int)(20 * s)); if (near.Contains(Cursor.Position)) at.X = on.Right - size.Width - (int)(6 * s);
            Bounds = at; Invalidate(); if (!Visible) Show();
        }
        protected override void OnPaint(PaintEventArgs e) { var s = owner.Scale1; e.Graphics.Clear(Ink.Ground); TextRenderer.DrawText(e.Graphics, text, Ink.Face(11.5, s), new Rectangle((int)(8 * s), 0, Width - (int)(14 * s), Height), Ink.Muted, Ink.Flat); }
        protected override void Dispose(bool all) { if (all) late.Dispose(); base.Dispose(all); }
    }

    partial class Window
    {
        Foot foot;
        public void Under(Tab t, string text)
        {
            if (closing || IsDisposed || text != "" && (!Showing(t) || t.Host == null || WindowState == FormWindowState.Minimized)) return;
            if (foot == null) { if (text == "") return; foot = new Foot(this); }
            foot.Tell(t.Host == null ? Rectangle.Empty : t.Host.RectangleToScreen(t.Host.ClientRectangle), text);
        }
    }
}
