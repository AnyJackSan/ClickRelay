// SPDX-License-Identifier: MIT
// ClickRelay: multi-device auto-repeat for Windows x64.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;

[assembly: AssemblyTitle("ClickRelay")]
[assembly: AssemblyProduct("ClickRelay")]
[assembly: AssemblyInformationalVersion("0.3.6")]
[assembly: AssemblyFileVersion("0.3.6.0")]
[assembly: AssemblyDescription("Mouse, keyboard and gamepad auto-repeat for Windows / 多设备连点助手")]
[assembly: AssemblyVersion("0.3.6.0")]

namespace ClickRelay {
    public class Settings {
        public bool Included = true;
        public Settings Copy() { return (Settings)MemberwiseClone(); }
        [XmlIgnore] public string Target { get { return Output=="Pad:Same" ? Trigger : Output; } }
        public string InputDevice = "";
        public string Trigger = "XButton1";
        public string Output = "Left";
        public bool ToggleMode = false;
        public bool MapMode;
        [XmlIgnore] public bool SameKey { get { return InputDevice=="Keyboard" && Trigger==Output; } }
        public int IntervalMs = 50;
        public int PressMs = 16;
        public int Limit = 0;
        public bool SuppressTrigger = true;
        public bool AlwaysOnTop = false;
    }

