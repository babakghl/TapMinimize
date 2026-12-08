using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace TapMinimize {
 public class Binding {
  public string Path { get; set; }
  public int Key { get; set; }
  public int Taps { get; set; }
  public bool Enabled { get; set; }
  public Binding() { Enabled = true; Taps = 3; }
 }
 public class Settings {
  public int Gap = 500;
  public List<Binding> Bindings = new List<Binding>();
 }
 public sealed class TapDetector {
  readonly HashSet<int> down = new HashSet<int>();
  int candidate = -1, lastKey = -1, count;
  long last;
  bool dirty;
  public static int Normalize(int key) {
   if(key == 162 || key == 163) return 17;
   if(key == 160 || key == 161) return 16;
   if(key == 164 || key == 165) return 18;
   return key;
  }
  public void Reset() { down.Clear(); candidate = lastKey = -1; count = 0; dirty = false; }
  public int Release(int raw, bool isDown, long now, int gap, int requiredKey, int requiredTaps) {
   int key = Normalize(raw);
   if(isDown) {
    if(!down.Add(raw)) return 0;
    if(down.Count == 1) { candidate = key; dirty = false; }
    else { dirty = true; count = 0; }
    return 0;
   }
   if(!down.Remove(raw)) return 0;
   if(down.Count != 0) return 0;
   if(dirty || key != candidate || key != requiredKey) { count = 0; return 0; }
   if(key != lastKey || now - last > gap || now - last < 0) count = 0;
   last = now; lastKey = key;
   count++;
   if(count < requiredTaps) return 0;
   count = 0; return 1;
  }
 }
 internal static class Native {
  public delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
  public delegate bool WindowProc(IntPtr window, IntPtr param);
  [DllImport("user32.dll", SetLastError=true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
  [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
  [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr msg, IntPtr data);
  [DllImport("kernel32.dll", CharSet=CharSet.Auto)] public static extern IntPtr GetModuleHandle(string name);
  [DllImport("user32.dll")] public static extern bool EnumWindows(WindowProc proc, IntPtr param);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
  [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr hwnd, int command);
  [DllImport("kernel32.dll", SetLastError=true)] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);
  [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr handle);
  public static string ProcessPath(uint pid) {
   IntPtr p = OpenProcess(0x1000, false, pid);
   if(p == IntPtr.Zero) return null;
   try { var s = new StringBuilder(32768); int n = s.Capacity; return QueryFullProcessImageName(p, 0, s, ref n) ? s.ToString() : null; }
   finally { CloseHandle(p); }
  }
  public static int Minimize(string path) {
   int changed = 0;
   EnumWindows(delegate(IntPtr hwnd, IntPtr unused) {
    if(!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
    uint pid; GetWindowThreadProcessId(hwnd, out pid);
    if(String.Equals(ProcessPath(pid), path, StringComparison.OrdinalIgnoreCase)) {
     if(ShowWindowAsync(hwnd, 6)) changed++;
    }
    return true;
   }, IntPtr.Zero);
   return changed;
  }
 }
 public sealed class MainForm : Form {
  Settings settings;
  readonly string config = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TapMinimize", "settings.xml");
  readonly ListView list = new ListView();
  readonly TextBox file = new TextBox();
  readonly ComboBox key = new ComboBox();
  readonly NumericUpDown taps = new NumericUpDown(), gap = new NumericUpDown();
  readonly Label status = new Label();
  readonly CheckBox paused = new CheckBox();
  readonly NotifyIcon tray = new NotifyIcon();
  readonly List<TapDetector> detectors = new List<TapDetector>();
  Native.HookProc callback;
  IntPtr hook;
  bool quitting, filling;
  class KeyChoice {
   public int Code; public string Label;
   public override string ToString() { return Label; }
   public KeyChoice(int code, string label) { Code = code; Label = label; }
  }
  public MainForm() {
   Text = "TapMinimize"; ClientSize = new Size(790, 525); MinimumSize = new Size(720, 560);
   Font = new Font("Segoe UI", 10); StartPosition = FormStartPosition.CenterScreen;
   settings = LoadSettings();
   var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 7 };
   root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
   root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
   root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
   Controls.Add(root);
   root.Controls.Add(new Label { Text = "Your apps. A few taps away.", Font = new Font(Font.FontFamily, 17, FontStyle.Bold), AutoSize = true });
   root.Controls.Add(new Label { Text = "Tap an assigned key repeatedly to minimize all windows of that app, even in the background.", Dock = DockStyle.Fill });
   list.Dock = DockStyle.Fill; list.View = View.Details; list.FullRowSelect = true; list.MultiSelect = false; list.CheckBoxes = true; list.HideSelection = false;
   list.Columns.Add("App / enabled", 180); list.Columns.Add("Shortcut", 120); list.Columns.Add("Executable", 405);
   list.SelectedIndexChanged += delegate { FillEditor(); };
   list.ItemChecked += delegate(object sender, ItemCheckedEventArgs e) {
    if(filling || e.Item.Index >= settings.Bindings.Count) return;
    settings.Bindings[e.Item.Index].Enabled = e.Item.Checked; ResetDetectors(); SaveSettings();
   };
   root.Controls.Add(list);
   var pathRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
   pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
   file.Dock = DockStyle.Fill; file.ReadOnly = true; file.PlaceholderCompat();
   pathRow.Controls.Add(file); var browse = new Button { Text = "Browse…", Dock = DockStyle.Fill }; pathRow.Controls.Add(browse);
   browse.Click += delegate { using(var dialog = new OpenFileDialog { Filter = "Windows applications (*.exe)|*.exe", Title = "Select the app's executable" }) if(dialog.ShowDialog(this) == DialogResult.OK) file.Text = System.IO.Path.GetFullPath(dialog.FileName); };
   root.Controls.Add(pathRow);
   var edit = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
   edit.Controls.Add(new Label { Text = "Key", AutoSize = true, Margin = new Padding(0, 8, 6, 0) });
   key.DropDownStyle = ComboBoxStyle.DropDownList; key.Width = 110;
   key.Items.Add(new KeyChoice(17,"Ctrl")); key.Items.Add(new KeyChoice(16,"Shift")); key.Items.Add(new KeyChoice(18,"Alt"));
   key.Items.Add(new KeyChoice(145,"Scroll Lock")); key.Items.Add(new KeyChoice(19,"Pause"));
   for(int i=1;i<=12;i++) key.Items.Add(new KeyChoice(111+i,"F"+i));
   for(int i=65;i<=90;i++) key.Items.Add(new KeyChoice(i,((char)i).ToString()));
   key.SelectedIndex = 0; edit.Controls.Add(key);
   edit.Controls.Add(new Label { Text = "Taps", AutoSize = true, Margin = new Padding(12,8,6,0) }); taps.Minimum = 2; taps.Maximum = 6; taps.Value = 3; taps.Width = 55; edit.Controls.Add(taps);
   var add = new Button { Text = "Add", Width = 82 }; add.Click += delegate { Store(false); }; edit.Controls.Add(add);
   var update = new Button { Text = "Update", Width = 82 }; update.Click += delegate { Store(true); }; edit.Controls.Add(update);
   var remove = new Button { Text = "Remove", Width = 82 }; remove.Click += delegate { if(list.SelectedIndices.Count == 0) return; settings.Bindings.RemoveAt(list.SelectedIndices[0]); RefreshList(); SaveSettings(); }; edit.Controls.Add(remove);
   root.Controls.Add(edit);
   var options = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
   options.Controls.Add(new Label { Text = "Maximum gap between taps (ms)", AutoSize=true, Margin = new Padding(0,8,6,0) });
   gap.Minimum = 150; gap.Maximum = 1500; gap.Increment = 50; gap.Value = settings.Gap; gap.Width = 75; options.Controls.Add(gap);
   gap.ValueChanged += delegate { settings.Gap = (int)gap.Value; ResetDetectors(); SaveSettings(); };
   paused.Text = "Pause shortcuts"; paused.AutoSize = true; paused.Margin = new Padding(16,6,0,0); options.Controls.Add(paused);
   paused.CheckedChanged += delegate { ResetDetectors(); status.Text = paused.Checked ? "Shortcuts paused." : "Listening for your shortcuts."; };
   root.Controls.Add(options); status.Dock = DockStyle.Fill; status.Text = "Listening. Closing this window keeps TapMinimize in the system tray."; root.Controls.Add(status);
   tray.Icon = SystemIcons.Application; tray.Text = "TapMinimize"; tray.Visible = true;
   var menu = new ContextMenuStrip(); menu.Items.Add("Open TapMinimize", null, delegate { Show(); WindowState = FormWindowState.Normal; Activate(); });
   menu.Items.Add("Pause / resume shortcuts", null, delegate { paused.Checked = !paused.Checked; });
   menu.Items.Add("Quit", null, delegate { quitting = true; Close(); }); tray.ContextMenuStrip = menu;
   tray.DoubleClick += delegate { Show(); WindowState = FormWindowState.Normal; Activate(); };
   RefreshList(); callback = Hook;
   hook = Native.SetWindowsHookEx(13, callback, Native.GetModuleHandle(null), 0);
   if(hook == IntPtr.Zero) { paused.Checked = true; MessageBox.Show(this,"Could not start the keyboard listener. Windows error: " + Marshal.GetLastWin32Error(),Text); }
   FormClosing += delegate(object sender, FormClosingEventArgs e) {
    if(!quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); tray.ShowBalloonTip(2000,"TapMinimize is running","Double-click the tray icon to open. Right-click it to quit.",ToolTipIcon.Info); }
   };
  }
  protected override void Dispose(bool disposing) {
   if(hook != IntPtr.Zero) { Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
   if(disposing) { tray.Visible = false; tray.Dispose(); }
   base.Dispose(disposing);
  }
  Settings LoadSettings() {
   try {
    if(!File.Exists(config)) return new Settings();
    using(var stream = File.OpenRead(config)) {
     var s = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(stream);
     if(s.Gap < 150 || s.Gap > 1500 || s.Bindings == null) throw new InvalidDataException();
     s.Bindings.RemoveAll(delegate(Binding b) { return b == null || String.IsNullOrEmpty(b.Path) || b.Taps < 2 || b.Taps > 6 || b.Key < 1 || b.Key > 255; });
     return s;
    }
   } catch(Exception ex) { MessageBox.Show("Settings could not be loaded. Starting with an empty list.\n"+ex.Message,"TapMinimize"); return new Settings(); }
  }
  void SaveSettings() {
   try {
    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(config));
    string temp = config + ".tmp";
    using(var stream = File.Create(temp)) new XmlSerializer(typeof(Settings)).Serialize(stream,settings);
    if(File.Exists(config)) File.Replace(temp,config,null); else File.Move(temp,config);
   } catch(Exception ex) { MessageBox.Show(this,"Could not save settings:\n"+ex.Message,Text); }
  }
  string KeyName(int code) { foreach(KeyChoice choice in key.Items) if(choice.Code == code) return choice.Label; return ((Keys)code).ToString(); }
  void RefreshList() {
   filling = true; list.Items.Clear();
   foreach(var b in settings.Bindings) { var item = new ListViewItem(new [] {System.IO.Path.GetFileNameWithoutExtension(b.Path), KeyName(b.Key)+" x "+b.Taps,b.Path}); item.Checked = b.Enabled; list.Items.Add(item); }
   filling = false; ResetDetectors();
  }
  void ResetDetectors() { detectors.Clear(); foreach(var b in settings.Bindings) detectors.Add(new TapDetector()); }
  void FillEditor() {
   if(list.SelectedIndices.Count == 0) return; var b = settings.Bindings[list.SelectedIndices[0]]; file.Text = b.Path; taps.Value = b.Taps;
   foreach(KeyChoice choice in key.Items) if(choice.Code == b.Key) { key.SelectedItem = choice; break; }
  }
  void Store(bool update) {
   if(!File.Exists(file.Text) || !file.Text.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) { MessageBox.Show(this,"Browse to an existing .exe file first.",Text); return; }
   int index = update && list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1;
   if(update && index < 0) { MessageBox.Show(this,"Select an assignment to update.",Text); return; }
   int code = ((KeyChoice)key.SelectedItem).Code;
   for(int i=0;i<settings.Bindings.Count;i++) if(i != index && settings.Bindings[i].Key == code) { MessageBox.Show(this,"This key is already assigned. Choose another key or update its existing assignment.",Text); return; }
   var b = new Binding { Path = file.Text, Key = code, Taps = (int)taps.Value, Enabled = index < 0 || settings.Bindings[index].Enabled };
   if(index >= 0) settings.Bindings[index] = b; else settings.Bindings.Add(b);
   RefreshList(); SaveSettings(); status.Text = "Saved. " + KeyName(code) + " x " + b.Taps + " minimizes " + System.IO.Path.GetFileName(b.Path) + ".";
  }
  IntPtr Hook(int code, IntPtr message, IntPtr data) {
   if(code >= 0 && !paused.Checked) {
    int msg = message.ToInt32();
    if(msg == 0x100 || msg == 0x104 || msg == 0x101 || msg == 0x105) {
     int flags = Marshal.ReadInt32(data,8);
     if((flags & 0x10) == 0) {
      int raw = Marshal.ReadInt32(data); bool isDown = msg == 0x100 || msg == 0x104;
      long now = Stopwatch.GetTimestamp() / (Stopwatch.Frequency / 1000);
      for(int i=0;i<settings.Bindings.Count;i++) {
       var b = settings.Bindings[i];
       if(detectors[i].Release(raw,isDown,now,settings.Gap,b.Key,b.Taps) != 0 && b.Enabled) {
        string path = b.Path;
        BeginInvoke((Action)delegate { int n = Native.Minimize(path); status.Text = n > 0 ? "Minimized " + n + " window(s) of " + System.IO.Path.GetFileName(path) + "." : "No accessible, unminimized windows found for " + System.IO.Path.GetFileName(path) + "."; });
       }
      }
     }
    }
   }
   return Native.CallNextHookEx(hook,code,message,data);
  }
 }
 static class Compatibility { public static void PlaceholderCompat(this TextBox box) { box.AccessibleName = "Selected executable"; } }
 static class Program {
  [STAThread] static void Main() {
   bool created;
   using(var mutex = new Mutex(true,"Local\\TapMinimize",out created)) {
    if(!created) { MessageBox.Show("TapMinimize is already running. Open it from the system tray.","TapMinimize"); return; }
    Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
    using(var form = new MainForm()) Application.Run(form);
   }
  }
 }
}
