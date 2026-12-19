// SPDX-License-Identifier: MIT
// Runs outside the HidHide application list, like a game. The parent keeps
// stdin open only for the life of a merged session. EOF also handles a crash.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyFileVersion("0.3.6.0")]

namespace ClickRelay {
    internal static class PhysicalPads {
        const string EnumPath=@"SYSTEM\CurrentControlSet\Enum\";
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node,string id,uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent,uint node,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_IDW(uint node,StringBuilder id,int length,uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_Status(out uint status,out uint problem,uint node,uint flags);

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey { public Guid Id; public uint Pid; }
        [DllImport("cfgmgr32.dll",ExactSpelling=true)]
        static extern int CM_Get_DevNode_PropertyW(uint node,ref PropertyKey key,out uint type,
            out uint value,ref uint size,uint flags);

        // HidHide #223: the software bus can fail independently of the USB pads.
        // Do not generalize this exception to other failure codes or physical devices.
        internal static bool KnownBusConflict(uint problem,uint ntStatus) {
            return problem==10 && ntStatus==0xC0000182u;
        }
        internal static bool BusError() {
            uint node,status,problem;
            int result=CM_Locate_DevNodeW(out node,@"SWD\SYNTHETICGAMEPADENUM\SYNTHETICGAMEPAD0",0);
            if(result==0x0D) return false; // CR_NO_SUCH_DEVNODE: no synthetic bus on this PC
            if(result!=0 || CM_Get_DevNode_Status(out status,out problem,node,0)!=0) return true;
            if(problem==0) return false;
            var key=new PropertyKey {Id=new Guid("4340A6C5-93FA-4706-972C-7B648008A5A7"),Pid=12}; // DEVPKEY_Device_ProblemStatus
            uint type,value,size=4;
            return CM_Get_DevNode_PropertyW(node,ref key,out type,out value,ref size,0)!=0 ||
                type!=0x18 || size!=4 || !KnownBusConflict(problem,value);
        }
        static bool Started(string id) {
            uint node,status,problem;
            return CM_Locate_DevNodeW(out node,id,0)==0 &&
                CM_Get_DevNode_Status(out status,out problem,node,0)==0 &&
                problem==0 && (status & 8)!=0; // DN_STARTED
        }
        static string Parent(string id) {
            uint node,parent;
            var value=new StringBuilder(512);
            if(CM_Locate_DevNodeW(out node,id,0)!=0 || CM_Get_Parent(out parent,node,0)!=0 ||
               CM_Get_Device_IDW(parent,value,value.Capacity,0)!=0) return "";
            return value.ToString().ToUpperInvariant();
        }
        internal static bool IsGamepad(string[] ids) {
            return ids!=null && Array.Exists(ids,x=>x=="HID_DEVICE_SYSTEM_GAME" || x=="HID_DEVICE_UP:0001_U:0005");
        }
        static bool WiredXbox(string id) {
            if(!id.StartsWith(@"USB\VID_")) return false;
            using(var k=Registry.LocalMachine.OpenSubKey(EnumPath+id)) {
                if(k==null) return false;
                string cls=(string)k.GetValue("ClassGUID","");
                if(!cls.Equals("{05f5cfe2-4733-4950-a6bb-07aad01a3a84}",StringComparison.OrdinalIgnoreCase) &&
                   !cls.Equals("{d61ca365-5af4-4486-998b-9db4734c6ca3}",StringComparison.OrdinalIgnoreCase)) return false;
            }
            // ViGEm children also have USB IDs, but are not on a real USB hub.
            for(int i=0;i<10;i++) {
                id=Parent(id);
                if(id.StartsWith(@"USB\ROOT_HUB")) return true;
                if(!id.StartsWith(@"USB\VID_")) break;
            }
            return false;
        }
        internal static List<string> Find(int expected) {
            var pads=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths=new List<string>();
            using(var root=Registry.LocalMachine.OpenSubKey(EnumPath+"HID")) {
                foreach(string hw in root.GetSubKeyNames()) {
                    if(hw.IndexOf("&IG_",StringComparison.OrdinalIgnoreCase)<0) continue;
                    using(var key=root.OpenSubKey(hw)) {
                        if(key==null) continue;
                        foreach(string serial in key.GetSubKeyNames()) {
                            string hid=@"HID\"+hw+@"\"+serial;
                            string parent=Parent(hid);
                            if(!parent.StartsWith(@"USB\VID_")) continue;
                            using(var k=key.OpenSubKey(serial)) {
                                if(k==null || !IsGamepad(k.GetValue("HardwareID") as string[])) continue;
                            }
                            string usb=parent.Contains("&IG_") ? Parent(parent) : parent;
                            if(!WiredXbox(usb)) continue;
                            if(!Started(usb) || !Started(hid) || (parent!=usb && !Started(parent)))
                                throw new InvalidOperationException("DEVICES");
                            if(pads.Add(usb)) paths.Add(usb);
                            paths.Add(hid);
                        }
                    }
                }
            }
            if(expected<1 || expected>2 || pads.Count!=expected) throw new InvalidOperationException("DEVICES");
            return paths;
        }
    }