    public static class Native {
        public const ulong Marker = 0x5342434C;
        public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] public struct Point { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] public struct MouseHookData {
            public Point pt; public uint mouseData, flags, time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Sequential)] public struct KeyboardHookData {
            public uint vkCode, scanCode, flags, time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Sequential)] public struct MouseInput {
            public int dx, dy; public uint mouseData, flags, time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Sequential)] public struct KeyboardInput {
            public ushort vk,scan; public uint flags,time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Explicit)] public struct InputUnion {
            [FieldOffset(0)] public MouseInput mouse;
            [FieldOffset(0)] public KeyboardInput keyboard;
        }
        [StructLayout(LayoutKind.Sequential)] public struct Input { public uint type; public InputUnion data; }
        [DllImport("user32.dll", SetLastError=true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet=CharSet.Auto)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint MapVirtualKeyW(uint code,uint type);
        [DllImport("user32.dll", SetLastError=true)] public static extern uint SendInput(uint count, Input[] input, int size);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("wtsapi32.dll")] public static extern bool WTSRegisterSessionNotification(IntPtr window, uint flags);
        [DllImport("wtsapi32.dll")] public static extern bool WTSUnRegisterSessionNotification(IntPtr window);

        internal static Input BuildInput(string output,bool down) {
            Input item=new Input();
            if(KeyboardKeys.Supports(output)) {
                ushort vk=KeyboardKeys.Code(output);
                item.type=1;
                item.data.keyboard.vk=vk;
                item.data.keyboard.scan=(ushort)(MapVirtualKeyW(vk,0)&0xFF);
                item.data.keyboard.flags=(down?0u:2u) | (KeyboardKeys.Extended(vk)?1u:0u);
                item.data.keyboard.extra=new UIntPtr(Marker);
            } else {
                switch(output) {
                    case "Left": item.data.mouse.flags=down?2u:4u; break;
                    case "Right": item.data.mouse.flags=down?8u:16u; break;
                    case "Middle": item.data.mouse.flags=down?32u:64u; break;
                    default: throw new ArgumentException(L.InvalidOutput);
                }
                item.data.mouse.extra=new UIntPtr(Marker);
            }
            return item;
        }
        public static void Emit(string output,bool down) {
            Input item=BuildInput(output,down);
            if (SendInput(1, new Input[] { item }, Marshal.SizeOf(typeof(Input))) != 1)
                throw new Win32Exception(Marshal.GetLastWin32Error(), L.ClickError);
        }
        public static string MouseKey(int message, uint mouseData, out bool down) {
            down = message == 0x201 || message == 0x204 || message == 0x207 || message == 0x20B;
            switch (message) {
                case 0x201: case 0x202: return "LButton";
                case 0x204: case 0x205: return "RButton";
                case 0x207: case 0x208: return "MButton";
                case 0x20B: case 0x20C: return (mouseData >> 16) == 1 ? "XButton1" : "XButton2";
                default: return null;
            }
        }
        public static string KeyboardKey(uint vk) { return "VK:" + vk; }
    }

    // One background worker serializes all down/up pairs, including rapid stop/restart.
    // A quick mapped tap still needs both edges, even if released before the worker wakes.
    public sealed class ClickEngine : IDisposable {
        sealed class Run {
            public readonly ManualResetEvent Cancel = new ManualResetEvent(false);
            public Settings Config; public long Count;
        }
        readonly object gate = new object();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Action<string, bool> emit;
        readonly Thread worker;
        readonly System.Collections.Generic.Queue<Run> pending=new System.Collections.Generic.Queue<Run>();
        Run current, latest;
        bool disposed;
        long total;
        string error;
        public ClickEngine(Action<string, bool> emitter) {
            emit = emitter; worker = new Thread(Work); worker.IsBackground = true; worker.Name = "Desktop output worker"; worker.Start();
        }
        public bool Running { get { lock (gate) return current != null; } }
        public long Count { get { lock (gate) return latest == null ? 0 : Interlocked.Read(ref latest.Count); } }
        public long Total { get { return Interlocked.Read(ref total); } }
        public string Error { get { lock (gate) return error; } }
        public void Start(Settings config) {
            lock (gate) {
                if (disposed) return;
                ReleaseLocked(); error = null;
                latest = current = new Run { Config = config.Copy() };
                pending.Enqueue(current);
                wake.Set();
            }
        }
        public void Release() { lock(gate) ReleaseLocked(); }
        void ReleaseLocked() {
            if(current==null) return;
            current.Cancel.Set();
            current=null;
        }
        public void Stop() { lock(gate) CancelLocked(); }
        void CancelLocked() {
            ReleaseLocked();
            while(pending.Count>0) pending.Dequeue().Cancel.Dispose();
        }
        void Work() {
            while (true) {
                Run run;
                lock(gate) {
                    if(disposed) return;
                    run=pending.Count==0 ? null : pending.Dequeue();
                }
                if(run==null) { wake.WaitOne(); continue; }
                try {
                    if(run.Config.MapMode) {
                        emit(run.Config.Output,true);
                        try {
                            Interlocked.Increment(ref run.Count); Interlocked.Increment(ref total);
                            run.Cancel.WaitOne();
                        } finally { emit(run.Config.Output,false); }
                    } else while (!run.Cancel.WaitOne(0)) {
                        Stopwatch cadence = Stopwatch.StartNew();
                        bool down = false;
                        try {
                            emit(run.Config.Output, true); down = true;
                            run.Cancel.WaitOne(run.Config.PressMs);
                        } finally { if (down) emit(run.Config.Output, false); }
                        Interlocked.Increment(ref run.Count); Interlocked.Increment(ref total);
                        if (run.Config.Limit > 0 && Interlocked.Read(ref run.Count) >= run.Config.Limit) break;
                        int remaining = Math.Max(0, run.Config.IntervalMs - (int)cadence.ElapsedMilliseconds);
                        if (run.Cancel.WaitOne(remaining)) break;
                    }
                } catch (Exception ex) {
                    lock (gate) { if (ReferenceEquals(latest, run)) error = ex.Message; }
                } finally {
                    lock (gate) { if (ReferenceEquals(current, run)) current = null; }
                    run.Cancel.Dispose();
                }
            }
        }
        public void Dispose() {
            lock (gate) { if (disposed) return; disposed = true; CancelLocked(); wake.Set(); }
            if (worker.Join(1000)) wake.Dispose();
        }
    }

    // Trigger state is kept separately from synthetic output. Keyboard auto-repeat
    // cannot toggle repeatedly; count-limited hold runs require a fresh press.
    public sealed class TriggerController {
        readonly ClickEngine engine;
        readonly object gate = new object();
        bool enabled,held;
        Settings config;
        public bool Enabled { get { lock(gate) return enabled; } }
        public bool Held { get { lock(gate) return held; } }
        public Settings Config { get { lock(gate) return config; } }
        public TriggerController(ClickEngine e) { engine=e; config=new Settings(); }
        public void Arm(Settings s) { lock(gate) { engine.Stop(); config=s; held=false; enabled=true; } }
        public void Disarm() { lock(gate) { enabled=false; held=false; engine.Stop(); } }
        public bool Process(string key, bool down) {
            lock(gate) {
            if (!enabled || key != config.Trigger) return false;
            if (down) {
                if (!held) {
                    held=true;
                    if (config.ToggleMode && engine.Running) engine.Stop(); else engine.Start(config);
                }
            } else {
                held=false;
                if (!config.ToggleMode) engine.Release();
            }
            return config.SuppressTrigger || config.SameKey;
            }
        }
    }

    sealed class Choice {
        public string Key, Label;
        public Choice(string key, string label) { Key=key; Label=label; }
        public override string ToString() { return Label; }
    }

    sealed class TestSurface : Control {
        public long ClickCount;
        public string LastButton = "";
        internal void CountOutput(string id) {
            if(LastButton!=id) { ClickCount=0; LastButton=id; }
            ClickCount++;
            Invalidate();
        }
        public TestSurface() { DoubleBuffered=true; BackColor=Color.White; Cursor=Cursors.Cross; TabStop=false; }
        protected override void WndProc(ref Message m) {
            int id=m.Msg;
            if (id==0x201 || id==0x203 || id==0x204 || id==0x206 || id==0x207 || id==0x209) {
                CountOutput((id==0x201 || id==0x203) ? "Left" : (id==0x204 || id==0x206) ? "Right" : "Middle");
            }
            base.WndProc(ref m);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            Ui.Round(e.Graphics,ClientRectangle,Ui.U(6),Ui.Soft,Color.Empty);
            bool keyboard=KeyboardKeys.Supports(LastButton);
            Ui.Symbol(e.Graphics,keyboard?"keyboard":"mouse",Ui.U(18),Height/2,Ui.Muted,17);
            string text=keyboard?KeyboardKeys.Label(LastButton):LastButton.Length==0?L.Test:LastButton=="Left"?L.ClickLeft:LastButton=="Right"?L.ClickRight:L.ClickMiddle;
            Ui.Text(e.Graphics,text,Ui.Small,Ui.Muted,Ui.R(33,0,65,38));
            Ui.Text(e.Graphics,ClickCount.ToString("N0")+(keyboard && !L.Chinese ? (ClickCount==1?" press":" presses") : !L.Chinese&&ClickCount==1?" click":L.Clicks),Ui.Bold,Ui.Ink,Ui.R(95,0,94,38),true);
        }
    }

    static class SelfTest {
        static void Check(bool condition,string name) { if(!condition) throw new Exception(name); }
        static bool Until(Func<bool> condition,int milliseconds) {
            Stopwatch watch=Stopwatch.StartNew(); while(watch.ElapsedMilliseconds<milliseconds) { if(condition()) return true; Thread.Sleep(2); } return condition();
        }
        public static void Run(string report) {
            try {
                Check(L.Resolve("",new System.Globalization.CultureInfo("zh-CN"))&&
                    !L.Resolve("",new System.Globalization.CultureInfo("en-US"))&&
                    L.Resolve("zh-CN",new System.Globalization.CultureInfo("en-US"))&&
                    !L.Resolve("en",new System.Globalization.CultureInfo("zh-CN")),"locale defaults and overrides");
                int downs=0,ups=0;
                using(ClickEngine e=new ClickEngine(delegate(string output,bool down) { if(down) Interlocked.Increment(ref downs); else Interlocked.Increment(ref ups); })) {
                    TriggerController t=new TriggerController(e);
                    Settings s=new Settings { IntervalMs=20,PressMs=5 };
                    t.Arm(s); Check(t.Process("XButton1",true),"trigger should be suppressed");
                    Check(Until(delegate { return e.Count>=3; },1000),"hold should produce repeated clicks");
                    t.Process("XButton1",false);
                    Check(Until(delegate { return Volatile.Read(ref downs)==Volatile.Read(ref ups); },500),"release must pair all mouse downs");
                    long stopped=e.Count; Thread.Sleep(70); Check(e.Count==stopped && !e.Running,"release must stop repetition");
                    s=new Settings { IntervalMs=20,PressMs=5,Limit=3 };
                    t.Arm(s); t.Process("XButton1",true);
                    Check(Until(delegate { return !e.Running && e.Count==3; },1000),"finite hold run must stop at exact limit");
                    t.Process("XButton1",true); Thread.Sleep(60); Check(e.Count==3 && !e.Running,"held key repeats must not restart finite run");
                    t.Process("XButton1",false); t.Process("XButton1",true);
                    Check(Until(delegate { return !e.Running && e.Count==3; },1000),"fresh press must start another finite run");
                    s=new Settings { Trigger="VK:118",ToggleMode=true,IntervalMs=20,PressMs=5 };
                    t.Arm(s); t.Process("VK:118",true); t.Process("VK:118",false);
                    Check(Until(delegate { return e.Count>=2; },1000),"toggle must keep running after release");
                    t.Process("VK:118",true); t.Process("VK:118",false); Thread.Sleep(60); Check(!e.Running,"second toggle must stop");
                    s=new Settings { IntervalMs=50,PressMs=35 };
                    t.Arm(s); t.Process("XButton1",true);
                    Check(Until(delegate { return Volatile.Read(ref downs)>Volatile.Read(ref ups); },500),"press duration must hold down");
                    t.Disarm(); Check(Until(delegate { return Volatile.Read(ref downs)==Volatile.Read(ref ups); },500),"pause must release in-flight press");
                    long old=e.Total; t.Process("XButton1",true); Thread.Sleep(60); Check(e.Total==old,"disabled trigger must not emit clicks");
                    for(int i=0;i<100;i++) { t.Arm(s); t.Process("XButton1",true); t.Disarm(); }
                    Check(Until(delegate { return Volatile.Read(ref downs)==Volatile.Read(ref ups); },1000),"rapid restart must not leave a mouse button held");
                }
                using(MemoryStream memory=new MemoryStream()) {
                    Settings expected=new Settings { Trigger="XButton2",IntervalMs=33,PressMs=10,Limit=7,ToggleMode=true };
                    XmlSerializer serializer=new XmlSerializer(typeof(Settings)); serializer.Serialize(memory,expected); memory.Position=0;
                    Settings actual=(Settings)serializer.Deserialize(memory); Check(actual.Trigger==expected.Trigger && actual.Limit==7 && actual.IntervalMs==33 && actual.ToggleMode,"configuration round trip");
                }
                Check(Marshal.SizeOf(typeof(Native.Input))==40,"64-bit SendInput structure layout");
                bool downFlag; Check(Native.MouseKey(0x20B,0x00010000,out downFlag)=="XButton1" && downFlag,"mouse side button decoding");
                Check(Native.MouseKey(0x20C,0x00020000,out downFlag)=="XButton2" && !downFlag,"mouse side button release decoding");
                KeyboardChecks.Run();
                GamepadChecks.UnitTests();
                File.WriteAllText(report,"PASS: locale defaults and overrides, hold, release, finite count, fresh press, toggle, pause, rapid restart, configuration, native input layout, keyboard output, remap press/release and fast taps, shared keys, controller slot discovery, neutral verification, merge route planning, RT toggle and forwarding.\r\n");
            } catch(Exception ex) { File.WriteAllText(report,"FAIL: "+ex+"\r\n"); Environment.ExitCode=1; }
        }
    }

    static class Program {
        internal static Stream IconData() {
            return typeof(Program).Assembly.GetManifestResourceStream("ClickRelay.Mark.ico");
        }
        public static Icon MakeIcon(int size) {
            using(Stream s=IconData())return new Icon(s,size,size);
        }
        [STAThread] static void Main(string[] args) {
            L.Initialize();
            if(args.Length==2 && args[0]=="--self-test") { SelfTest.Run(args[1]); return; }
            if(args.Length==2 && args[0]=="--gamepad-test") { GamepadChecks.Integration(args[1]); return; }
            if(args.Length==2 && args[0]=="--diagnose-gamepads") { GamepadChecks.Diagnose(args[1]); return; }
            if(args.Length==2 && args[0]=="--write-icon") { using(Stream s=IconData()) using(FileStream f=File.Create(args[1])) s.CopyTo(f); return; }
            Native.SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==2 && args[0]=="--ui-check") { MainForm.CheckLayout(args[1]); return; }
            bool first;
            using(Mutex mutex=new Mutex(true,"Local\\MouseSideButtonClicker.v2",out first)) {
                if(!first) {
                    IntPtr existing=Native.FindWindow(null,MainForm.WindowTitle);
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"ClickRelay  v0.3.5");
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"ClickRelay  v0.3.4");
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"ClickRelay  v0.3.3");
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"ClickRelay  v0.3.2");
                    // Also find locally tested builds that predate this release.
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"ClickRelay  v0.4.2");
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"ClickRelay  v0.4.1");
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"ClickRelay  v0.4");
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"ClickRelay  v0.3.1");
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"ClickRelay  v0.3");
                    if(existing==IntPtr.Zero) existing=Native.FindWindow(null,"多设备连点器");
                    if(existing!=IntPtr.Zero) { Native.ShowWindow(existing,9); Native.SetForegroundWindow(existing); }
                    return;
                }
                try { Application.Run(new MainForm()); }
                catch(Exception ex) { MessageBox.Show(ex.Message,L.StartupError,MessageBoxButtons.OK,MessageBoxIcon.Error); Environment.ExitCode=1; }
            }
        }
    }
}
