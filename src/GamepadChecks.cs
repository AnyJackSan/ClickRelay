// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ClickRelay {
    static class GamepadChecks {
        static void Check(bool value,string label) { if(!value) throw new Exception(label); }
        static bool Until(Func<bool> condition,int timeout) {
            Stopwatch clock=Stopwatch.StartNew();
            while(clock.ElapsedMilliseconds<timeout) { if(condition()) return true; Thread.Sleep(2); }
            return condition();
        }
        static Settings Rule(int id,string trigger,string output,int interval,int hold,int limit,bool toggle) {
            return new Settings {InputDevice="XInput:"+id,Trigger="Pad:"+trigger,Output="Pad:"+output,IntervalMs=interval,PressMs=hold,Limit=limit,ToggleMode=toggle};
        }
        public static void UnitTests() {
            Check(Marshal.SizeOf(typeof(PadReport))==12 && Marshal.SizeOf(typeof(PadState))==16,"native layout");
            foreach(string name in Gamepads.Keys) {
                PadReport s=new PadReport(); Gamepads.Set(ref s,"Pad:"+name,true);
                Check(Gamepads.FirstNewPress(new PadReport(),s)=="Pad:"+name && Gamepads.FirstNewPress(s,s)==null,"capture: "+name);
                Gamepads.Set(ref s,"Pad:"+name,false); Check(s.Same(new PadReport()),"release: "+name);
            }
            PadReport zero=new PadReport(),both=new PadReport{Buttons=0x3000,LX=1200,LY=-3000};
            using(PadLane lane=new PadLane(0)) {
                lane.Armed=true;
                lane.Pulses.Add(new Pulse(0,Rule(0,"A","Same",50,10,0,false),zero));
                lane.Pulses.Add(new Pulse(1,Rule(0,"B","Same",80,20,0,false),zero));
                Check(lane.Compose(both,0).Same(both),"two simultaneous presses");
                Check(lane.Compose(both,11).Buttons==0x2000,"shorter press should release alone");
                Check(lane.Compose(both,22).Buttons==0,"both low");
                Check(lane.Compose(both,50).Buttons==0x1000,"independent timing");
                Check(lane.Compose(both,60).Buttons==0,"second low");
                Check(lane.Compose(both,80).Buttons==0x2000,"different frequency");
                lane.Pause(); Check(lane.Compose(both,90).Same(both),"pause pass through");
            }
            using(PadLane lane=new PadLane(2)) {
                lane.Armed=true;
                lane.Pulses.Add(new Pulse(0,Rule(2,"A","X",60,10,0,false),zero));
                lane.Pulses.Add(new Pulse(1,Rule(2,"B","X",60,25,0,false),zero));
                lane.Pulses.Add(new Pulse(2,Rule(2,"B","Y",60,25,0,false),zero));
                Check(lane.Compose(both,0).Buttons==0xC000,"one key feeding several outputs");
                Check(lane.Compose(both,12).Buttons==0xC000,"overlapping down is retained");
                Check(lane.Compose(both,30).Buttons==0,"overlapping release");
            }
            using(PadLane lane=new PadLane(0)) {
                lane.Armed=true;
                lane.Pulses.Add(new Pulse(0,Rule(0,"A","B",60,10,0,false),zero));
                lane.DesktopRules.Add(new DesktopRule(1,new Settings{InputDevice="XInput:0",Trigger="Pad:B",Output="Left"},delegate(string button,bool down){}));
                Check(lane.Compose(both,0).Buttons==0x2000,"mixed mouse suppression must not erase another rule's gamepad output");
            }
            Pulse p=new Pulse(0,Rule(0,"A","Same",50,10,1,true),both);
            p.Tick(true,0); Check(!p.Active,"ignore key held at arm"); p.Tick(false,5); p.Tick(true,10); p.Tick(true,21); p.Tick(true,100);
            Check(!p.Active && p.Count==1,"finite limit and fresh press gate");
            Profiles profile=new Profiles(); profile.Rules.Add(Rule(1,"A","Same",55,10,0,false)); profile.Rules.Add(Rule(1,"A","A",99,30,0,true));
            bool rejected=false; try { profile.Validate(); } catch(ArgumentException) { rejected=true; } Check(rejected,"duplicate check");
            profile.Rules[1].InputDevice="XInput:0"; profile.Validate();
        }
        public static void Diagnose(string path) {
            StringBuilder text=new StringBuilder();
            for(int i=0;i<4;i++) { PadReport state; bool connected=Gamepads.Read(i,out state); text.AppendLine("XInput:"+i+" "+(connected ? "connected" : "not connected")); }
            File.WriteAllText(path,text.ToString());
        }
        static PadReport Read(int index) {
            PadReport state; Check(Gamepads.Read(index,out state),"unavailable XInput slot "+index); return state;
        }
        static int CountEdges(ushort old,ushort current,int mask) { return (old & mask)==0 && (current & mask)!=0 ? 1 : 0; }

        public static void Integration(string path) {
            StringBuilder log=new StringBuilder();
            try {
                UnitTests();
                for(int i=0;i<4;i++) { PadReport s; Check(!Gamepads.Read(i,out s),"Dual input/output test requires all four XInput slots free."); }
                int key1=0,key2=0;
                using(VirtualPad one=new VirtualPad())
                using(VirtualPad two=new VirtualPad())
                using(MultiRouter router=new MultiRouter(delegate(string output,bool down) {
                    if(output=="VK:74") Interlocked.Add(ref key1,down?1:-1);
                    else if(output=="VK:75") Interlocked.Add(ref key2,down?1:-1);
                    else throw new InvalidOperationException("Unexpected desktop output");
                })) {
                    int a=one.UserIndex,b=two.UserIndex;
                    Profiles keyboardOnly=new Profiles();
                    keyboardOnly.Rules.Add(new Settings{InputDevice="XInput:"+a,Trigger="Pad:RT",Output="VK:74",MapMode=true});
                    router.Arm(keyboardOnly);
                    Check(router.View().Outputs[a]==-1,"keyboard output allocated a virtual pad");
                    one.Send(new PadReport{RightTrigger=210});
                    Check(Until(delegate { return Volatile.Read(ref key1)==1; },500),"keyboard-only press");
                    one.Send(new PadReport());
                    Check(Until(delegate { return Volatile.Read(ref key1)==0; },500),"keyboard-only release");
                    log.AppendLine("PASS: controller to keyboard uses no virtual output slot (test sink).");
                    Profiles cfg=new Profiles();
                    cfg.Rules.Add(Rule(a,"RT","X",100,32,0,true));
                    cfg.Rules.Add(Rule(a,"RB","Same",74,29,3,false));
                    cfg.Rules.Add(Rule(b,"RT","Y",130,38,0,false));
                    cfg.Rules.Add(Rule(b,"LB","A",96,36,4,false));
                    cfg.Rules.Add(Rule(b,"RT","B",90,35,0,true)); cfg.Rules[4].Included=false;
                    router.Arm(cfg);
                    RoutingView v=router.View(); int x=v.Outputs[a],y=v.Outputs[b];
                    Check(x>=0 && y>=0 && new HashSet<int>{a,b,x,y}.Count==4,"four independent XInput endpoints");
                    log.AppendLine("XInput slots (1-based): "+(a+1)+" -> "+(x+1)+", "+(b+1)+" -> "+(y+1));
                    PadReport first=new PadReport {RightTrigger=240,Buttons=0x2200,LX=11002,RY=-27000,LeftTrigger=75};
                    PadReport second=new PadReport {RightTrigger=200,Buttons=0x0102,LX=-15321,RX=12111,LeftTrigger=157};
                    one.Send(first); two.Send(second);
                    int xCount=0,rbCount=0,yCount=0,aCount=0;
                    ushort previousOne=0,previousTwo=0;
                    Stopwatch watch=Stopwatch.StartNew();
                    while(watch.ElapsedMilliseconds<720) {
                        PadReport u=Read(x),w=Read(y);
                        Check((u.Buttons & ~0x6200)==0 && (w.Buttons & ~0x9002)==0,"foreign button leaked into another lane");
                        if(!((u.LX==0 || u.LX==first.LX) && (w.LX==0 || w.LX==second.LX))) {
                            log.AppendLine("At "+watch.ElapsedMilliseconds+" ms: inputs LX "+Read(a).LX+" / "+Read(b).LX+"; targets LX "+u.LX+" / "+w.LX+"; expected "+first.LX+" / "+second.LX);
                            throw new Exception("foreign axes");
                        }
                        xCount+=CountEdges(previousOne,u.Buttons,0x4000); rbCount+=CountEdges(previousOne,u.Buttons,0x200);
                        yCount+=CountEdges(previousTwo,w.Buttons,0x8000); aCount+=CountEdges(previousTwo,w.Buttons,0x1000);
                        previousOne=u.Buttons; previousTwo=w.Buttons;
                        Thread.Sleep(2);
                    }
                    log.AppendLine("Observed rising edges via XInput in 720 ms: source 1 RT->X="+xCount+", RB->RB="+rbCount+"; source 2 RT->Y="+yCount+", LB->A="+aCount);
                    Check(rbCount==3 && aCount==4 && xCount>=5 && yCount>=4,"timed and bounded button streams");
                    PadReport i1=Read(x),i2=Read(y);
                    Check(i1.LX==first.LX && i1.RY==first.RY && i1.LeftTrigger==first.LeftTrigger && i1.RightTrigger==0 && (i1.Buttons&0x2000)!=0,"first device passthrough");
                    Check(i2.LX==second.LX && i2.RX==second.RX && i2.LeftTrigger==second.LeftTrigger && i2.RightTrigger==0 && (i2.Buttons&2)!=0,"second device passthrough");
                    one.Send(new PadReport()); Thread.Sleep(45);
                    long before=router.View().Rows[0].Count;
                    Check(Until(delegate { return router.View().Rows[0].Count>before; },400),"toggle continues after release");
                    one.Send(first);
                    Check(Until(delegate { return !router.View().Rows[0].Active; },250),"second tap stops only first toggle");
                    Check(router.View().Rows[2].Active,"other device remains active on toggle stop");
                    two.Send(new PadReport());
                    Check(Until(delegate { return Read(y).Same(new PadReport()) && !router.View().Rows[2].Active; },300),"hold stops on release");
                    router.Pause();
                    Check(Until(delegate { return Read(x).Same(first); },250),"pause restores full source");
                    one.Send(new PadReport()); Thread.Sleep(40);
                    router.Arm(cfg);
                    Check(router.View().Outputs[a]==x && router.View().Outputs[b]==y,"stable virtual indices across re-arm");
                    one.Send(first); two.Send(second);
                    Check(Until(delegate { return router.View().ActiveCount==4; },350),"all four running");
                    router.Pause(); one.Send(new PadReport()); two.Send(new PadReport());
                    Check(Until(delegate { return Read(x).Same(new PadReport()) && Read(y).Same(new PadReport()); },300),"release before key test");
                    cfg.Rules.Add(new Settings { InputDevice="XInput:"+a,Trigger="Pad:RT",Output="VK:74",MapMode=true });
                    cfg.Rules.Add(new Settings { InputDevice="XInput:"+b,Trigger="Pad:RT",Output="VK:75",MapMode=true });
                    router.Arm(cfg);
                    one.Send(first);
                    Check(Until(delegate { return Volatile.Read(ref key1)==1; },500) && Volatile.Read(ref key2)==0,"only RT1 maps to J");
                    two.Send(second);
                    Check(Until(delegate { return Volatile.Read(ref key2)==1; },500),"RT2 maps to K");
                    one.Dispose();
                    Check(Until(delegate { return router.View().Lost[a] && Read(x).Same(new PadReport()); },800),"disconnected source neutralized");
                    Check(Until(delegate { return Volatile.Read(ref key1)==0; },500) && Volatile.Read(ref key2)==1,"disconnect releases only J");
                    before=router.View().Rows[2].Count;
                    Check(Until(delegate { return router.View().Rows[2].Count>before && router.View().Rows[2].Armed; },500),"other device keeps running");
                    router.Pause(); two.Send(new PadReport());
                    Check(Until(delegate { return Read(y).Same(new PadReport()); },300),"all-stop");
                    Check(Until(delegate { return Volatile.Read(ref key2)==0; },500),"pause releases K");
                    log.AppendLine("PASS: RT1 -> J, RT2 -> K (test sink), per-pad release on disconnect/pause.");
                    log.AppendLine("PASS: multi-key, separate RT mappings, isolation, unchanged controls, bounded sequences, hold, toggle, pause/resume, disconnect isolation.");
                }
                Check(Until(delegate { for(int i=0;i<4;i++) { PadReport r; if(Gamepads.Read(i,out r)) return false; } return true; },1500),"all temporary pads removed");
                log.AppendLine("PASS: all four temporary virtual controllers removed. No physical hardware used.");
            } catch(Exception ex) { log.AppendLine("FAIL: "+ex); Environment.ExitCode=1; }
            File.WriteAllText(path,log.ToString());
        }
    }
}
