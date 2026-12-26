# Starts Gmail Reader on a separate, invisible Windows desktop and works it by posted keys, so it never takes the user's
# keyboard focus. Prints the window title and the selected line or focused box after each step. From Text Reader's tool.
# Control and Alt can't be posted this way. Steps: a letter, enter, esc, up, down, text:words, button:Name, wait:seconds,
# altf4 (what Alt+F4 sends), menu (Shift+F10), again (starts a second copy, as the shortcut's key does).
# Without --sample, set SARAHAPPDATA to an empty folder first and close the real app; delete nvdaControllerClient.dll from
# the test build so NVDA stays quiet.
# Usage: hidden-desktop-test.ps1 -Exe <GmailReader.exe> [-Arguments '--sample'] -Steps 'enter,esc,c,text:Hello' [-Quiet]
param([Parameter(Mandatory)][string]$Exe, [string]$Arguments = '--sample', [string]$Steps = '', [switch]$Quiet)
Add-Type @"
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Text; using System.Threading;
public static class HiddenDesktop {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x,y,xs,ys,xc,yc,fill,flags; public short show, r2; public IntPtr r3,i,o,e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p,t; public int pid,tid; }
  [StructLayout(LayoutKind.Sequential)] struct GUI { public int cb, flags; public IntPtr active, focus, capture, menu, move, caret; public int l,t,r,b; }
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string n, IntPtr d, IntPtr m, int f, uint a, IntPtr s);
  [DllImport("user32.dll")] static extern bool SetThreadDesktop(IntPtr d);
  [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr d);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string a, StringBuilder c, IntPtr p, IntPtr t, bool i, int f, IntPtr e, string d, ref SI s, out PI pi);
  [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(int t, ref GUI g);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, StringBuilder l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  delegate bool Enum(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Enum e, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  static string Txt(IntPtr h) { int n=(int)SendMessage(h,0xE,IntPtr.Zero,IntPtr.Zero); var s=new StringBuilder(n+1); SendMessage(h,0xD,(IntPtr)(n+1),s); return s.ToString(); }
  static string Cls(IntPtr h) { var s=new StringBuilder(200); GetClassName(h,s,200); return s.ToString(); }
  public static List<string> Run(string exe, string args, string[] steps, bool quiet) {
    var log=new List<string>(); var th=new Thread(()=>{ try { Go(exe,args,steps,quiet,log); } catch(Exception e){ log.Add("FAILED "+e.Message);} }); th.Start(); th.Join(); return log; }
  static void Go(string exe, string args, string[] steps, bool quiet, List<string> log) {
    var d=CreateDesktop("GmailReaderTest",IntPtr.Zero,IntPtr.Zero,0,0x10000000,IntPtr.Zero); if(d==IntPtr.Zero||!SetThreadDesktop(d)){ log.Add("FAILED no desktop"); return; }
    var si=new SI(); si.cb=Marshal.SizeOf(typeof(SI)); si.desktop="GmailReaderTest"; PI pi;
    if(!CreateProcess(null,new StringBuilder("\""+exe+"\" "+args),IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,null,ref si,out pi)){ log.Add("FAILED to start"); return; }
    var proc=System.Diagnostics.Process.GetProcessById(pi.pid);
    try {
      var g=new GUI(); g.cb=Marshal.SizeOf(typeof(GUI));
      for(int i=0;i<60;i++){ Thread.Sleep(200); GetGUIThreadInfo(pi.tid,ref g); if(g.focus!=IntPtr.Zero) break; }
      Thread.Sleep(quiet?6000:700);
      Say("start",pi.tid,quiet,log);
      foreach(var step in steps) {
        if(step.Length==0) continue;
        GetGUIThreadInfo(pi.tid,ref g);
        if(step.StartsWith("text:")) foreach(char c in step.Substring(5)) PostMessage(g.focus,0x102,(IntPtr)c,IntPtr.Zero);
        else if(step.StartsWith("button:")) { IntPtr b=IntPtr.Zero; EnumChildWindows(g.active,(h,l)=>{ if(IsWindowVisible(h)&&Txt(h).Replace("&","").StartsWith(step.Substring(7))) b=h; return true; },IntPtr.Zero); if(b==IntPtr.Zero) log.Add("no button "+step); else PostMessage(b,0xF5,IntPtr.Zero,IntPtr.Zero); }
        else if(step.StartsWith("wait:")) Thread.Sleep(int.Parse(step.Substring(5))*1000); // seconds, for sending
        else if(step=="menu") PostMessage(g.focus,0x7B,g.focus,(IntPtr)(-1));
        else if(step=="again") { PI ai; var s2=new SI(); s2.cb=Marshal.SizeOf(typeof(SI)); s2.desktop="GmailReaderTest"; CreateProcess(null,new StringBuilder("\""+exe+"\""),IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,null,ref s2,out ai); Thread.Sleep(1500); }
        else if(step=="altf4") PostMessage(g.active,0x112,(IntPtr)0xF060,IntPtr.Zero); // what Alt+F4 sends: the real app hides
        else { int k=step=="enter"?13:step=="esc"?27:step=="down"?40:step=="up"?38:step=="slash"?0xBF:step=="f1"?0x70:char.ToUpper(step[0]); PostMessage(g.focus,0x100,(IntPtr)k,(IntPtr)1); }
        Thread.Sleep(700); Say(step,pi.tid,quiet,log);
      }
      GetGUIThreadInfo(pi.tid,ref g); if(g.active!=IntPtr.Zero) PostMessage(g.active,0x10,IntPtr.Zero,IntPtr.Zero);
      if(proc.WaitForExit(g.active!=IntPtr.Zero?8000:1500)) log.Add("closed cleanly");
      else {
        // The real app only hides on Alt+F4 and stays in the notification area: "--quit" ends it.
        GetGUIThreadInfo(pi.tid,ref g); log.Add(g.active==IntPtr.Zero||!IsWindowVisible(g.active)?"hid its window, still running":"WINDOW STILL SHOWING");
        PI qi; var qs=new SI(); qs.cb=Marshal.SizeOf(typeof(SI)); qs.desktop="GmailReaderTest";
        CreateProcess(null,new StringBuilder("\""+exe+"\" --quit"),IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,null,ref qs,out qi);
        log.Add(proc.WaitForExit(8000)?"quit cleanly":"DID NOT QUIT");
      }
    } finally { if(!proc.HasExited) proc.Kill(); }
  }
  static void Say(string step,int tid,bool quiet,List<string> log) {
    var g=new GUI(); g.cb=Marshal.SizeOf(typeof(GUI)); GetGUIThreadInfo(tid,ref g);
    string cls=Cls(g.focus), what; int n=0;
    if(cls.ToUpper().Contains("LISTBOX")) { n=(int)SendMessage(g.focus,0x18B,IntPtr.Zero,IntPtr.Zero); int i=(int)SendMessage(g.focus,0x188,IntPtr.Zero,IntPtr.Zero); var s=new StringBuilder(9000); if(i>=0) SendMessage(g.focus,0x189,(IntPtr)i,s); what="list line "+(i+1)+" of "+n+": "+(quiet?s.Length+" characters":s.ToString()); }
    else what=cls.Split('.').Length>1?cls.Split('.')[1]+": "+(quiet?"":Txt(g.focus)):cls;
    log.Add("["+step+"] "+(g.active!=IntPtr.Zero&&!IsWindowVisible(g.active)?"(hidden) ":"")+(quiet?"title "+Txt(g.active).Length+" characters":Txt(g.active))+" | "+what);
  }
}
"@
[HiddenDesktop]::Run((Resolve-Path $Exe).Path, $Arguments, $Steps.Split(','), [bool]$Quiet)