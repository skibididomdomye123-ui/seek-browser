using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;

namespace Seek
{
    /// The words Seek shows, in the language chosen. English is what the code says; the rest is ui\vi.txt.
    static class L
    {
        static readonly Dictionary<string, string> vi = App.Resource("vi.txt").Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.IndexOf('=') > 0)
            .GroupBy(l => l.Substring(0, l.IndexOf('='))).ToDictionary(g => g.Key, g => g.First().Substring(g.Key.Length + 1));
        static readonly Dictionary<string, string> none = new Dictionary<string, string>();

        public static string Language
        {
            get
            {
                var chosen = Environment.GetEnvironmentVariable("SEEK_LANG") ?? App.Store.Prefs.language;
                return chosen == "system" ? (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "vi" ? "vi" : "en") : chosen;
            }
        }
        public static Dictionary<string, string> Words { get { return Language == "vi" ? vi : none; } }
        public static string T(string s) { string t; return s != null && Words.TryGetValue(s, out t) ? t : s; }
        public static string F(string s, params object[] with) { return string.Format(T(s), with); }

        /// Without case or accents, so that "bao moi" finds "Báo Mới".
        public static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var ascii = true;
            foreach (var c in s) if (c > 127) { ascii = false; break; }
            if (ascii) return s.ToLowerInvariant();
            var b = new StringBuilder(s.Length);
            foreach (var c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(c == 'đ' ? 'd' : c);
            return b.ToString();
        }
    }

    /// Sums typed in the field: + - * / ^ % and brackets.
    class Sum
    {
        readonly string s; int i;
        Sum(string text) { s = text; }

        /// The answer, or null when it isn't a sum.
        public static string Of(string q)
        {
            if (q.Length > 80 || !Regex.IsMatch(q, @"^[\d\s.,+\-*/^%()x×÷]+$") || !Regex.IsMatch(q, @"\d\s*[)%]*\s*[+\-*/^x×÷%]") || Regex.IsMatch(q, @"\d+[-/]\d+[-/]\d+")) return null;
            var t = Regex.Replace(q, @",(?=\d{3}(\D|$))", "").Replace(',', '.').Replace('x', '*').Replace('×', '*').Replace('÷', '/').Replace(" ", "");
            try
            {
                var p = new Sum(t); var v = p.Add();
                if (p.i != t.Length || double.IsNaN(v) || double.IsInfinity(v)) return null;
                return Math.Round(v, 10).ToString("0.##########", CultureInfo.InvariantCulture);
            }
            catch (Exception) { return null; }
        }
        char C { get { return i < s.Length ? s[i] : '\0'; } }
        double Add() { var v = Times(); while (C == '+' || C == '-') { var o = s[i++]; var r = Times(); v = o == '+' ? v + r : v - r; } return v; }
        double Times() { var v = Sign(); while (C == '*' || C == '/') { var o = s[i++]; var r = Sign(); v = o == '*' ? v * r : v / r; } return v; }
        double Sign() { if (C == '-') { i++; return -Sign(); } return Power(); }
        double Power() { var v = Part(); if (C == '^') { i++; return Math.Pow(v, Sign()); } return v; }
        double Part()
        {
            double v;
            if (C == '(') { i++; v = Add(); if (C != ')') throw new FormatException(); i++; }
            else { var m = Regex.Match(s.Substring(i), @"^(\d+\.?\d*|\.\d+)"); if (!m.Success) throw new FormatException(); i += m.Length; v = double.Parse(m.Value, CultureInfo.InvariantCulture); }
            while (C == '%') { i++; v /= 100; }
            return v;
        }
    }

    partial class Window
    {
        public string Recording; // the command whose keys are being chosen

        bool Record(string name, bool modified)
        {
            var id = Recording;
            if (name == "Esc") { Recording = null; Panels("settings"); return true; }
            if (name == null) return false;
            string note = null;
            if (!modified || Regex.IsMatch(name, @"(Tab|Esc)$")) note = L.T("Use Ctrl, Alt or an F key.");
            else if (Regex.IsMatch(name, @"^((Ctrl|Alt)\+[1-9]|Ctrl\+[ACVXZ])$")) note = L.F("{0} can't be changed.", name);
            else
            {
                var had = Command.For(name);
                if (had != null && had.Id != id) note = L.F("{0} is already {1}.", name, L.T(had.Title));
                else { Recording = null; App.Store.Keys[id] = name; Command.Rekey(); App.Store.Touch(); Panels("settings"); return true; }
            }
            Recording = null;
            Panels("settings"); Over.Tell(new { t = "note", text = note });
            return true;
        }

        // ---- Many tabs

        public void ShowClosed()
        {
            Over.Open("list", new { what = "closed", title = "Recently Closed", empty = "Nothing closed yet.", rows = shut.Select((s, i) => new { id = i.ToString(), title = string.IsNullOrEmpty(s.name) ? string.IsNullOrEmpty(s.title) ? s.url : s.title : s.name, sub = Address.Host(s.url), host = Address.Host(s.url) }).Reverse().ToList() }, 560, -1, -1, shut.Select(s => Address.Host(s.url)));
        }

        public void CloseSame()
        {
            var n = 0;
            foreach (var g in Here.Where(t => !t.Private && t.Url != "").GroupBy(t => t.Url).Where(g => g.Count() > 1).ToList())
            {
                var keep = g.OrderByDescending(t => t == Active).ThenByDescending(t => t.Pinned).ThenByDescending(t => t.Audible).ThenByDescending(t => t.Seen).First();
                foreach (var t in g.Where(t => t != keep && !t.Pinned && !t.Audible && t.Fetching == 0).ToList()) { Close(t, true); n++; }
            }
            Toast(n == 0 ? L.T("No duplicates") : n == 1 ? L.T("One duplicate closed") : L.F("{0} duplicates closed", n));
        }

        public void CloseEmpty()
        {
            var empty = Here.Where(t => t.Blank && t.Split == null).ToList();
            if (empty.Count == Here.Count()) empty.Remove(empty.Contains(Active) ? Active : empty.LastOrDefault());
            foreach (var t in empty.OrderBy(t => t == Active)) Close(t, true);
            Push();
        }

        public void Sort()
        {
            var at = Tabs.Select((t, i) => i).Where(i => Tabs[i].SpaceId == SpaceId && !Tabs[i].Pinned).ToList();
            var row = at.Select(i => Tabs[i]).ToList();
            // Pages side by side stay together, where the first of them goes.
            var sorted = row.OrderBy(t => (t.Split == null ? t : row.First(x => t.Split.Contains(x))).Url == "").ThenBy(t => Address.Site((t.Split == null ? t : row.First(x => t.Split.Contains(x))).SiteHost), StringComparer.OrdinalIgnoreCase).ToList();
            for (var i = 0; i < at.Count; i++) Tabs[at[i]] = sorted[i];
            Toast("Tabs are in order"); Arrange(); Push(); App.Store.Touch();
        }

        public void BookmarkAll()
        {
            var n = 0;
            foreach (var t in Here.Where(t => !t.Private && Address.IsWeb(t.Url)).Reverse().ToList())
                if (!App.Store.Bookmarks.Any(b => b.url == t.Url)) { App.Store.Bookmarks.Insert(0, new Bookmark { id = Store.NewId(), title = t.Label, url = t.Url }); n++; }
            Toast(L.F("{0} bookmarked", n)); App.Store.Touch(); App.Everyone(w => w.Push());
        }

        public static string BookmarkFile()
        {
            Func<string, string> safe = System.Net.WebUtility.HtmlEncode;
            return "<!DOCTYPE NETSCAPE-Bookmark-file-1>\n<META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">\n<TITLE>Bookmarks</TITLE>\n<H1>Bookmarks</H1>\n<DL><p>\n"
                + string.Concat(App.Store.Bookmarks.Select(b => "<DT><A HREF=\"" + safe(b.url) + "\">" + safe(b.title ?? b.url) + "</A>\n")) + "</DL><p>\n";
        }
        public void ExportBookmarks()
        {
            using (var d = new System.Windows.Forms.SaveFileDialog { Filter = "HTML|*.html", FileName = "Bookmarks.html" })
                if (d.ShowDialog(this) == System.Windows.Forms.DialogResult.OK) { File.WriteAllText(d.FileName, BookmarkFile(), new UTF8Encoding(false)); Toast("Bookmarks saved"); }
        }

        /// The sites you go to most, for a new tab. Counted again at most once a minute.
        static List<Bookmark> often = new List<Bookmark>(); static double oftenAt;
        static IEnumerable<Bookmark> Often()
        {
            if (Store.Now - oftenAt < 60000) return often;
            oftenAt = Store.Now;
            return often = App.Store.History.Values.Where(v => v.n > 1).GroupBy(v => Address.Host(v.url)).Select(g => new { host = g.Key, n = g.Sum(v => v.n), top = g.OrderBy(v => v.url.Length).First() })
                .Where(x => x.n >= 4).OrderByDescending(x => x.n).Take(16).Select(x => new Bookmark { url = Regex.Match(x.top.url, "^https?://[^/]+").Value + "/", title = x.host }).ToList();
        }
        public static void ForgetOften() { often = new List<Bookmark>(); oftenAt = 0; }

        /// What Seek adds to a page's right-click menu.
        public void PageMenu(Tab tab, CoreWebView2ContextMenuRequestedEventArgs e)
        {
            var at = 0; var on = e.ContextMenuTarget;
            Action<string, Action> add = (label, run) =>
            {
                var i = App.Env.CreateContextMenuItem(label.Replace("&", "&&"), null, CoreWebView2ContextMenuItemKind.Command);
                i.CustomItemSelected += (s, a) => BeginInvoke(run);
                e.MenuItems.Insert(at++, i);
            };
            if (on.HasLinkUri && Address.IsWeb(on.LinkUri))
            {
                var to = on.LinkUri;
                if (!tab.Pinned) add(L.T("Open link beside this page"), () => { Show(tab); var t = Add(new Tab { Private = tab.Private }, tab); SplitWith(t); t.Go(to); });
                add(L.T("Open link in a private tab"), () => OpenTab(to, true, true));
                if (Clean(to) != to) add(L.T("Copy link without tracking"), () => Copy(Clean(to)));
            }
            if (on.HasSelection && !string.IsNullOrWhiteSpace(on.SelectionText))
            {
                var words = Regex.Replace(on.SelectionText, @"\s+", " ").Trim(); if (words.Length > 300) words = words.Substring(0, 300);
                add(L.F("Search {0} for “{1}”", Address.EngineName, words.Length > 30 ? words.Substring(0, 30) + "…" : words), () => Show(Add(new Tab { Private = tab.Private, Opener = tab, Url = Address.Search(words) }, tab)));
            }
            if (at > 0) e.MenuItems.Insert(at, App.Env.CreateContextMenuItem("", null, CoreWebView2ContextMenuItemKind.Separator));
        }
    }
}
