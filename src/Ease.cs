using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using System.Windows.Forms;

namespace Seek
{
    /// Gives back to Windows the memory nothing is using. Starting up and loading a page leave a great deal behind
    /// that is never looked at again; what is still wanted comes straight back as it is touched.
    static class Ease
    {
        static Timer clock;
        static double stirred = Store.Now, eased;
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
            // Never under a download or a page on its way: it would be seen. But some pages never say they have arrived.
            if (Downloads.Busy > 0 || Extensions.Doing != null || App.Windows.Any(w => w.Tabs.Any(t => t.Loading && now - t.Seen < 30000 && now - t.Began < 15000))) return;
            if (now - stirred < 6000) return;
            // A little at a time, down to what is being used and no further. Taking everything at once shows a very
            // small number for a moment, and then all of it coming back. Only with Windows short of memory is it worth that.
            if (Native.MemoryShort && now - eased > 60000 && !App.Windows.Any(w => w.Tabs.Any(Playing))) Go();
            else if (!squeezing) Squeeze();
        }

        static bool squeezing;
        static double tidied;
        static readonly int self = System.Diagnostics.Process.GetCurrentProcess().Id;
        /// What a process had and was pressed down to, and until when it is left alone because it took that back.
        class Size { public long Before, Left; public double Until; }
        static readonly Dictionary<int, Size> sizes = new Dictionary<int, Size>();

        static async void Squeeze()
        {
            squeezing = true;
            try
            {
                if (sizes.Count > 200) sizes.Clear();
                var now = Store.Now;
                if (tidied != stirred)
                {
                    // Once after each stir: Seek's own scraps, which would otherwise wait for the next busy time.
                    tidied = stirred;
                    System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
                    GC.Collect();
                }
                foreach (var id in App.Env.GetProcessInfos().Select(p => p.ProcessId).Concat(new[] { self }).ToList())
                {
                    var has = Native.Memory(id); Size s;
                    if (has < 5000000) continue;
                    if (!sizes.TryGetValue(id, out s)) sizes[id] = s = new Size();
                    // A step at a time, for as long as nobody misses it. What comes straight back is in use.
                    else if (now < s.Until && has < s.Left * 1.15) continue;
                    else if (s.Left > 0 && s.Until == 0 && has > s.Before * 0.98) { s.Left = has; s.Until = now + 30000; continue; }
                    s.Until = 0; s.Before = has;
                    s.Left = await Task.Run(() => { Native.Squeeze(id); return Native.Memory(id); });
                }
            }
            catch (Exception x) { App.Log(x); }
            finally { squeezing = false; }
        }

        static bool Playing(Tab t) { return t.Audible || t.Floating; }

        public static void Go()
        {
            eased = Store.Now;
            GC.Collect();
            foreach (var p in App.Env.GetProcessInfos()) if (Native.Memory(p.ProcessId) > 5000000) Native.Trim(p.ProcessId);
            Native.Trim(System.Diagnostics.Process.GetCurrentProcess().Id);
        }
    }
}
