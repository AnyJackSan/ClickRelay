// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace ClickRelay {
    // Exercise the real router and packet builder, but never type into the user's desktop.
    static class KeyboardChecks {
        static void Check(bool good,string message) { if(!good) throw new Exception(message); }
        static void Wait(Func<bool> condition,string message) {
            Stopwatch watch=Stopwatch.StartNew();
            while(!condition()) {
                if(watch.ElapsedMilliseconds>1500) throw new Exception(message);
                Thread.Sleep(2);
            }
        }
        internal static void Run() {
            Check(Marshal.SizeOf(typeof(Native.KeyboardInput))==24,"KEYBDINPUT layout");
            foreach(string id in KeyboardKeys.All) {
                Native.Input down=Native.BuildInput(id,true),up=Native.BuildInput(id,false);
                Check(down.type==1 && up.type==1 && Native.KeyboardKey(down.data.keyboard.vk)==id &&
                    down.data.keyboard.vk==up.data.keyboard.vk && down.data.keyboard.extra.ToUInt64()==Native.Marker &&
                    up.data.keyboard.extra.ToUInt64()==Native.Marker && down.data.keyboard.flags<2 &&
                    up.data.keyboard.flags==down.data.keyboard.flags+2 && KeyboardKeys.Label(id).Length>0,"keyboard packet "+id);
            }
            Check(Native.BuildInput("VK:37",true).data.keyboard.flags==1 &&
                Native.BuildInput("VK:111",false).data.keyboard.flags==3 &&
                Native.BuildInput("VK:65",true).data.keyboard.scan!=0 &&
                Native.BuildInput("VK:65",true).data.keyboard.flags==0,"extended key flags");
            Check(Native.BuildInput("Left",true).type==0 && Native.BuildInput("Middle",false).data.mouse.flags==64,"mouse packet regression");
            foreach(string id in new[]{"VK:119","VK:123","VK:91","VK:16","VK:00","VK:065","VK:-1","VK:255","VK:abc","Pad:A",null}) {
                bool rejected=false;
                try { Profiles.ValidateRule(new Settings{InputDevice="Mouse",Output=id}); }
                catch(ArgumentException) { rejected=true; }
                Check(rejected,"invalid keyboard output accepted: "+id);
                rejected=false;
                try { Native.BuildInput(id,true); }
                catch(ArgumentException) { rejected=true; }
                Check(rejected,"invalid keyboard output became mouse click: "+id);
            }
            int downs=0,ups=0,errors=0;
            Action<string,bool> send=delegate(string id,bool down) {
                Native.Input packet=Native.BuildInput(id,down);
                if(packet.type!=1 || packet.data.keyboard.vk!=70) Interlocked.Increment(ref errors);
                if(down) Interlocked.Increment(ref downs); else Interlocked.Increment(ref ups);
            };
            Profiles profile=new Profiles();
            Settings rule=new Settings { InputDevice="Keyboard",Trigger="VK:70",Output="VK:70",IntervalMs=30,PressMs=8,Limit=3,SuppressTrigger=false };
            profile.Rules.Add(rule);
            using(MultiRouter router=new MultiRouter(send)) {
                router.Arm(profile);
                Check(router.Input("VK:70",true),"self-repeat must block physical F");
                Wait(()=>Volatile.Read(ref ups)==3 && !router.View().Rows[0].Active,"F -> F count");
                router.Input("VK:70",true); Thread.Sleep(60);
                Check(downs==3 && router.Input("VK:70",false),"OS repeated key must not retrigger");
                rule.Trigger="VK:81"; rule.MapMode=true; rule.SuppressTrigger=false;
                router.Arm(profile);
                Check(!router.Input("VK:81",true),"optional passthrough");
                Wait(()=>Volatile.Read(ref downs)==4,"mapping press");
                router.Input("VK:81",true); Thread.Sleep(90);
                Check(ups==3 && downs==4,"mapping should not pulse");
                router.Input("VK:81",false); Wait(()=>Volatile.Read(ref ups)==4,"mapping release");
                for(int i=0;i<20;i++) { router.Input("VK:81",true); router.Input("VK:81",false); }
                Wait(()=>Volatile.Read(ref ups)==24,"rapid taps dropped");
                profile.Rules.Add(new Settings{InputDevice="Mouse",Trigger="XButton1",Output="VK:70",MapMode=true});
                router.Arm(profile);
                router.Input("XButton1",true); router.Input("VK:81",true);
                Wait(()=>router.View().Rows[0].Count==1 && router.View().Rows[1].Count==1,"shared key not held");
                router.Input("XButton1",false); Thread.Sleep(25);
                Check(downs==25 && ups==24,"shared key released too soon");
                router.Pause();
                Wait(()=>Volatile.Read(ref ups)==25,"pause must release shared key");
                profile.Rules[1].MapMode=false; profile.Rules[1].ToggleMode=true; profile.Rules[1].Limit=2;
                router.Arm(profile); router.Input("XButton1",true); router.Input("XButton1",false);
                Wait(()=>Volatile.Read(ref ups)==27,"mouse -> keyboard toggle count");
            }
            using(PadLane lane=new PadLane(0)) {
                lane.Armed=true;
                PadReport pad=new PadReport{RightTrigger=230};
                Settings cfg=new Settings{InputDevice="XInput:0",Trigger="Pad:RT",Output="VK:70",Limit=2};
                lane.DesktopRules.Add(new DesktopRule(0,cfg,send));
                lane.Compose(pad,0);
                Wait(()=>Volatile.Read(ref ups)==29,"pad -> keyboard hold count");
                lane.Compose(new PadReport(),100);
                lane.ClearRules(); lane.Armed=true;
                cfg.Output="Pad:A"; cfg.MapMode=true;
                lane.Pulses.Add(new Pulse(1,cfg,new PadReport()));
                Check(lane.Compose(pad,110).Buttons==0x1000 && lane.Compose(pad,400).Buttons==0x1000 &&
                      lane.Compose(new PadReport(),420).Buttons==0,"controller map edges");
            }
            Check(downs==ups && errors==0,"unpaired or misrouted keyboard output");
        }
    }
}
