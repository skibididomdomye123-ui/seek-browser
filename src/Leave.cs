using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Seek
{
    /// A word over the foot of the page, with something to be done about it. It never takes the keyboard.
    class Nudge : Form
    {
        readonly Window owner; readonly float s; readonly Timer clock = new Timer();
        string text, word; Action run; Rectangle button; bool over;
        public Nudge(Window w)
        {
            owner = w; s = w.Scale1; Owner = w; ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true;
            clock.Tick += (a, e) => { if (!Bounds.Contains(Cursor.Position)) End(); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000080; p.ClassStyle |= 0x20000; return p; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); var round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); Window.DarkEdge(this); }
        int Px(double dip) { return (int)Math.Round(dip * s); }

        public void Say(string what, string action, Action then)
        {
            text = what; word = action; run = then; over = false; AccessibleName = Text = what; BackColor = Ink.Ground;
            var card = owner.CardDip;
            var wide = Math.Min(Ink.Wide(text, Ink.Face(12.5, s)), (int)(card.Width * s) - Px(150));
            button = Rectangle.Empty; var w = Px(14) + wide + Px(14);
            if (word != null) { var b = Ink.Wide(word, Ink.Face(12.5, s, true)) + Px(20); button = new Rectangle(w - Px(4), Px(5), b, Px(28)); w += b + Px(1); }
            Size = new Size(w, Px(38)); Place(); Invalidate();
            clock.Stop(); clock.Interval = word == null ? 2600 : 8000; clock.Start();
            if (!Visible) Show();
        }
        public void Place()
        {
            var c = owner.CardDip; var at = owner.PointToScreen(new Point((int)((c.X + c.Width / 2) * s) - Width / 2, (int)(c.Bottom * s) - Height - Px(18)));
            if (Location != at) Location = at;
        }
        public void End() { clock.Stop(); if (Visible) Hide(); }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; } base.WndProc(ref m); } // the page keeps the keyboard
        protected override void OnMouseMove(MouseEventArgs e) { var on = button.Contains(e.Location); if (on != over) { over = on; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { var hit = button.Contains(e.Location); var go = run; End(); if (hit && go != null) go(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Ink.Ground);
            TextRenderer.DrawText(g, text, Ink.Face(12.5, s), new Rectangle(Px(14), 0, (word == null ? Width - Px(14) : button.X - Px(8)) - Px(14), Height), Ink.Text, Ink.Flat);
            if (word == null) return;
            Ink.Round(g, button, 7 * s, over ? Ink.Hairline : Ink.Wash);
            TextRenderer.DrawText(g, word, Ink.Face(12.5, s, true), button, Ink.Text, Ink.Flat | TextFormatFlags.HorizontalCenter);
        }
        protected override void Dispose(bool all) { if (all) clock.Dispose(); base.Dispose(all); }
    }

    /// A question with two answers, each saying what it does. Enter and Esc both take the one that loses nothing.
    class Ask : Sheet
    {
        public Ask(Window w, string what, string yes, string no) : base(w)
        {
            AccessibleName = Text = what; AccessibleRole = AccessibleRole.Dialog;
            var face = Ink.Face(13, S); var wide = Px(330);
            var high = TextRenderer.MeasureText(what, face, new Size(wide, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            var words = new Label { Text = what, Font = face, ForeColor = Ink.Text, BackColor = Ink.Ground, UseMnemonic = false, Bounds = new Rectangle(Px(20), Px(20), wide, high + Px(4)) };
            Handle1(words); Handle1(this); Controls.Add(words);
            Tap stay = new Tap(no, Tap.As.Solid, S, () => { DialogResult = DialogResult.No; }), go = new Tap(yes, Tap.As.Small, S, () => { DialogResult = DialogResult.Yes; });
            ClientSize = new Size(wide + Px(40), words.Bottom + Px(18) + stay.Height + Px(16));
            stay.Location = new Point(ClientSize.Width - Px(16) - stay.Width, ClientSize.Height - Px(16) - stay.Height);
            go.Height = stay.Height; go.Location = new Point(stay.Left - Px(8) - go.Width, stay.Top);
            stay.TabIndex = 0; go.TabIndex = 1; Controls.Add(stay); Controls.Add(go); ActiveControl = stay;
            var c = w.Bounds; Put(new Point(c.X + (c.Width - Width) / 2, c.Y + (c.Height - Height) * 2 / 5));
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape) { DialogResult = DialogResult.No; return true; } return base.ProcessCmdKey(ref m, k); }
    }

    partial class Window
    {
        Nudge nudge;
        /// With a word to press: for what you may want otherwise.
        public void Say(string text, string word, Action run)
        {
            if (closing || IsDisposed) return;
            if (nudge == null || nudge.IsDisposed) nudge = new Nudge(this);
            nudge.Say(text, word == null ? null : L.T(word), run);
        }

        /// Asks a page what any browser does before it goes: whether something written there would be lost. And where it was scrolled to.
        const string leaving = @"(()=>{let u=false;try{if(navigator.userActivation.hasBeenActive){const e=document.createEvent('BeforeUnloadEvent');e.initEvent('beforeunload',false,true);dispatchEvent(e);u=e.defaultPrevented||!!e.returnValue}}catch(e){}
for(const t of document.querySelectorAll('textarea'))if(t.value!==t.defaultValue&&t.value.trim().length>=20&&t.getClientRects().length&&t.name!=='q'&&t.getAttribute('role')!=='combobox'&&!t.closest('[role=search]'))u=true;
return JSON.stringify({u,y:Math.round(scrollY)})})()";
        static async Task<Dictionary<string, object>> Parting(Tab t)
        {
            try
            {
                if (t.Core == null || t.Url == "") return null;
                if (t.Core.IsSuspended) t.Core.Resume();
                var asked = Scripts.AsClick(t.Core, leaving, false);
                if (await Task.WhenAny(asked, Task.Delay(400)) != asked) return null; // a page that is stuck can't hold you up
                var said = await asked;
                return said == null ? null : Store.Read(said) as Dictionary<string, object>;
            }
            catch (Exception) { return null; }
        }
        static bool Unsaved(Dictionary<string, object> m) { return m != null && Convert.ToBoolean(m["u"]); }

        readonly HashSet<Tab> parting = new HashSet<Tab>();
        /// Closed by hand: what was being written is asked about first, and where the page was is kept for having it back.
        public async void Leave(Tab tab, bool really = false)
        {
            if (tab == null || !Tabs.Contains(tab) || !parting.Add(tab)) return;
            try
            {
                if (tab.Blank && Tabs.Count == 1 && !tab.Private) { Close(); return; } // nothing left but an empty tab
                var m = await Parting(tab);
                await Task.Yield(); // out of the engine's own call, or it says nothing more while a question is up
                if (!Tabs.Contains(tab)) return;
                if (Unsaved(m))
                {
                    Show(tab);
                    if (!Anyway("What you wrote on this page hasn't been saved or sent. Close it anyway?") || !Tabs.Contains(tab)) return;
                }
                var past = await tab.Past();
                await Task.Yield();
                if (!Tabs.Contains(tab)) return;
                var had = shut.Count == 0 ? null : shut[shut.Count - 1];
                Close(tab, really);
                var now = shut.Count == 0 ? null : shut[shut.Count - 1];
                if (now != null && now != had) { now.trail = past; now.y = m == null ? 0 : Convert.ToDouble(m["y"]); }
            }
            catch (Exception x) { App.Log(x); }
            finally { parting.Remove(tab); }
        }
        bool Anyway(string what) { using (var a = new Ask(this, L.T(what), L.T("Close"), L.T("Stay"))) return a.ShowDialog(this) == DialogResult.Yes; }

        /// Several at once. One with something unsaved stays, and the rest can be had back together.
        async void LeaveAll(List<Tab> tabs)
        {
            try
            {
                var n = 0; var kept = 0;
                foreach (var t in tabs)
                {
                    var m = await Parting(t); await Task.Yield();
                    if (Unsaved(m)) { kept++; continue; }
                    if (!Tabs.Contains(t)) continue;
                    if (!t.Private && t.Url != "" && t.Url != "about:blank") n++;
                    Close(t, true);
                }
                if (kept > 0) Toast("Kept what you were still writing on");
                if (n > 1) Say(L.F("{0} tabs closed", n), "Undo", () => { for (var i = 0; i < n && shut.Count > 0; i++) Reopen(-1, true); Arrange(); Push(); });
            }
            catch (Exception x) { App.Log(x); }
        }

        bool sure, asking;
        /// The same for a whole window.
        async void LeaveWindow()
        {
            if (asking) return;
            asking = true;
            try
            {
                var tabs = Tabs.Where(t => t.Core != null).ToList();
                var said = await Task.WhenAll(tabs.Select(Parting));
                await Task.Yield();
                for (var i = 0; i < tabs.Count; i++)
                    if (Unsaved(said[i]) && Tabs.Contains(tabs[i]))
                    {
                        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                        Show(tabs[i]);
                        if (!Anyway("What you wrote on this page hasn't been saved or sent. Close it anyway?")) return;
                    }
            }
            catch (Exception x) { App.Log(x); }
            finally { asking = false; }
            sure = true;
            if (!IsDisposed) Close();
            sure = false;
        }
    }
}
