using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Seek
{
    /// seek://setup: the choices worth making before the first page. It opens by itself once, when Seek is new.
    partial class Window
    {
        int step; List<string> others; string badge;
        readonly Dictionary<string, int> brought = new Dictionary<string, int>();

        public void OpenSetup(bool front = true)
        {
            var tab = Tabs.FirstOrDefault(t => t.Setup);
            if (tab == null)
            {
                tab = front && Active != null && Active.Empty && !Active.Private ? Active : Add(new Tab(), null);
                tab.Setup = true; step = 0; others = null; brought.Clear();
            }
            if (front) Show(tab); else Push();
        }

        /// How everything it asks about stands.
        object Choices()
        {
            var p = App.Store.Prefs;
            if (others == null) others = Bring.Browsers.ToList();
            return new
            {
                step, lang = L.Words.Count > 0 ? "vi" : "en", look = p.look, side = p.sidebar, engine = p.engine, suggest = p.suggest, block = p.block,
                badge = step == 0 ? badge ?? (badge = Badge()) : null,
                engines = Address.Engines.Where(e => e.Key != "custom").Select(e => new { id = e.Key, name = e.Value[0] }),
                from = others.Select(b => new { name = b, got = brought.ContainsKey(b) ? (int?)brought[b] : null }),
                ours = Defaults.Ours,
                keys = new[] { "address", "newTab", "reader", "hide", "settings" }.Select(Command.Get).Where(c => c.Keys != null).Select(c => new { name = L.T(c.Title), keys = c.Keys })
            };
        }

        void Setting(Dictionary<string, object> m)
        {
            var tab = Tabs.FirstOrDefault(t => t.Setup); if (tab == null) return;
            var from = S(m, "bring");
            if (from != null) { if (others != null && others.Contains(from)) brought[from] = Bring.Bookmarks(from); }
            else if (m.ContainsKey("done")) { tab.Setup = false; App.Store.Touch(); Push(); FocusPage(); return; }
            else step = Math.Max(0, Math.Min(4, I(m, "step")));
            Push();
        }

        string Badge()
        {
            var h = new IntPtr[1];
            try
            {
                if (PrivateExtractIcons(System.Windows.Forms.Application.ExecutablePath, 0, 128, 128, h, null, 1, 0) < 1 || h[0] == IntPtr.Zero) return null;
                using (var i = Icon.FromHandle(h[0])) using (var b = i.ToBitmap()) using (var o = new MemoryStream()) { b.Save(o, ImageFormat.Png); return "data:image/png;base64," + Convert.ToBase64String(o.ToArray()); }
            }
            catch (Exception) { return null; }
            finally { if (h[0] != IntPtr.Zero) DestroyIcon(h[0]); }
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "PrivateExtractIconsW")] static extern uint PrivateExtractIcons(string file, int index, int w, int h, IntPtr[] icons, uint[] ids, uint n, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    }
}
