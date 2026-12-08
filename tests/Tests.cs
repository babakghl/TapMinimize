using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using TapMinimize;
class Tests {
 static int assertions;
 static void Check(bool value, string name) { assertions++; if(!value) throw new Exception(name); Console.WriteLine("PASS " + name); }
 static int Tap(TapDetector d, int key, long at, int wanted, int count) { d.Release(key,true,at,500,wanted,count); return d.Release(key,false,at+10,500,wanted,count); }
 [STAThread] static int Main() {
  try {
   var d = new TapDetector();
   Check(Tap(d,162,0,17,3)==0 && Tap(d,163,100,17,3)==0 && Tap(d,162,200,17,3)==1,"three Ctrl taps, either side");
   Check(Tap(d,162,300,17,3)==0,"trigger resets count");
   d.Reset(); Tap(d,162,0,17,3); Tap(d,162,700,17,3); Check(Tap(d,162,800,17,3)==0,"timeout resets sequence");
   Check(Tap(d,162,900,17,3)==1,"sequence works after timeout");
   d.Reset(); Tap(d,162,0,17,3);
   d.Release(162,true,100,500,17,3); d.Release(67,true,110,500,17,3); d.Release(67,false,120,500,17,3); d.Release(162,false,130,500,17,3);
   Check(Tap(d,162,200,17,3)==0 && Tap(d,162,300,17,3)==0,"Ctrl+C interrupts taps");
   Check(Tap(d,162,400,17,3)==1,"three clean taps after chord");
   d.Reset(); d.Release(112,true,0,500,112,2); d.Release(112,true,10,500,112,2); d.Release(112,true,20,500,112,2);
   Check(d.Release(112,false,30,500,112,2)==0 && Tap(d,112,100,112,2)==1,"held key auto-repeat counts once");
   d.Reset(); Tap(d,162,0,17,2); Tap(d,65,100,17,2); Check(Tap(d,162,200,17,2)==0,"other keys interrupt sequence");
   d.Reset(); Check(d.Release(162,false,0,500,17,2)==0,"unmatched release ignored");
   d.Reset(); Tap(d,162,0,17,2); d.Reset(); Check(Tap(d,162,100,17,2)==0,"pause reset clears history");
   Application.EnableVisualStyles();
   using(var first = new Form { Text="TapMinimize verification A" })
   using(var second = new Form { Text="TapMinimize verification B" }) {
    first.Show(); second.Show(); Application.DoEvents();
    string path = Process.GetCurrentProcess().MainModule.FileName;
    Check(Native.Minimize(path + ".other") == 0,"different executable path does not match");
    Check(!Native.IsIconic(first.Handle) && !Native.IsIconic(second.Handle),"test windows start restored");
    int n = Native.Minimize(path);
    Application.DoEvents(); Thread.Sleep(150); Application.DoEvents();
    Check(n == 2 && Native.IsIconic(first.Handle) && Native.IsIconic(second.Handle),"minimizes all matching windows including background window");
    Check(Native.Minimize(path)==0,"already minimized windows skipped");
   }
   Console.WriteLine(assertions + " checks passed."); return 0;
  } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
 }
}
