using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.IO;
using System.Xml.Serialization;
using TapMinimize;
using Binding = TapMinimize.Binding;
class Tests {
 static int assertions;
 static void Check(bool value, string name) { assertions++; if(!value) throw new Exception(name); Console.WriteLine("PASS " + name); }
 static int Tap(TapDetector d, int key, long at, int wanted, int count) { d.Release(key,true,at,500,wanted,count); return d.Release(key,false,at+10,500,wanted,count); }
 static void Pump() { Application.DoEvents(); Thread.Sleep(150); Application.DoEvents(); }
 [STAThread] static int Main(string[] args) {
  if(args.Length > 0 && args[0] == "--fixture") { Application.Run(new Form { Text="TapMinimize other app verification" }); return 0; }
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
   var settings = new Settings();
   settings.Bindings.Add(new Binding { Path="A.exe", Key=17, Taps=3, Restore=true });
   settings.Bindings.Add(new Binding { Path="B.exe", Key=17, Taps=3 });
   settings.Bindings.Add(new Binding { Path="C.exe", Key=17, Taps=3, Enabled=false });
   var router = new ShortcutRouter(settings);
   for(int i=0;i<2;i++) { router.Feed(162,true,i*100); Check(router.Feed(162,false,i*100+10).Count==0,"shared shortcut waits for complete taps"); }
   router.Feed(162,true,200); var actions=router.Feed(162,false,210);
   Check(actions.Count==2 && actions[0].Path=="A.exe" && actions[0].Restore && actions[1].Path=="B.exe" && !actions[1].Restore,"one shortcut triggers both enabled apps with independent restore options");
   var xml = new XmlSerializer(typeof(Settings));
   using(var text=new StringWriter()) { xml.Serialize(text,settings); using(var input=new StringReader(text.ToString())) { var loaded=(Settings)xml.Deserialize(input); Check(loaded.Bindings.Count==3 && loaded.Bindings[0].Restore && !loaded.Bindings[1].Restore,"shared assignments and restore options survive settings round trip"); } }
   using(var input=new StringReader("<Settings><Gap>500</Gap><Bindings><Binding><Path>A.exe</Path><Key>17</Key><Taps>3</Taps><Enabled>true</Enabled></Binding></Bindings></Settings>")) { var loaded=(Settings)xml.Deserialize(input); Check(!loaded.Bindings[0].Restore,"old settings retain minimize-only behavior"); }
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
    var result = Native.Apply(path,true); Pump();
    Check(result.Restored && result.Count==2 && !Native.IsIconic(first.Handle) && !Native.IsIconic(second.Handle),"repeat restores all minimized windows");
    second.WindowState=FormWindowState.Minimized; Pump();
    result=Native.Apply(path,true); Pump();
    Check(!result.Restored && result.Count==1 && Native.IsIconic(first.Handle) && Native.IsIconic(second.Handle),"mixed window state minimizes remaining windows");
    Check(Native.Apply(path,false).Count==0 && Native.IsIconic(first.Handle),"minimize-only option never restores");
    Native.Apply(path,true); Pump();
    string otherPath=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"OtherApp.exe");
    File.Copy(path,otherPath,true);
    using(var other=Process.Start(new ProcessStartInfo(otherPath,"--fixture") { UseShellExecute=false })) {
     try {
      for(int attempt=0;attempt<100;attempt++) { other.Refresh(); if(other.MainWindowHandle!=IntPtr.Zero) break; Thread.Sleep(50); }
      other.Refresh(); Check(other.MainWindowHandle!=IntPtr.Zero,"second app fixture opens");
      settings.Bindings.Clear(); settings.Bindings.Add(new Binding { Path=path,Key=17,Taps=3,Restore=true }); settings.Bindings.Add(new Binding { Path=otherPath,Key=17,Taps=3,Restore=false }); router.Reset();
      for(int round=0;round<2;round++) {
       for(int i=0;i<3;i++) { router.Feed(162,true,round*1000+i*100); actions=router.Feed(162,false,round*1000+i*100+10); }
       foreach(var action in actions) Native.Apply(action.Path,action.Restore); Pump();
       Check(round==0 ? Native.IsIconic(first.Handle) && Native.IsIconic(second.Handle) && Native.IsIconic(other.MainWindowHandle) : !Native.IsIconic(first.Handle) && !Native.IsIconic(second.Handle) && Native.IsIconic(other.MainWindowHandle),round==0 ? "shared shortcut minimizes two different apps" : "repeat restores opted-in app while other app stays minimized");
      }
     } finally { other.CloseMainWindow(); if(!other.WaitForExit(3000)) other.Kill(); }
    }
   }
   Console.WriteLine(assertions + " checks passed."); return 0;
  } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
 }
}
