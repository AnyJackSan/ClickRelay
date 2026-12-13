// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.IO;

namespace ClickRelay {
    // The helper deliberately has the SAME view of the devices as a new game.
    // The helper owns the temporary HidHide changes; closing stdin releases them.
    sealed class PadMerge {
        Process guard;
        internal int Count { get; private set; }
        internal bool Running { get { return guard!=null && !guard.HasExited; } }
        internal static int Bits(int mask) {
            int count=0;
            for(int i=0;i<4;i++) if((mask & (1<<i))!=0) count++;
            return count;
        }
        string Ask(string command) {
            if(Running) {
                try {
                    guard.StandardInput.WriteLine(command);
                    guard.StandardInput.Flush();
                } catch(IOException) { } // The helper may already have written an error.
            }
            var read=guard.StandardOutput.ReadLineAsync();
            if(!read.Wait(4000) || read.Result==null) throw new InvalidOperationException(L.MergeFailed);
            return read.Result;
        }
        internal void Start(int count) {
            Count=count;
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ClickRelay.PadGuard.exe");
            if(!File.Exists(path) || !String.Equals(Process.GetCurrentProcess().MainModule.FileName,
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ClickRelay.exe"),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(L.GuardMissing);
            guard=Process.Start(new ProcessStartInfo(path,count.ToString()) {
                UseShellExecute=false, CreateNoWindow=true,
                RedirectStandardInput=true, RedirectStandardOutput=true
            });
            switch(Ask("BEGIN")) {
                case "READY": return;
                case "BUS": throw new InvalidOperationException(L.BusError);
                case "POLICY": throw new InvalidOperationException(L.HidePolicy);
                case "DEVICES": throw new InvalidOperationException(L.MergeDevices);
                case "DRIVER": throw new InvalidOperationException(L.HideDriver);
                default: throw new InvalidOperationException(L.MergeFailed);
            }
        }
        internal void Verify() {
            int mask;
            if(!int.TryParse(Ask("CHECK"),out mask) || mask<0 || mask>15 || Bits(mask)!=Count)
                throw new InvalidOperationException(L.MergeFailed);
        }
        internal bool Close() {
            if(guard==null) return true;
            try {
                try { guard.StandardInput.Close(); } catch(IOException) { }
                if(!guard.WaitForExit(6000)) return false;
                return guard.ExitCode==0 || guard.ExitCode==1;
            } catch(Exception) { return false; }
            finally { guard.Dispose(); guard=null; }
        }
    }
}