    // Official HidHide control device. Read/modify/write within one exclusive
    // handle, held only during transitions. Do not replace third-party lists.
    internal sealed class HideControl : IDisposable {
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint mode,uint attributes,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool DeviceIoControl(SafeFileHandle file,uint code,byte[] input,int insize,[Out] byte[] output,int outsize,out int bytes,IntPtr overlapped);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern int QueryDosDevice(string name,StringBuilder target,int size);
        readonly SafeFileHandle file;
        internal const int Apps=2048,Devices=2050,Active=2052,Inverse=2054;
        internal HideControl() {
            file=CreateFile(@"\\.\HidHide",0x80000000,7,IntPtr.Zero,3,0,IntPtr.Zero);
            if(file.IsInvalid) throw new InvalidOperationException("DRIVER");
        }
        internal static string ImagePath() {
            string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ClickRelay.exe");
            var path=new StringBuilder(1024);
            if(!File.Exists(exe) || exe[1]!=':' || QueryDosDevice(exe.Substring(0,2),path,path.Capacity)==0)
                throw new InvalidOperationException("PATH");
            return path.ToString()+exe.Substring(2);
        }
        int Call(int function,byte[] input,byte[] output) {
            int size;
            uint code=(32769u<<16) | (1u<<14) | ((uint)function<<2);
            if(!DeviceIoControl(file,code,input,input==null?0:input.Length,output,output==null?0:output.Length,out size,IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            return size;
        }
        internal bool Flag(int function) {
            var buf=new byte[1];
            if(Call(function,null,buf)!=1) throw new InvalidOperationException("DRIVER");
            return buf[0]!=0;
        }
        internal void Enable(bool on) { Call(Active+1,new byte[]{(byte)(on?1:0)},null); }
        internal List<string> Read(int function) {
            int n=Call(function,null,null);
            if(n<0 || n>1024*1024) throw new InvalidOperationException("DRIVER");
            var bytes=new byte[Math.Max(4,2*n)];
            Call(function,null,bytes);
            return new List<string>(Encoding.Unicode.GetString(bytes).Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries));
        }
        internal void Write(int function,List<string> values) {
            Call(function+1,Encoding.Unicode.GetBytes(String.Join("\0",values.ToArray())+"\0\0"),null);
        }
        public void Dispose(){ file.Dispose(); }
    }

    internal sealed class PadSession {
        readonly List<string> added=new List<string>();
        string app;
        bool enabled,allow;
        internal void Begin(List<string> targets) {
            app=HideControl.ImagePath();
            using(var driver=new HideControl()) {
                var apps=driver.Read(HideControl.Apps);
                var devices=driver.Read(HideControl.Devices);
                bool on=driver.Flag(HideControl.Active);
                // Never reverse an existing policy or turn on someone else's dormant list.
                if(driver.Flag(HideControl.Inverse) || (!on && devices.Count!=0)) throw new InvalidOperationException("POLICY");
                if(!apps.Exists(x=>String.Equals(x,app,StringComparison.OrdinalIgnoreCase))) {
                    if(devices.Count!=0) throw new InvalidOperationException("POLICY");
                    allow=true; apps.Add(app);
                    driver.Write(HideControl.Apps,apps);
                }
                foreach(string id in targets) {
                    if(devices.Exists(x=>String.Equals(x,id,StringComparison.OrdinalIgnoreCase))) continue;
                    added.Add(id); devices.Add(id);
                }
                if(added.Count>0) driver.Write(HideControl.Devices,devices);
                if(!on) { enabled=true; driver.Enable(true); }
                if(!driver.Flag(HideControl.Active)) throw new InvalidOperationException("DRIVER");
            }
        }
        internal void Restore() {
            if(!allow && !enabled && added.Count==0) return;
            for(int retry=0;;retry++) {
                try {
                    using(var driver=new HideControl()) {
                        var devices=driver.Read(HideControl.Devices);
                        if(devices.RemoveAll(x=>added.Contains(x))!=0) driver.Write(HideControl.Devices,devices);
                        if(enabled && devices.Count==0) driver.Enable(false);
                        if(allow) {
                            var apps=driver.Read(HideControl.Apps);
                            if(apps.RemoveAll(x=>String.Equals(x,app,StringComparison.OrdinalIgnoreCase))>0)
                                driver.Write(HideControl.Apps,apps);
                        }
                    }
                    return;
                } catch {
                    if(retry>=40) throw;
                    Thread.Sleep(100);
                }
            }
        }
    }

    internal static class PadGuard {
        [StructLayout(LayoutKind.Sequential)]
        struct State { public uint Packet,ButtonsAndTriggers,Left,Right; }
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index,out State state);
        static int Visible() {
            int mask=0;
            for(uint i=0;i<4;i++){State s;if(XInputGetState(i,out s)==0)mask|=1<<(int)i;}
            return mask;
        }
        static int Main(string[] args) {
            var session=new PadSession();
            try {
                if(args.Length!=1 || !Console.IsInputRedirected || !Console.IsOutputRedirected) return 2;
                if(PhysicalPads.BusError()) throw new InvalidOperationException("BUS");
                int count=int.Parse(args[0]);
                var targets=PhysicalPads.Find(count);
                if(Console.ReadLine()!="BEGIN") return 2;
                session.Begin(targets);
                if(Visible()!=0) throw new InvalidOperationException("VISIBLE");
                Console.WriteLine("READY");
                while(Console.ReadLine()=="CHECK") {
                    int mask=Visible();
                    for(int i=0;i<30 && (mask==0 || (count==2 && (mask & (mask-1))==0));i++) {
                        Thread.Sleep(15); mask=Visible();
                    }
                    Console.WriteLine(mask);
                }
                return 0;
            } catch(InvalidOperationException ex) { Console.WriteLine(ex.Message); return 1; }
              catch(Exception) { Console.WriteLine("DRIVER"); return 1; }
            finally {
                try { session.Restore(); }
                catch { Environment.Exit(3); }
            }
        }
    }
}
