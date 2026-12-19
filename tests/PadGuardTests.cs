// SPDX-License-Identifier: MIT
using System;
namespace ClickRelay {
    internal static class PadGuardTests {
        static void Check(bool test,string label) {
            if(!test) throw new Exception(label);
            Console.WriteLine("PASS: "+label);
        }
        static void Main(string[] args) {
            Check(PhysicalPads.KnownBusConflict(10,0xC0000182),"specific HidHide #223 signature");
            Check(!PhysicalPads.KnownBusConflict(10,0),"missing problem status rejected");
            Check(!PhysicalPads.KnownBusConflict(10,0xC0000001),"other Code 10 rejected");
            Check(!PhysicalPads.KnownBusConflict(22,0xC0000182),"disabled bus rejected");
            Check(!PhysicalPads.KnownBusConflict(43,0xC0000182),"other problem code rejected");
            if(args.Length==0) return;
            int count=int.Parse(args[0]);
            Check(!PhysicalPads.BusError(),"synthetic bus absent, OK or exact known conflict");
            var nodes=PhysicalPads.Find(count);
            Check(nodes.Count>=count*2,"matched started USB and HID nodes for "+count+" physical controllers");
            bool rejected=false;
            try { PhysicalPads.Find(count==1?2:1); }
            catch(InvalidOperationException ex) { rejected=ex.Message=="DEVICES"; }
            Check(rejected,"controller count mismatch still fails closed");
        }
    }
}
