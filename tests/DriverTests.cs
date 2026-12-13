// SPDX-License-Identifier: MIT
using System;
using System.ComponentModel;
using System.IO;
using System.Threading;

namespace ClickRelay {
    // The test executable never launches an installer or requires administrator rights.
    internal sealed class FakeSetup : DriverSetup {
        internal bool Online,Present,Reject,Slow;
        internal int Calls,Exit,Polls;
        internal Action DuringInstall;
        protected override bool Registered() { return Present; }
        protected override bool Available() {
            return Online && (!Slow || ++Polls>1);
        }
        protected override int Install(CancellationToken token) {
            Calls++;
            if(Reject)throw new Win32Exception(1223);
            if(DuringInstall!=null)DuringInstall();
            Online=true;
            return Exit;
        }
        internal SetupResult Run(){return Ensure(CancellationToken.None);}
    }

    internal static class DriverTests {
        static void Expect(bool ok,string description) {
            if(!ok)throw new Exception(description);
            Console.WriteLine("PASS: "+description);
        }
        static void VerifyDownload() {
            string path=Path.Combine(Path.GetTempPath(),"ClickRelay-test-"+Guid.NewGuid().ToString("N")+".exe");
            try {
                DriverSetup.Download(path,CancellationToken.None);
                using(var locked=DriverSetup.VerifiedFile(path)) {
                    Expect(locked.Length==6278576,"official HTTPS download, pinned SHA-256 and Windows Authenticode");
                    bool denied=false;
                    try { using(File.OpenWrite(path)){} }
                    catch(IOException){denied=true;}
                    Expect(denied,"verified file is locked against writes");
                }
                using(var f=File.OpenWrite(path)){f.Position=1024;f.WriteByte(123);}
                bool rejected=false;
                try {using(DriverSetup.VerifiedFile(path)){}}
                catch(InvalidDataException){rejected=true;}
                Expect(rejected,"altered installer rejected before elevation");
            } finally { File.Delete(path); }
        }
        public static int Main(string[] args) {
            try {
                VirtualPad.CheckConnection(0x20000000);
                bool missing=false,other=false;
                try {VirtualPad.CheckConnection(0xE0000001);}catch(MissingBusException){missing=true;}
                try {VirtualPad.CheckConnection(0xE0000009);}catch(InvalidOperationException ex){other=!(ex is MissingBusException);}
                Expect(missing&&other,"only BUS_NOT_FOUND initiates setup; access failure does not");
                var existing=new FakeSetup {Online=true};
                Expect(existing.Run()==SetupResult.Ready&&existing.Calls==0,"healthy driver: no installation");
                var disabled=new FakeSetup {Present=true};
                Expect(disabled.Run()==SetupResult.Unavailable&&disabled.Calls==0,"registered but unavailable: do not reinstall");
                var clean=new FakeSetup {Slow=true};
                Expect(clean.Run()==SetupResult.Ready&&clean.Calls==1&&clean.Polls==2,"one simulated install and wait for bus readiness");
                Expect(clean.Run()==SetupResult.Ready&&clean.Calls==1,"re-enable is idempotent");
                Expect(new FakeSetup {Reject=true}.Run()==SetupResult.Cancelled,"UAC declined");
                Expect(new FakeSetup {Exit=1602}.Run()==SetupResult.Cancelled,"installer canceled");
                Expect(new FakeSetup {Exit=3010}.Run()==SetupResult.Restart,"pending restart does not auto-enable");
                bool failed=false;
                try {new FakeSetup {Exit=1603}.Run();}catch(InvalidOperationException ex){failed=ex.Message.Contains("1603");}
                Expect(failed,"installation failure includes exit code");
                using(var stop=new CancellationTokenSource()){
                    var cancel=new FakeSetup {DuringInstall=stop.Cancel};
                    bool stopped=false;
                    try {cancel.Ensure(stop.Token);}catch(OperationCanceledException){stopped=true;}
                    Expect(stopped&&cancel.Calls==1,"stop while installing prevents automatic enable");
                }
                var options=DriverSetup.Options(Path.Combine(Path.GetTempPath(),"example.exe"));
                Expect(options.Verb=="runas"&&options.UseShellExecute&&options.Arguments=="/exenoui /qn /norestart",
                    "Windows elevation and no restart");
                if(Array.IndexOf(args,"--probe")>=0)
                    Expect(VirtualPad.BusReady(),"live ViGEmBus connection, no installer and no target created");
                if(Array.IndexOf(args,"--online")>=0)VerifyDownload();
                return 0;
            } catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
        }
    }
}
