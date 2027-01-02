# Drives Seek's own windows: windows.ps1 PID "do|Window|Button;type|Window|Field|text;chars|Window|text;key|Window|code;wait|Window|ms;list|Window"
param([int]$ProcId,[string]$Do)
[Console]::OutputEncoding=[Text.Encoding]::UTF8
Add-Type -ReferencedAssemblies Accessibility @'
using System;using System.Collections.Generic;using System.Runtime.InteropServices;using System.Text;
public class H{[DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);[DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int p);delegate bool P(IntPtr h,IntPtr l);[DllImport("user32.dll")] static extern bool EnumWindows(P p,IntPtr l);[DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr w,P p,IntPtr l);[DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int n);[DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
[DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,string l);[DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);[DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint id,ref Guid g,[MarshalAs(UnmanagedType.Interface)] out object o);
public static IntPtr Of(int pid,string name){IntPtr r=IntPtr.Zero;EnumWindows((h,l)=>{int p;GetWindowThreadProcessId(h,out p);if(p==pid&&IsWindowVisible(h)){var b=new StringBuilder(300);GetWindowText(h,b,300);if(b.ToString()==name){r=h;return false;}}return true;},IntPtr.Zero);return r;}
static string Name(IntPtr h){try{var g=new Guid("618736e0-3c3d-11cf-810c-00aa00389b71");object o;if(AccessibleObjectFromWindow(h,0xFFFFFFFC,ref g,out o)!=0)return "";return ((Accessibility.IAccessible)o).get_accName(0)??"";}catch(Exception){return "";}}
static string Cls(IntPtr h){var b=new StringBuilder(99);GetClassName(h,b,99);return b.ToString();}
public static List<IntPtr> Kids(IntPtr w){var a=new List<IntPtr>();EnumChildWindows(w,(h,l)=>{if(IsWindowVisible(h))a.Add(h);return true;},IntPtr.Zero);return a;}
public static string All(IntPtr w){var s=new List<string>();foreach(var k in Kids(w)){var n=Name(k);if(n!="")s.Add(n);}return string.Join(" / ",s);}
public static void Key(IntPtr w,int k){foreach(var c in Kids(w))if(Cls(c).ToUpper().Contains("EDIT")){PostMessage(c,0x100,(IntPtr)k,(IntPtr)1);PostMessage(c,0x101,(IntPtr)k,(IntPtr)(long)0xC0000001u);return;}}
public static void Chars(IntPtr w,string t){foreach(var c in Kids(w))if(Cls(c).ToUpper().Contains("EDIT")){foreach(var x in t){PostMessage(c,0x102,(IntPtr)x,(IntPtr)1);System.Threading.Thread.Sleep(35);}return;}}
public static bool Act(IntPtr w,string n,string text){foreach(var k in Kids(w)){var c=Cls(k).ToUpper();if(!c.Contains(text==null?"BUTTON":"EDIT")||Name(k)!=n)continue;if(text==null)PostMessage(k,0xF5,IntPtr.Zero,IntPtr.Zero);else SendMessage(k,0xC,IntPtr.Zero,text);return true;}return false;}}
'@
function Win($n){for($i=0;$i -lt 50;$i++){$h=[H]::Of($ProcId,$n);if($h -ne [IntPtr]::Zero){return $h};Start-Sleep -m 50};return [IntPtr]::Zero}
foreach($c in $Do.Split(';')){$a=$c.Split('|')
 if($a[0] -eq 'no'){Start-Sleep -m 400;"no $($a[1]): $([H]::Of($ProcId,$a[1]) -eq [IntPtr]::Zero)";continue}
 $w=Win $a[1];if($w -eq [IntPtr]::Zero){"MISSING window $($a[1])";continue}
 if($a[0] -eq 'has'){"has $($a[1])";continue}
 if($a[0] -eq 'key'){[H]::Key($w,[int]$a[2]);Start-Sleep -m 350;continue}
 if($a[0] -eq 'chars'){[H]::Chars($w,$a[2]);continue}
 if($a[0] -eq 'wait'){Start-Sleep -m ([int]$a[2]);continue}
 if($a[0] -eq 'list'){[H]::All($w);continue}
 $ok=$false;for($i=0;$i -lt 20 -and !$ok;$i++){$ok=[H]::Act($w,$a[2],$(if($a[0] -eq 'type'){$a[3]}else{[NullString]::Value}));if(!$ok){Start-Sleep -m 50}}
 if($ok){"$($a[0]) $($a[2])"}else{"MISSING $($a[2]) in $($a[1])"};Start-Sleep -m 250}
