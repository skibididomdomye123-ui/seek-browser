using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Seek
{
    /// Taking hold of things: the window by any empty bit of it, and a tab out of one window and into another.
    partial class Window
    {
        Tab carrying; double carried; bool hauling; // the tab a window is being moved for, and since when
        Window near; // the window it would land in if let go now

        /// Hands the press the page took to Windows, which then moves the window as it moves any other:
        /// past the edges, to the sides to snap it, and down off the top when it fills the screen.
        void Haul()
        {
            if (full != null || !Native.Pressed) return;
            Native.ReleaseCapture();
            var p = Cursor.Position;
            Native.PostMessage(Handle, 0xA1, (IntPtr)2, (IntPtr)(p.Y << 16 | p.X & 0xffff));
        }

        /// Takes a tab out of its window, into one of its own that comes up under the pointer and goes along with it.
        public void Tear(Tab tab, int dx, int dy, bool pulled)
        {
            if (tab == null || full != null || !Tabs.Contains(tab)) return;
            if (Tabs.Count == 1)
            {
                if (pulled) { carrying = tab; carried = Store.Now; Haul(); }
                return;
            }
            var size = WindowState == FormWindowState.Normal ? Bounds.Size : RestoreBounds.Size;
            var w = new Window(null) { SpaceId = tab.SpaceId };
            var p = App.Store.Prefs;
            // Where the pointer has the tab: the same spot of it as it was taken by.
            var grip = new Size(Px(p.sidebar ? Math.Min(dx, (p.fold ? 76 : p.width) - 16) + 10 : Math.Min(dx, 170) + 130), Px(p.sidebar ? dy + 46 : 22));
            w.Bounds = new Rectangle(pulled ? Cursor.Position - grip : Location + new Size(Px(40), Px(40)), size);
            Give(tab, w, null);
            w.Show();
            if (pulled) { w.Location = Cursor.Position - grip; w.carrying = tab; w.carried = Store.Now; w.Haul(); } // the pointer went on while it was made
        }

        /// Passes a tab on to another window with its page as it is: nothing loads again, and what plays keeps playing.
        void Give(Tab tab, Window to, Point? at)
        {
            var next = tab == Active ? Next(tab) : null;
            if (Hiding == tab) StopHiding();
            Unsplit(tab);
            Tabs.Remove(tab); recent.Remove(tab);
            foreach (var k in last.Where(x => x.Value == tab).Select(x => x.Key).ToList()) last.Remove(k);
            var left = tab == Active;
            tab.Window = to; tab.Pinned = false; tab.Home = null; tab.Opener = null;
            to.Tabs.Add(tab); to.last[tab.SpaceId] = tab;
            if (tab.Host != null)
            {
                to.Controls.Add(tab.Host); tab.Host.BringToFront();
                if (tab.Page != null) tab.Page.NotifyParentWindowPositionChanged();
            }
            if (to.shell.Page != null)
            {
                to.Show(tab);
                if (at != null) to.Tell(new { t = "land", id = tab.Id, at.Value.X, at.Value.Y });
            }
            else { to.Active = tab; to.Arrange(); to.Redraw(); }
            if (left)
            {
                Active = null;
                if (next != null) Show(next);
                else if (Tabs.Count > 0) NewTab();
            }
            if (Tabs.Count == 0) BeginInvoke((Action)Close); else { Arrange(); Push(); }
            App.Store.Touch();
        }

        /// The window right under this one at the pointer, if it is one of Seek's and the pointer is over its tabs.
        Window Under(out Point at)
        {
            var p = Cursor.Position; at = Point.Empty;
            for (var h = Native.GetWindow(Handle, 2); h != IntPtr.Zero; h = Native.GetWindow(h, 2))
            {
                Native.RECT r; int hidden;
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || !Native.GetWindowRect(h, out r) || p.X < r.L || p.X >= r.R || p.Y < r.T || p.Y >= r.B) continue;
                if (((long)GetWindowLongPtr(h, -20) & 0x20) != 0) continue; // clicks go through it
                if (Native.DwmGetWindowAttribute(h, 14, out hidden, 4) == 0 && hidden != 0) continue; // on another desktop
                var w = App.Windows.FirstOrDefault(x => x != this && x.IsHandleCreated && x.Handle == h);
                if (w == null || w.full != null || w.shell.Page == null) return null;
                var c = w.PointToClient(p); var s = w.Scale1; var card = w.Card();
                if (App.Store.Prefs.sidebar ? c.X / s >= card.X : c.Y / s >= card.Y) return null;
                at = new Point((int)((c.X - w.shell.Left) / s), (int)((c.Y - w.shell.Top) / s));
                return w;
            }
            return null;
        }

        void Hover()
        {
            if (!hauling || carrying == null) return;
            Point at; var w = Under(out at);
            if (near != null && near != w) near.Tell(new { t = "near" });
            near = w;
            if (w != null) w.Tell(new { t = "near", on = true, at.X, at.Y });
        }

        void Lifted() { hauling = true; if (carrying != null && Store.Now - carried > 2000) carrying = null; }

        void PutDown()
        {
            var tab = carrying; hauling = false; carrying = null;
            if (near != null) near.Tell(new { t = "near" });
            near = null;
            if (tab == null || Tabs.Count != 1 || !Tabs.Contains(tab)) return;
            Point at; var w = Under(out at);
            if (w == null) return;
            BeginInvoke((Action)(() => { if (!closing && !w.closing && Tabs.Contains(tab)) { Give(tab, w, at); w.Activate(); } }));
        }
    }
}
