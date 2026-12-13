// SPDX-License-Identifier: MIT
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32;

namespace ClickRelay {
    // Only vigem_connect can report a missing bus. Slot, DLL and access
    // errors must never launch a machine-wide installer.
    internal sealed class MissingBusException : InvalidOperationException {
        internal MissingBusException() : base(L.NoDriver) {}
    }

    internal enum SetupStage { Checking, Downloading, Verifying, Installing, Waiting }
    internal enum SetupResult { Ready, Restart, Cancelled, Unavailable }

    internal class DriverSetup {
        const string FileName="ViGEmBus_1.22.0_x64_x86_arm64.exe";
        const string Source="https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/"+FileName;
        const string PinnedHash="89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A";
        const int Bytes=6278576;
        internal volatile SetupStage Stage;

        protected virtual bool Registered() {
            using(RegistryKey key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\ViGEmBus"))
                return key!=null;
        }
        protected virtual bool Available() { return VirtualPad.BusReady(); }

        internal SetupResult Ensure(CancellationToken stop) {
            stop.ThrowIfCancellationRequested();
            if(Available())return SetupResult.Ready;
            // A stopped/disabled driver or a pending reboot is not a fresh install.
            if(Registered())return SetupResult.Unavailable;
            int result;
            try { result=Install(stop); }
            catch(Win32Exception ex) {
                if(ex.NativeErrorCode==1223)return SetupResult.Cancelled;
                throw;
            }
            stop.ThrowIfCancellationRequested();
            switch(result) {
                case 1223: case 1602:return SetupResult.Cancelled;
                case 1641: case 3010:return SetupResult.Restart;
                case 0: case 1638:break; // verify even when Windows reports success
                default:throw new InvalidOperationException(L.SetupFailed+result);
            }
            Stage=SetupStage.Waiting;
            for(int n=0;n<24;n++) {
                stop.ThrowIfCancellationRequested();
                if(Available())return SetupResult.Ready;
                stop.WaitHandle.WaitOne(500);
            }
            return SetupResult.Unavailable;
        }

        protected virtual int Install(CancellationToken stop) {
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ClickRelay","Setup-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,FileName);
            try {
                Stage=SetupStage.Downloading;
                Download(path,stop);
                Stage=SetupStage.Verifying;
                using(FileStream locked=VerifiedFile(path)) {
                    stop.ThrowIfCancellationRequested();
                    if(Registered())return 1638;
                    Stage=SetupStage.Installing;
                    // Keep the verified file locked against writes/deletion during launch.
                    using(Process setup=Process.Start(Options(path))) {
                        if(setup==null)throw new InvalidOperationException(L.SetupUnavailable);
                        setup.WaitForExit();
                        return setup.ExitCode;
                    }
                }
            } finally {
                try { File.Delete(path); Directory.Delete(dir); }
                catch(IOException) {}
                catch(UnauthorizedAccessException) {}
            }
        }

        internal static ProcessStartInfo Options(string path) {
            return new ProcessStartInfo(path,"/exenoui /qn /norestart") {
                UseShellExecute=true, Verb="runas", WorkingDirectory=Path.GetDirectoryName(path)
            };
        }
        internal static void Download(string path,CancellationToken stop) {
            stop.ThrowIfCancellationRequested();
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(Source);
            request.UserAgent="ClickRelay/0.3.3";
            request.Timeout=30000;request.ReadWriteTimeout=30000;
            request.MaximumAutomaticRedirections=5;
            using(stop.Register(request.Abort)) {
                try {
                    using(HttpWebResponse response=(HttpWebResponse)request.GetResponse()) {
                        if(response.StatusCode!=HttpStatusCode.OK||response.ResponseUri.Scheme!="https")
                            throw new InvalidDataException(L.BadDownload);
                        using(Stream src=response.GetResponseStream())
                        using(FileStream dst=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                            byte[] buffer=new byte[65536];
                            int count;
                            while((count=src.Read(buffer,0,buffer.Length))>0) {
                                stop.ThrowIfCancellationRequested();
                                if(dst.Length+count>Bytes)throw new InvalidDataException(L.BadDownload);
                                dst.Write(buffer,0,count);
                            }
                            if(dst.Length!=Bytes)throw new InvalidDataException(L.BadDownload);
                        }
                    }
                } catch(WebException ex) {
                    stop.ThrowIfCancellationRequested();
                    throw new IOException(L.BadDownload+" "+ex.Status,ex);
                }
            }
        }

        internal static FileStream VerifiedFile(string path) {
            var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            try {
                using(SHA256 sha=SHA256.Create()) {
                    string hash=BitConverter.ToString(sha.ComputeHash(locked)).Replace("-","");
                    if(hash!=PinnedHash||!Authenticode.Trusted(path))
                        throw new InvalidDataException(L.BadInstaller);
                }
                return locked;
            } catch { locked.Dispose();throw; }
        }
    }

    internal static class Authenticode {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct FileInfo {
            internal uint Size;
            [MarshalAs(UnmanagedType.LPWStr)] internal string Path;
            internal IntPtr Handle,Subject;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct TrustData {
            internal uint Size;
            internal IntPtr Callback,Client;
            internal uint Ui,Revocation,Choice;
            internal IntPtr File;
            internal uint StateAction;
            internal IntPtr State,Url;
            internal uint Flags,Context;
            internal IntPtr Settings;
        }
        [DllImport("wintrust.dll",ExactSpelling=true)]
        static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref TrustData data);
        internal static bool Trusted(string path) {
            Guid policy=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            var file=new FileInfo {Size=(uint)Marshal.SizeOf(typeof(FileInfo)),Path=path};
            IntPtr info=Marshal.AllocHGlobal((int)file.Size);
            try {
                Marshal.StructureToPtr(file,info,false);
                var data=new TrustData {Size=(uint)Marshal.SizeOf(typeof(TrustData)),Ui=2,Choice=1,File=info};
                return WinVerifyTrust(new IntPtr(-1),ref policy,ref data)==0;
            } finally {
                Marshal.DestroyStructure(info,typeof(FileInfo));
                Marshal.FreeHGlobal(info);
            }
        }
    }
}
