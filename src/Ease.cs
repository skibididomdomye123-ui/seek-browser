using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Seek
{
    /// Gives back to Windows the memory nothing is using. Starting up and loading a page leave a great deal behind
    /// that is never looked at again; what is still wanted comes straight back as it is touched.
    static class Ease
    {
        static Timer clock;
        static double stirred = Store.Now, eased, front = Store.Now;
        static readonly bool off = Environment.GetEnvironmentVariable("SEEK_EASE") == "off";

        public static void Begin()
        {
            if (off) return;
            clock = new Timer { Interval = 4000 };
            clock.Tick += (s, e) => { try { Look(); } catch (Exception x) { App.Log(x); } };
            clock.Start();
        }

        /// Something was loaded or opened, and will have left its scraps.
        public static void Stir() { stirred = Store.Now; }

        static void Look()
        {
            if (App.Env == null || App.Quitting) return;
            var now = Store.Now;
            var before = Native.Front;
            if (before) front = now;
            // Never under a sound, a download or a page on its way: it would be heard, or seen.
            if (Downloads.Busy > 0 || Extensions.Doing != null || App.Windows.Any(w => w.Tabs.Any(t => t.Audible || t.Floating || t.Loading && now - t.Seen < 30000))) return;
            var fresh = Math.Max(stirred, front) > eased;
            var since = now - eased;
            if (before ? Native.Untouched < 4000 || now - stirred < 8000 || since < (stirred > eased ? 60000 : 300000) : now - front < 8000 || !fresh && since < 300000) return;
            Go();
        }

        public static void Go()
        {
            eased = Store.Now;
            GC.Collect();
            foreach (var p in App.Env.GetProcessInfos()) if (Native.Memory(p.ProcessId) > 5000000) Native.Trim(p.ProcessId);
            Native.Trim(System.Diagnostics.Process.GetCurrentProcess().Id);
        }
    }
}
