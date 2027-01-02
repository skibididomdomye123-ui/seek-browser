using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Seek
{
    // What Seek draws by itself, with Windows alone and no engine: the menu, Settings, and finding on a page.

    /// The same colours as ui\base.css.
    static class Ink
    {
        static Color C(int light, int dark) { return Color.FromArgb(255, Color.FromArgb(App.Dark ? dark : light)); }
        public static Color Ground { get { return C(0xffffff, 0x1c1c1c); } }
        public static Color Text { get { return C(0x171717, 0xededed); } }
        public static Color Muted { get { return C(0x757575, 0x949494); } }
        public static Color Faint { get { return C(0xc4c4c4, 0x525252); } }
        public static Color Hairline { get { return C(0xe8e8e8, 0x333333); } }
        public static Color Wash { get { return C(0xefefef, 0x2d2d2d); } }
        public static Color Hover { get { return C(0xf6f6f6, 0x262626); } }
        public static Color Safe { get { return C(0x14803d, 0x4ade80); } }

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        public static Font Face(double dip, float scale, bool strong = false)
        {
            var key = dip + "|" + scale + "|" + strong; Font f;
            if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(strong ? "Segoe UI Semibold" : "Segoe UI", (float)dip * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            return f;
        }
        public static void Round(Graphics g, RectangleF r, float d, Color fill, Color? edge = null)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new GraphicsPath())
            {
                d = Math.Max(1, Math.Min(d * 2, Math.Min(r.Width, r.Height)));
                p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (edge != null) using (var q = new Pen(edge.Value)) g.DrawPath(q, p);
            }
        }
        /// How wide the words come out. Asked for with an ellipsis, Windows answers with the width of the shortened ones.
        public static int Wide(string t, Font f) { return TextRenderer.MeasureText(t ?? "", f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 2; }
        public const TextFormatFlags Flat = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
    }

    /// A button, in one of the few ways Seek has of drawing them.
    class Tap : Button
    {
        public enum As { Small, Solid, Row, Nav, Icon }
        readonly As kind; readonly float s; bool over;
        public string Hint; public bool On;
        public Tap(string text, As how, float scale, Action run)
        {
            kind = how; s = scale; Text = text; AccessibleName = text; UseMnemonic = false; TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Ink.Face(how == As.Small ? 12 : 12.5, s);
            Height = (int)((how == As.Small ? 26 : how == As.Solid || how == As.Nav ? 30 : 29) * s);
            Width = how == As.Icon ? Height : Ink.Wide(text, Font) + (int)((how == As.Solid ? 30 : 20) * s);
            if (run != null) Click += (a, e) => BeginInvoke(run); // afterwards, for it may do away with the button
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; if (kind == As.Row) Focus(); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Parent == null ? Ink.Ground : Parent.BackColor);
            var r = new RectangleF(.5f, .5f, Width - 1, Height - 1);
            var lit = kind == As.Row ? Focused : over || On;
            if (kind == As.Solid || lit) Ink.Round(g, r, kind == As.Solid ? 99 : 7 * s, kind == As.Solid && over ? Ink.Hairline : Ink.Wash);
            if (Focused && ShowFocusCues && kind != As.Row) Ink.Round(g, r, kind == As.Solid ? 99 : 7 * s, Color.Transparent, Ink.Muted);
            var ink = !Enabled ? Ink.Faint : kind == As.Small || kind == As.Nav || kind == As.Icon ? (lit ? Ink.Text : Ink.Muted) : Ink.Text;
            var pad = (int)(11 * s); var box = new Rectangle(pad, 0, Width - pad * 2, Height);
            if (kind == As.Row || kind == As.Nav)
            {
                if (Hint != null)
                {
                    var f = Ink.Face(11.5, s); var w = Ink.Wide(Hint, f) + (int)(3 * s);
                    TextRenderer.DrawText(g, Hint, f, new Rectangle(Width - pad - w, 0, w, Height), Ink.Muted, (Ink.Flat & ~TextFormatFlags.EndEllipsis) | TextFormatFlags.Right); box.Width -= w + pad;
                }
                TextRenderer.DrawText(g, Text, Font, box, ink, Ink.Flat);
            }
            else TextRenderer.DrawText(g, Text, kind == As.Icon ? Ink.Face(14, s) : Font, ClientRectangle, ink, Ink.Flat | TextFormatFlags.HorizontalCenter);
        }
    }

    class Switch : CheckBox
    {
        readonly float s;
        public Switch(string name, bool on, float scale, Action<bool> set)
        {
            s = scale; AccessibleName = name; AutoSize = false; Checked = on; Size = new Size((int)(36 * s), (int)(22 * s));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            CheckedChanged += (a, e) => { Invalidate(); var now = Checked; BeginInvoke((Action)(() => set(now))); };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Parent.BackColor);
            Ink.Round(g, new RectangleF(1, 1, Width - 2, Height - 2), 99, Checked ? Ink.Safe : Ink.Faint, Focused && ShowFocusCues ? Ink.Text : (Color?)null);
            var d = Height - 6 * s; using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, Checked ? Width - 3 * s - d : 3 * s, 3 * s, d, d);
        }
    }

    /// One of a few choices, side by side.
    class Choice : Panel
    {
        class One : RadioButton
        {
            readonly float s;
            public One(string text, bool on, float scale)
            {
                s = scale; Text = text; AccessibleName = text; UseMnemonic = false; AutoSize = false; Checked = on; Font = Ink.Face(12, s);
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                Size = new Size(Ink.Wide(text, Font) + (int)(22 * s), (int)(24 * s));
            }
            protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Ink.Wash);
                if (Checked) Ink.Round(e.Graphics, new RectangleF(.5f, .5f, Width - 1, Height - 1), 6 * s, App.Dark ? Color.FromArgb(70, 70, 70) : Color.White, Focused && ShowFocusCues ? Ink.Muted : Ink.Hairline);
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Checked ? Ink.Text : Ink.Muted, Ink.Flat | TextFormatFlags.HorizontalCenter);
            }
        }
        readonly float s;
        public Choice(string name, float scale, object now, object[][] all, Action<object> set)
        {
            s = scale; AccessibleName = name; DoubleBuffered = true; var x = (int)(2 * s);
            foreach (var a in all)
            {
                var value = a[0]; var b = new One(L.T((string)a[1]), Equals(value, now), s) { Left = x, Top = (int)(2 * s) };
                b.CheckedChanged += (o, e) => { if (b.Checked) BeginInvoke((Action)(() => set(value))); };
                Controls.Add(b); x += b.Width;
            }
            Size = new Size(x + (int)(2 * s), (int)(28 * s));
        }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Parent.BackColor); Ink.Round(e.Graphics, new RectangleF(0, 0, Width - 1, Height - 1), 8 * s, Ink.Wash); }
    }

    /// Somewhere to type.
    class Field : Panel
    {
        public readonly TextBox Box = new TextBox { BorderStyle = BorderStyle.None };
        readonly float s;
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "SendMessageW")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
        readonly bool bare;
        public Field(string name, string hint, string value, int width, float scale, bool plain = false)
        {
            s = scale; bare = plain; DoubleBuffered = true; Size = new Size(width, (int)(32 * s));
            Box.Font = Ink.Face(13, s); Box.Text = value ?? ""; Box.BackColor = Ink.Ground; Box.ForeColor = Ink.Text; Box.AccessibleName = name;
            var pad = (int)((plain ? 2 : 11) * s); Box.SetBounds(pad, (Height - Box.PreferredHeight) / 2, width - pad * 2, Box.PreferredHeight);
            Box.HandleCreated += (a, e) => SendMessage(Box.Handle, 0x1501, (IntPtr)1, hint ?? ""); // EM_SETCUEBANNER
            Box.GotFocus += (a, e) => Invalidate(); Box.LostFocus += (a, e) => Invalidate();
            Controls.Add(Box); Click += (a, e) => Box.Focus();
        }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Ink.Ground); if (!bare) Ink.Round(e.Graphics, new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), 8 * s, Ink.Ground, Box.Focused ? Ink.Muted : Ink.Hairline); }
    }

    /// A small window of Seek's own, over the one it belongs to.
    abstract class Sheet : Form
    {
        protected readonly Window For; protected readonly float S;
        protected Sheet(Window window)
        {
            For = window; S = window.Scale1; Owner = window; ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None; BackColor = Ink.Ground; ForeColor = Ink.Text; KeyPreview = true; DoubleBuffered = true;
        }
        protected int Px(double dip) { return (int)Math.Round(dip * S); }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); var round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); Window.DarkEdge(this); }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); For.Push(); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); For.Push(); }
        /// Within the screen the point is on.
        protected void Put(Point p)
        {
            var a = Screen.FromPoint(p).WorkingArea;
            Location = new Point(Math.Max(a.Left + 4, Math.Min(p.X, a.Right - Width - 4)), Math.Max(a.Top + 4, Math.Min(p.Y, a.Bottom - Height - 4)));
        }
        /// Empty room in it is something to move it by.
        protected void Handle1(Control c) { c.MouseDown += (s, e) => { if (e.Button != MouseButtons.Left) return; Native.ReleaseCapture(); Native.PostMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }; }
    }

    /// Something taller than the room for it, with a thin bar at its side.
    class Scroll : Panel
    {
        public readonly Panel Inside = new Panel(); readonly Panel bar = new Panel(); readonly float s; int grabbed = -1;
        public Scroll(float scale)
        {
            s = scale; Controls.Add(bar); Controls.Add(Inside); bar.BringToFront(); bar.Width = (int)(8 * s);
            bar.Paint += (a, e) => { e.Graphics.Clear(BackColor); Ink.Round(e.Graphics, new RectangleF(2 * s, 0, 4 * s, bar.Height - 1), 99, grabbed >= 0 ? Ink.Muted : Ink.Faint); };
            bar.MouseDown += (a, e) => { grabbed = e.Y; bar.Invalidate(); }; bar.MouseUp += (a, e) => { grabbed = -1; bar.Invalidate(); };
            bar.MouseMove += (a, e) => { if (grabbed >= 0 && Height > bar.Height) At = (int)((bar.Top + e.Y - grabbed) * (double)Most / (Height - bar.Height)); };
        }
        int Most { get { return Math.Max(0, Inside.Height - Height); } }
        public int At { get { return -Inside.Top; } set { Inside.Top = -Math.Max(0, Math.Min(Most, value)); Bar(); } }
        public void Bar()
        {
            bar.Visible = Most > 0; if (Most == 0) return;
            bar.Height = Math.Max((int)(32 * s), (int)((double)Height * Height / Inside.Height)); bar.Left = Width - bar.Width; bar.Top = (int)((double)At / Most * (Height - bar.Height));
            bar.Update();
        }
        protected override void OnMouseWheel(MouseEventArgs e) { At -= (int)(e.Delta * s * .6); var h = e as HandledMouseEventArgs; if (h != null) h.Handled = true; }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (Inside != null) At = At; }
        /// What the keyboard comes to is brought into sight.
        public void Watch() { foreach (Control c in Inside.Controls) { var k = c; c.Enter += (a, e) => { if (k.Top < At) At = k.Top - (int)(20 * s); else if (k.Bottom > At + Height) At = k.Bottom - Height + (int)(20 * s); }; } }
    }

    class Menu1 : Sheet
    {
        bool done; readonly Scroll room; readonly Action closed;
        public Menu1(Window w, List<KeyValuePair<string, Action>> rows, int dip, Point at, bool above, Action after = null) : base(w)
        {
            closed = after; AccessibleName = Text = L.T("Menu"); AccessibleRole = AccessibleRole.MenuPopup;
            int y = Px(5), wide = Px(dip);
            room = new Scroll(S) { BackColor = Ink.Ground }; room.Inside.BackColor = Ink.Ground;
            foreach (var r in rows)
            {
                if (r.Key == "-") { room.Inside.Controls.Add(new Panel { BackColor = Ink.Hairline, Bounds = new Rectangle(Px(13), y + Px(5), wide - Px(26), 1) }); y += Px(11); continue; }
                var run = r.Value; var t = r.Key.Split('\t');
                var b = new Tap(t[0], Tap.As.Row, S, () => { Done(); w.BeginInvoke(run); }) { Hint = t.Length > 1 && t[1] != "" ? t[1] : null, AccessibleRole = AccessibleRole.MenuItem };
                b.SetBounds(Px(5), y, wide - Px(10), Px(29)); y += Px(29); room.Inside.Controls.Add(b);
            }
            y += Px(5);
            var area = Screen.FromPoint(at).WorkingArea; var high = Math.Min(y, area.Height - 8);
            ClientSize = new Size(wide, high); room.Inside.Size = new Size(wide, y); room.Bounds = new Rectangle(0, 0, wide, high); Controls.Add(room); room.Bar(); room.Watch();
            Put(new Point(at.X, above ? at.Y - high : at.Y));
            ActiveControl = null;
        }
        void Done() { if (done) return; done = true; if (closed != null) closed(); Close(); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!done && IsHandleCreated) BeginInvoke((Action)Done); }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            var all = room.Inside.Controls.OfType<Tap>().ToList(); var at = all.FindIndex(b => b.Focused);
            if (k == Keys.Escape) { Done(); return true; }
            if (k == Keys.Down || k == Keys.Tab) { all[(at + 1) % all.Count].Focus(); return true; }
            if (k == Keys.Up || k == (Keys.Tab | Keys.Shift)) { all[(Math.Max(at, 0) - 1 + all.Count) % all.Count].Focus(); return true; }
            if (k == Keys.Home) { all[0].Focus(); return true; }
            if (k == Keys.End) { all[all.Count - 1].Focus(); return true; }
            if (k == Keys.Enter && at >= 0) { all[at].PerformClick(); return true; }
            return base.ProcessCmdKey(ref m, k);
        }
    }

    class Finder : Sheet
    {
        readonly Field words; readonly Label count;
        public Finder(Window w, string had) : base(w)
        {
            AccessibleName = Text = L.T("Find on page"); ClientSize = new Size(Px(330), Px(44));
            words = new Field(L.T("Find on page"), L.T("Find on page"), had, Px(160), S, true) { Left = Px(14), Top = Px(6) };
            count = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleRight, ForeColor = Ink.Muted, Font = Ink.Face(12, S), Bounds = new Rectangle(Px(174), Px(8), Px(66), Px(28)) };
            Controls.Add(words); Controls.Add(count); var x = Px(242);
            foreach (var b in new[] { new Tap("↑", Tap.As.Icon, S, () => w.Find(null, -1)) { AccessibleName = L.T("Previous") }, new Tap("↓", Tap.As.Icon, S, () => w.Find(null, 1)) { AccessibleName = L.T("Next") }, new Tap("✕", Tap.As.Icon, S, Close) { AccessibleName = L.T("Close") } }) { b.Location = new Point(x, Px(8)); b.Width = Px(27); x += Px(28); Controls.Add(b); }
            words.Box.TextChanged += (s, e) => w.Find(words.Box.Text, 0);
            Handle1(this); Place();
        }
        public void Place() { var c = For.CardDip; Location = For.PointToScreen(new Point((int)((c.Right - 14) * S) - Width, (int)((c.Top + 12) * S))); }
        public void Found(int n, int at) { count.Text = words.Box.Text == "" ? "" : n > 0 ? L.F("{0} of {1}", Math.Max(1, at), n) : L.T("None"); }
        public void Unsaid() { count.Text = ""; }
        public void Again() { Activate(); words.Box.Focus(); words.Box.SelectAll(); if (words.Box.Text != "" && count.Text == "") For.Find(words.Box.Text, 0); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Again(); }
        protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); For.FindEnded(); }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Escape) { Close(); return true; }
            if (k == Keys.Enter || k == (Keys.Enter | Keys.Shift)) { if (ActiveControl is Tap) return base.ProcessCmdKey(ref m, k); For.Find(null, k == Keys.Enter ? 1 : -1); return true; }
            if (k == Keys.Down || k == Keys.Up) { For.Find(null, k == Keys.Down ? 1 : -1); return true; }
            return For.Press((uint)(k & Keys.KeyCode)) || base.ProcessCmdKey(ref m, k);
        }
    }

    /// Settings: a window beside the page rather than over it. It stays while you go on reading, and what is changed shows at once.
    class Settings : Sheet
    {
        static string part = "General"; static Point? put;
        static readonly string[] parts = { "General", "Tabs", "Browsing", "Reading", "Spaces", "Keyboard", "About" };
        readonly Panel nav = new Panel(); Scroll room; string note; int y, wide;
        Label says; Tap update; string next = "check";
        public Settings(Window w) : base(w)
        {
            AccessibleName = Text = L.T("Settings");
            var a = Screen.FromControl(w).WorkingArea; ClientSize = new Size(Math.Min(Px(700), a.Width - 20), Math.Min(Px(560), a.Height - 20));
            Controls.Add(nav); Handle1(nav); Handle1(this); Draw();
            var c = w.CardDip; Put(put ?? w.PointToScreen(new Point((int)((c.X + c.Width / 2) * S) - Width / 2, (int)((c.Y + c.Height * .45f) * S) - Height / 2)));
        }
        protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); put = Location; For.Recording = null; For.SettingsClosed(); }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (For.Recording == null && (k == Keys.Escape || k == (Keys.Control | Keys.W))) { Close(); return true; }
            return For.Press((uint)(k & Keys.KeyCode)) || base.ProcessCmdKey(ref m, k);
        }

        public void Say(string text) { note = text; Draw(true); }
        public void Updated(string text, string button, string then)
        {
            if (says == null || says.IsDisposed) return;
            says.Text = text; update.Visible = button != null; update.Enabled = true; next = then ?? "check";
            if (button != null) { update.Text = button; var right = update.Right; update.Width = Ink.Wide(button, update.Font) + Px(20); update.Left = right - update.Width; }
        }
        void Act(string what, string act = null, string id = null, params object[] more)
        {
            var m = new Dictionary<string, object> { { "a", "act" }, { "what", what }, { "act", act }, { "id", id } };
            for (var i = 0; i < more.Length; i += 2) m[(string)more[i]] = more[i + 1];
            For.Do1(m);
        }

        /// All of it again, where it was: after a change that shows in the words or the colours.
        public void Draw(bool stay = false)
        {
            var at = stay && room != null ? room.At : 0;
            AccessibleName = Text = L.T("Settings");
            SuspendLayout(); BackColor = Ink.Ground; ForeColor = Ink.Text; if (IsHandleCreated) Window.DarkEdge(this);
            foreach (Control c in nav.Controls.Cast<Control>().ToList()) c.Dispose();
            nav.BackColor = Ink.Hover; nav.Bounds = new Rectangle(0, 0, Px(160), ClientSize.Height); var ny = Px(16);
            foreach (var p in parts) { var to = p; var b = new Tap(L.T(p), Tap.As.Nav, S, () => Go(to)) { On = p == part, Tag = p }; b.SetBounds(Px(8), ny, Px(144), Px(30)); ny += Px(32); nav.Controls.Add(b); }
            var old = room;
            room = new Scroll(S) { BackColor = Ink.Ground, Bounds = new Rectangle(nav.Width, 0, ClientSize.Width - nav.Width, ClientSize.Height) };
            var r = room.Inside; r.BackColor = Ink.Ground; r.Width = room.Width; wide = room.Width - Px(44); y = Px(18); says = null; update = null;
            Words(L.T(part), Ink.Face(15, S, true), Ink.Text, Px(22), wide - Px(40)); y += Px(8);
            if (note != null)
            {
                var n = new Label { Text = note, UseMnemonic = false, BackColor = Ink.Wash, ForeColor = Ink.Text, Font = Ink.Face(12, S), Padding = new Padding(Px(10)), AccessibleName = note };
                n.Bounds = new Rectangle(Px(22), y, wide, Tall(note, n.Font, wide - Px(20)) + Px(20)); r.Controls.Add(n); y = n.Bottom + Px(8); note = null;
            }
            Part(); r.Height = y + Px(24); room.Watch(); Handle1(r);
            var x = new Tap("✕", Tap.As.Icon, S, Close) { AccessibleName = L.T("Close"), Location = new Point(ClientSize.Width - Px(41), Px(10)) };
            foreach (Control c in Controls.Cast<Control>().Where(c => c is Tap).ToList()) c.Dispose();
            x.BackColor = Ink.Ground; Controls.Add(x); Controls.Add(room); x.BringToFront(); room.At = at; room.Bar(); if (old != null) old.Dispose(); ResumeLayout(); Invalidate(true);
        }
        void Go(string p) { part = p; For.Recording = null; Draw(); foreach (Control c in nav.Controls) if ((string)c.Tag == p) c.Focus(); }

        static int Tall(string t, Font f, int w) { return TextRenderer.MeasureText(t, f, new Size(w, 9999), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height; }
        Label Words(string t, Font f, Color c, int x, int w)
        {
            var l = new Label { Text = t, UseMnemonic = false, Font = f, ForeColor = c, AutoSize = false, Padding = Padding.Empty }; l.Bounds = new Rectangle(x - Px(2), y, w + Px(4), Tall(t, f, w - Px(8)) + 1);
            room.Inside.Controls.Add(l); Handle1(l); y = l.Bottom; return l;
        }
        bool first;
        /// A line: what it is, a word about it, and at the right what sets it.
        Label Line(string title, string sub, params Control[] right)
        {
            var r = room.Inside;
            if (!first) r.Controls.Add(new Panel { BackColor = Ink.Hairline, Bounds = new Rectangle(Px(22), y, wide, 1) }); first = false;
            var top = y + Px(9); var x = Px(22) + wide; var high = 0;
            foreach (var c in right.Where(c => c != null).Reverse()) { x -= c.Width; c.Left = x; x -= Px(8); high = Math.Max(high, c.Height); }
            y = top; Label under = null; var w = x - Px(22) - Px(6);
            var t = title == null ? null : Words(L.T(title), Ink.Face(12.5, S), Ink.Text, Px(22), w);
            if (sub != null) { y += Px(1); under = Words(L.T(sub), Ink.Face(11.5, S), Ink.Muted, Px(22), w); }
            var bottom = Math.Max(y, top + Math.Max(high, Px(22)));
            if (y < bottom && t != null) { var d = (bottom - y) / 2; t.Top += d; if (under != null) under.Top += d; }
            foreach (var c in right.Where(c => c != null)) { c.Top = top + (bottom - top - c.Height) / 2; r.Controls.Add(c); }
            y = bottom + Px(9); return under;
        }
        void Head(string t) { y += Px(14); Words(L.T(t), Ink.Face(12, S, true), Ink.Muted, Px(22), wide); y += Px(2); first = true; }
        void Para(string t) { Words(L.T(t), Ink.Face(12, S), Ink.Muted, Px(22), wide); y += Px(8); first = true; }
        Tap Small(string t, Action run) { return new Tap(L.T(t), Tap.As.Small, S, run); }
        static object Now(string key) { return typeof(Prefs).GetField(key).GetValue(App.Store.Prefs); }
        Switch Sw(string key, string name) { return new Switch(L.T(name), (bool)Now(key), S, v => For.Set(key, v)); }
        Choice Pick(string key, string name, params object[] all) { var o = new List<object[]>(); for (var i = 0; i < all.Length; i += 2) o.Add(new[] { all[i], all[i + 1] }); return new Choice(L.T(name), S, Now(key), o.ToArray(), v => For.Set(key, v)); }

        void Part()
        {
            var st = App.Store; var p = st.Prefs; first = true;
            switch (part)
            {
                case "General":
                    Line("Look", null, Pick("look", "Look", "light", "Light", "dark", "Dark", "system", "System"));
                    Line("When Seek opens", "Last time's tabs are under Recently Closed. Pinned tabs always stay.", Pick("start", "When Seek opens", "new", "A new tab", "tabs", "Last time's tabs"));
                    Line("Language", "Web pages and right-click menus follow the next time Seek opens.", Pick("language", "Language", "system", "System", "en", "English", "vi", "Tiếng Việt"));
                    Tap e = null; e = Small(Address.Engines[p.engine][0] + "  ⌄", () =>
                    {
                        var rows = Address.Engines.Select(x => new KeyValuePair<string, Action>(x.Value[0], () => { For.Set("engine", x.Key); Draw(true); })).ToList();
                        new Menu1(For, rows, 200, e.PointToScreen(new Point(0, e.Height + 2)), false).Show(For);
                    }); e.AccessibleName = L.T("Search engine");
                    Line("Search engine", null, e);
                    if (p.engine == "custom") { var f = new Field("Custom engine", "https://example.com/search?q=%s", p.customEngine, wide, S); f.Box.Leave += (a, b) => For.Set("customEngine", f.Box.Text); f.Box.TextChanged += (a, b) => p.customEngine = f.Box.Text; Line(null, null, f); }
                    Line("Set up Seek", "The choices from the first time, again.", Small("Open", () => { var w = For; w.OpenSettings(); w.OpenSetup(); }));
                    Line("Default browser", Defaults.Ours ? "Links from other apps open in Seek." : "Windows asks you to choose it in its own settings.", Small("Choose", () => Act("default")));
                    Line("Suggestions from your search engine", "Sends it what you type, except in private tabs.", Sw("suggest", "Suggestions from your search engine"));
                    Line("Fill in addresses as you type", null, Sw("fill", "Fill in addresses as you type"));
                    var all = Bring.Browsers; if (all.Count > 0) { Head("Bring bookmarks over"); foreach (var b in all) { var from = b; Line(b, null, Small("Bring over", () => Act("import", null, from))); } }
                    break;
                case "Tabs":
                    Line("Tabs", null, Pick("sidebar", "Tabs", true, "On the side", false, "On top"));
                    Line("Tab icons", null, Pick("glyph", "Tab icons", "icons", "Site icons", "letters", "Letters"));
                    Line("Put unused tabs to sleep", "They give back their memory and keep their place.", Sw("sleep", "Put unused tabs to sleep"));
                    Line("How soon", "Half an hour, five minutes or two minutes away.", Pick("pace", "How soon", "later", "Later", "normal", "Normal", "sooner", "Sooner"));
                    Line("Pages kept loaded", "Past this many, the oldest sleep early and links opened behind wait until you look.", Pick("keep", "Pages kept loaded", 0, "Auto", 5, "5", 10, "10", 20, "20"));
                    Line("Ask less memory of pages", "Scripts run about a fifth slower. Takes effect the next time Seek opens.", Sw("lean", "Ask less memory of pages"));
                    Line("Show memory and processor use", "For Seek and its engine together, at the foot of the column.", Sw("meter", "Show memory and processor use"));
                    Line("Float a playing video when you leave its tab", null, Sw("autoFloat", "Float a playing video when you leave its tab"));
                    break;
                case "Browsing":
                    Line("Block ads and trackers", "Stopped before the page loads. Turn it off for one site from the shield.", Sw("block", "Block ads and trackers"));
                    if (!st.Extensions.Any(x => x.id == Window.Strong || x.id == "cjpalhdlnbpafiamejdnhcphjbkeiagm")) Line("Stronger ad blocking", "Adds uBlock Origin Lite from the Chrome Web Store. It knows far more ads, and you can remove it in Extensions.", Small("Get it", () => Act("extensions", "strong")));
                    Line("Extensions", "From the Chrome Web Store, or a folder.", Small("Manage", () => Act("open", null, "extensions")));
                    Line("Browsing data", null, Small("Clear…", () => Act("open", null, "clear")));
                    Head("Site shortcuts"); Para("Type the word, a space, and what you're looking for.");
                    foreach (var k in st.Shortcuts) { var word = k.word; Line(word, k.url, Small("Remove", () => Act("shortcut", "remove", word))); }
                    var w1 = new Field(L.T("Word"), L.T("Word"), "", Px(86), S); var add = new Tap(L.T("Add"), Tap.As.Solid, S, null); var u1 = new Field(L.T("Address"), "https://site.com/search?q=%s", "", wide - w1.Width - add.Width - Px(16), S);
                    Action go = () => Act("shortcut", "add", null, "word", w1.Box.Text, "url", u1.Box.Text); add.Click += (a, b) => go(); u1.Box.KeyDown += (a, b) => { if (b.KeyCode == Keys.Enter) { b.SuppressKeyPress = true; go(); } };
                    Line(null, null, w1, u1, add);
                    break;
                case "Reading":
                    Para("Reading mode keeps the words and the pictures of a page and leaves the rest. On a front page it lists the headlines.");
                    Line("Background", null, Pick("readTone", "Background", "auto", "Auto", "light", "Light", "sepia", "Sepia", "dark", "Dark"));
                    Line("Text size", null, Pick("readSize", "Text size", 16, "Small", 18, "Normal", 21, "Large", 24, "Larger"));
                    Line("Open or leave reading mode", Command.Get("reader").Keys, Small("Open", () => For.Do(Command.Get("reader"))));
                    break;
                case "Spaces":
                    Para("Sets of tabs, each in its colour. Alt+1 to Alt+9 switch.");
                    foreach (var s in st.Spaces) { var id = s.id; Line(s.name, null, new Dot(s.color, S), Small("Edit", () => Act("editSpace", null, id))); }
                    Line(null, null, new Tap(L.T("New space"), Tap.As.Solid, S, () => Act("editSpace", null, "")));
                    break;
                case "Keyboard":
                    Para("Click a shortcut, then press the keys you want. Esc leaves it as it was.");
                    foreach (var c in Command.All)
                    {
                        var id = c.Id; Tap b = null;
                        b = new Tap(c.Keys ?? L.T("Add keys"), Tap.As.Small, S, () => { var right = b.Right; b.Text = L.T("Press the keys…"); b.Width = Ink.Wide(b.Text, b.Font) + Px(20); b.Left = right - b.Width; For.Recording = id; });
                        b.AccessibleName = L.T(c.Title) + ": " + b.Text; Line(c.Title, null, b);
                    }
                    if (st.Keys.Count > 0) Line(null, null, new Tap(L.T("Back to the original keys"), Tap.As.Solid, S, () => Act("keys", "reset")));
                    break;
                case "About":
                    update = Small("Check for updates", () => { update.Enabled = false; if (next == "check") says.Text = L.T("Looking…"); Act("update", next); }); next = "check";
                    Line("Seek " + Application.ProductVersion, "A small, quiet browser for Windows.", update);
                    says = Words(" ", Ink.Face(11.5, S), Ink.Muted, Px(22), wide); y += Px(4);
                    Line("Based on Search by Office Commun", "An unofficial port of their open source Mac browser, under the MIT licence. Not made or endorsed by them.", Small("See the original", () => For.OpenTab("https://searchbrowser.app/", true)));
                    Line("Engine", L.F("{0}, kept up to date by Windows", "WebView2 " + (App.Env == null ? "" : App.Env.BrowserVersionString)));
                    Line("Drawn without the engine", "This window, the menu and finding on a page are Seek's own. Web pages need the engine.");
                    Line("Your data", App.DataDir);
                    Line("No account, no telemetry", "Nothing about you is sent anywhere by Seek.");
                    break;
            }
        }
        class Dot : Control
        {
            readonly Color c;
            public Dot(string color, float s) { Size = new Size((int)(14 * s), (int)(14 * s)); SetStyle(ControlStyles.Selectable, false); DoubleBuffered = true; try { c = string.IsNullOrEmpty(color) ? Ink.Faint : ColorTranslator.FromHtml(color); } catch (Exception) { c = Ink.Faint; } }
            protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Parent.BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (var b = new SolidBrush(c)) e.Graphics.FillEllipse(b, 1, 1, Width - 3, Height - 3); }
        }
    }

    partial class Window
    {
        Settings settings; Finder finder;
        /// The same again puts it away.
        public void OpenSettings() { if (settings != null) settings.Close(); else (settings = new Settings(this)).Show(this); }
        public void SettingsClosed() { settings = null; if (!closing) { Push(); BeginInvoke((Action)FocusPage); } }
        /// What it says about something just asked of it.
        void Note(string text) { if (settings != null) settings.Say(text); else Toast(text); }
        public async void Do1(Dictionary<string, object> m) { try { Recording = null; await Act(m); } catch (Exception x) { App.Log(x); Toast(x.Message); } }

        void OpenFind() { if (finder != null) finder.Again(); else (finder = new Finder(this, finding)).Show(this); }
        public void FindEnded()
        {
            finder = null; if (closing) return;
            EndFind();
            BeginInvoke((Action)FocusPage);
        }
        /// Whether the window in front is this one, or a small one of its own.
        bool InFront { get { var f = Form.ActiveForm; return f == this || f != null && (f == Over || f.Owner == this); } }
    }
}
