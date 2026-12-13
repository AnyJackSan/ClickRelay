// SPDX-License-Identifier: MIT
// XInput source + ViGEm virtual Xbox 360 output. Setup is initiated by the GUI only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace ClickRelay {
    [StructLayout(LayoutKind.Sequential)]
    public struct PadReport {
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LX, LY, RX, RY;
        public bool Same(PadReport p) {
            return Buttons==p.Buttons && LeftTrigger==p.LeftTrigger && RightTrigger==p.RightTrigger
                && LX==p.LX && LY==p.LY && RX==p.RX && RY==p.RY;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct PadState { public uint Packet; public PadReport Report; }

    public static class Gamepads {
        [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")] static extern uint GetState(uint index,out PadState state);
        public static readonly string[] Keys={"A","B","X","Y","LB","RB","LT","RT","Back","Start","LS","RS","Up","Down","Left","Right"};
        static readonly ushort[] Masks={0x1000,0x2000,0x4000,0x8000,0x0100,0x0200,0,0,0x0020,0x0010,0x0040,0x0080,0x0001,0x0002,0x0004,0x0008};
        public static bool Read(int index,out PadReport report) {
            PadState state; report=new PadReport();
            try { if(index>=0 && index<4 && GetState((uint)index,out state)==0) { report=state.Report; return true; } }
            catch(DllNotFoundException) { } catch(EntryPointNotFoundException) { }
            return false;
        }
        public static bool IsSource(string device) { return device!=null && device.StartsWith("XInput:"); }
        public static int SourceIndex(string device) {
            int value; return IsSource(device) && int.TryParse(device.Substring(7),out value) && value>=0 && value<4 ? value : -1;
        }
        public static bool ValidKey(string key) { return key!=null && key.StartsWith("Pad:") && Array.IndexOf(Keys,key.Substring(4))>=0; }
        public static bool IsOutput(string output) { return output!=null && output.StartsWith("Pad:"); }
        public static string KeyLabel(string key) {
            string value=key.StartsWith("Pad:") ? key.Substring(4) : key;
            switch(value) {
                case "LB": return L.LB;
                case "RB": return L.RB;
                case "LT": return L.LT;
                case "RT": return L.RT;
                case "LS": return L.LS;
                case "RS": return L.RS;
                case "Up": return L.Up;
                case "Down": return L.Down;
                case "Left": return L.Left;
                case "Right": return L.Right;
                case "Back": return "Back / View / Select";
                case "Start": return "Start / Menu";
                default: return value;
            }
        }
        public static bool Pressed(PadReport report,string key) {
            if(!ValidKey(key)) return false;
            string name=key.Substring(4);
            if(name=="LT") return report.LeftTrigger>30;
            if(name=="RT") return report.RightTrigger>30;
            return (report.Buttons & Masks[Array.IndexOf(Keys,name)])!=0;
        }
        public static void Set(ref PadReport report,string key,bool down) {
            if(!ValidKey(key)) return;
            string name=key.Substring(4);
            if(name=="LT") { report.LeftTrigger=down ? (byte)255 : (byte)0; return; }
            if(name=="RT") { report.RightTrigger=down ? (byte)255 : (byte)0; return; }
            ushort mask=Masks[Array.IndexOf(Keys,name)];
            if(down) report.Buttons|=mask; else report.Buttons=(ushort)(report.Buttons & ~mask);
        }
        public static string FirstNewPress(PadReport before,PadReport after) {
            foreach(string key in Keys) if(Pressed(after,"Pad:"+key) && !Pressed(before,"Pad:"+key)) return "Pad:"+key;
            return null;
        }
        public static string PressedLabels(PadReport report) {
            List<string> values=new List<string>();
            foreach(string key in Keys) if(Pressed(report,"Pad:"+key)) values.Add(key);
            return values.Count==0 ? L.NoInput : string.Join(" + ",values.ToArray());
        }
    }

    public sealed class VirtualPad : IDisposable {
        const uint Success=0x20000000;
        IntPtr client,pad;
        public int UserIndex { get; private set; }
        [DllImport("ViGEmClient.dll",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vigem_alloc();
        [DllImport("ViGEmClient.dll",CallingConvention=CallingConvention.Cdecl)] static extern void vigem_free(IntPtr client);
        [DllImport("ViGEmClient.dll",CallingConvention=CallingConvention.Cdecl)] static extern uint vigem_connect(IntPtr client);
        [DllImport("ViGEmClient.dll",CallingConvention=CallingConvention.Cdecl)] static extern void vigem_disconnect(IntPtr client);
        [DllImport("ViGEmClient.dll",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vigem_target_x360_alloc();
        [DllImport("ViGEmClient.dll",CallingConvention=CallingConvention.Cdecl)] static extern uint vigem_target_add(IntPtr client,IntPtr pad);
        [DllImport("ViGEmClient.dll",CallingConvention=CallingConvention.Cdecl)] static extern uint vigem_target_remove(IntPtr client,IntPtr pad);
        [DllImport("ViGEmClient.dll",CallingConvention=CallingConvention.Cdecl)] static extern void vigem_target_free(IntPtr pad);
        [DllImport("ViGEmClient.dll",CallingConvention=CallingConvention.Cdecl)] static extern uint vigem_target_x360_update(IntPtr client,IntPtr pad,PadReport report);
        static void Check(uint code,string action) {
            if(code==Success) return;
            string detail=code==0xE0000001 ? L.NoDriver : code==0xE0000002 ? L.SlotsFull : L.ErrorCode+code.ToString("X8");
            throw new InvalidOperationException(action+L.Failure+detail);
        }
        internal static void CheckConnection(uint code) {
            if(code==0xE0000001)throw new MissingBusException();
            Check(code,L.ConnectDriver);
        }
        internal static bool BusReady() {
            IntPtr probe=vigem_alloc();
            if(probe==IntPtr.Zero)throw new InvalidOperationException(L.AllocationError);
            bool connected=false;
            try {
                uint code=vigem_connect(probe);
                if(code==0xE0000001)return false;
                Check(code,L.ConnectDriver);
                connected=true;
                return true;
            } finally {
                if(connected)vigem_disconnect(probe);
                vigem_free(probe);
            }
        }
        internal delegate bool ReadSlot(int index,out PadReport report);

        // The bus can report player 1 even when XInput put this target in slot 2.
        // Identify our output by its response, never by a free or centered slot alone.
        internal static int Identify(int occupied,Action<PadReport> send,ReadSlot read,Action<int> wait) {
            int found=-1;
            PadReport sample;
            for(int n=0;n<100 && found<0;n++) {
                // Tiny stick-only changes also wake buses that coalesce the first zero.
                PadReport marker=new PadReport { LX=(short)(1+(n/8)%2), RY=-2 };
                if(n%8==0) send(marker);
                wait(5);
                for(int i=0;i<4;i++) {
                    if((occupied & (1<<i))!=0 || !read(i,out sample) || !sample.Same(marker)) continue;
                    if(found>=0) throw new InvalidOperationException(L.SlotConflict);
                    found=i;
                }
            }
            if(found<0) throw new InvalidOperationException(L.UnverifiedSlot);

            PadReport neutral=new PadReport(),readback=new PadReport();
            int good=0;
            for(int n=0;n<100;n++) {
                send(neutral);
                wait(5);
                if(!read(found,out readback)) { good=0; continue; }
                good=readback.Same(neutral) ? good+1 : 0;
                if(good==3) return found;
            }
            throw new InvalidOperationException(L.NeutralError+(found+1)+L.Axes+readback.LX+","+readback.LY+","+readback.RX+","+readback.RY+L.Buttons+readback.Buttons+L.Triggers+readback.LeftTrigger+","+readback.RightTrigger);
        }
        public VirtualPad() {
            UserIndex=-1;
            try {
                try { client=vigem_alloc(); }
                catch(DllNotFoundException) { throw new InvalidOperationException(L.MissingClient); }
                if(client==IntPtr.Zero) throw new InvalidOperationException(L.AllocationError);
                CheckConnection(vigem_connect(client));
                pad=vigem_target_x360_alloc(); if(pad==IntPtr.Zero) throw new InvalidOperationException(L.CreationError);
                int occupied=0;
                for(int i=0;i<4;i++) {
                    PadReport ignored;
                    if(Gamepads.Read(i,out ignored)) occupied|=1<<i;
                }
                if(occupied==15) throw new InvalidOperationException(L.NoSlot);
                Check(vigem_target_add(client,pad),L.CreatePad);
                UserIndex=Identify(occupied,Send,Gamepads.Read,Thread.Sleep);
            } catch { Dispose(); throw; }
        }
        public void Send(PadReport report) { if(pad!=IntPtr.Zero) Check(vigem_target_x360_update(client,pad,report),L.SendInput); }
        public void Dispose() {
            if(pad!=IntPtr.Zero) {
                try { vigem_target_x360_update(client,pad,new PadReport()); } catch { }
                try { vigem_target_remove(client,pad); } catch { }
                vigem_target_free(pad); pad=IntPtr.Zero;
            }
            if(client!=IntPtr.Zero) { vigem_disconnect(client); vigem_free(client); client=IntPtr.Zero; }
            UserIndex=-1;
        }
    }

}
