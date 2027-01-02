# A picture of all of one program's windows, also when something covers them: shot.ps1 PID file.png
param($ProcId,$Out)
Add-Type -ReferencedAssemblies System.Drawing @'
using System;using System.Drawing;using System.Runtime.InteropServices;using System.Text;using System.Collections.Generic;
public class W{ [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);[DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr d,uint f);[DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out R r);[DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);[DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int p);delegate bool P(IntPtr h,IntPtr l);[DllImport("user32.dll")] static extern bool EnumWindows(P p,IntPtr l);
struct R{public int L,T,Ri,B;}
public static string Go(int pid,string o){SetProcessDpiAwarenessContext((IntPtr)(-4));var hs=new List<IntPtr>();EnumWindows((h,l)=>{int p;GetWindowThreadProcessId(h,out p);if(p==pid&&IsWindowVisible(h))hs.Add(h);return true;},IntPtr.Zero);hs.Reverse();R f=new R();Bitmap all=null;Graphics g=null;string s="";foreach(var h in hs){R r;GetWindowRect(h,out r);if(r.Ri-r.L<20)continue;s+=(r.Ri-r.L)+"x"+(r.B-r.T)+"@"+r.L+","+r.T+" ";var b=new Bitmap(r.Ri-r.L,r.B-r.T);using(var q=Graphics.FromImage(b)){var d=q.GetHdc();PrintWindow(h,d,2);q.ReleaseHdc(d);}if(all==null){all=b;f=r;g=Graphics.FromImage(all);}else g.DrawImage(b,r.L-f.L,r.T-f.T);}if(all!=null)all.Save(o);return s;}}
'@
[W]::Go($ProcId,$Out)
