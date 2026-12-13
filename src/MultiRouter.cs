// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace ClickRelay {
    // Each rule owns its own edge detector, phase, counter and deadline.
    // A missed deadline never causes multiple transitions in the same XInput report.
    sealed class Pulse {
        internal readonly Settings Rule;
        internal readonly int Row;
        internal bool Active,Down,Held,WaitRelease;
        internal long Count,Total;
        long next,release;
        internal Pulse(int row,Settings rule,PadReport initial) {
            Row=row; Rule=rule.Copy(); WaitRelease=Gamepads.Pressed(initial,rule.Trigger);
        }
        internal void Stop() { Active=false; Down=false; }
        internal void Tick(bool pressed,long now) {
            if(WaitRelease) { WaitRelease=pressed; return; }
            bool rise=pressed && !Held;
            Held=pressed;
            if(Rule.MapMode) {
                if(rise) { Count++; Total++; }
                Active=Down=pressed;
                return;
            }
            if(rise) {
                if(Rule.ToggleMode && Active) { Stop(); return; }
                Active=true; Down=false; Count=0; next=now;
            }
            if(!Rule.ToggleMode && !pressed) { Stop(); return; }
            if(!Active) return;
            if(Down) {
                if(now>=release) {
                    Down=false;
                    if(Rule.Limit>0 && Count>=Rule.Limit) Active=false;
                }
                return;
            }
            if(now>=next) {
                Down=true; Count++; Total++;
                release=now+Rule.PressMs;
                next=now+Rule.IntervalMs;
            }
        }
    }

    // Produce one complete report per source. Button ownership is resolved in
    // two passes, so one rule's release/suppression cannot erase another's press.
    sealed class PadLane : IDisposable {
        internal readonly int Index;
        internal readonly List<Pulse> Pulses=new List<Pulse>();
        internal readonly List<DesktopRule> DesktopRules=new List<DesktopRule>();
        internal VirtualPad Output;
        internal bool Armed,Lost;
        internal string Fault;
        internal PadReport Input,Last;
        internal int VirtualIndex { get { return Output==null ? -1 : Output.UserIndex; } }
        internal PadLane(int index) { Index=index; }
        internal void Pause() {
            Armed=false;
            foreach(Pulse p in Pulses) p.Stop();
            foreach(DesktopRule d in DesktopRules) d.Controller.Disarm();
        }
        internal void ClearRules() {
            Pause(); Pulses.Clear();
            foreach(DesktopRule d in DesktopRules) d.Dispose();
            DesktopRules.Clear();
        }
        internal PadReport Compose(PadReport source,long now) {
            if(!Armed) return source;
            PadReport result=source;
            foreach(Pulse p in Pulses) {
                Settings s=p.Rule;
                p.Tick(Gamepads.Pressed(source,s.Trigger),now);
                if(s.MapMode && s.Trigger==s.Target) continue;
                if(s.SuppressTrigger && s.Trigger!=s.Target) Gamepads.Set(ref result,s.Trigger,false);
                if(p.Active || (p.Held && s.Trigger==s.Target)) Gamepads.Set(ref result,s.Target,false);
            }
            foreach(DesktopRule d in DesktopRules) {
                bool held=Gamepads.Pressed(source,d.Config.Trigger);
                if(d.WaitRelease) d.WaitRelease=held;
                else d.Controller.Process(d.Config.Trigger,held);
                if(d.Config.SuppressTrigger) Gamepads.Set(ref result,d.Config.Trigger,false);
            }
            foreach(Pulse p in Pulses)
                if(p.Down && !(p.Rule.MapMode && p.Rule.Trigger==p.Rule.Target)) Gamepads.Set(ref result,p.Rule.Target,true);
            return result;
        }
        internal void Send(PadReport state) {
            if(Output!=null && !Last.Same(state)) { Output.Send(state); Last=state; }
        }
        internal void Disconnect() {
            Pause(); Lost=true; Input=new PadReport(); Send(Input);
        }
        public void Dispose() {
            ClearRules();
            if(Output!=null) { Output.Dispose(); Output=null; }
        }
    }

    sealed class DesktopRule : IDisposable {
        internal readonly int Row;
        internal readonly Settings Config;
        internal readonly TriggerController Controller;
        internal readonly ClickEngine Engine;
        internal bool WaitRelease;
        internal DesktopRule(int row,Settings rule,Action<string,bool> emit) {
            Row=row; Config=rule.Copy();
            Engine=new ClickEngine(emit); Controller=new TriggerController(Engine); Controller.Arm(Config);
        }
        public void Dispose() { Controller.Disarm(); Engine.Dispose(); }
    }

    // When several rules feed one desktop key or button, only the last release sends UP.
    sealed class DesktopMixer {
        readonly Action<string,bool> send;
        internal DesktopMixer(Action<string,bool> emit) { send=emit; }
        readonly Dictionary<string,int> counts=new Dictionary<string,int>();
        internal void Emit(string button,bool down) {
            lock(counts) {
                int value; counts.TryGetValue(button,out value);
                if(down) {
                    if(value==0) send(button,true);
                    counts[button]=value+1;
                } else if(value>0) {
                    if(value==1) {
                        counts.Remove(button);
                        send(button,false);
                    } else counts[button]=value-1;
                }
            }
        }
    }
    sealed class RuleView {
        internal bool Armed,Active;
        internal long Count,Total;
        internal string Error;
    }
    sealed class RoutingView {
        internal readonly int[] Outputs={-1,-1,-1,-1};
        internal readonly bool[] Lost=new bool[4];
        internal readonly PadReport[] Input=new PadReport[4];
        internal readonly Dictionary<int,RuleView> Rows=new Dictionary<int,RuleView>();
        internal bool Enabled,Merged;
        internal int ActiveCount;
        internal string Notice;
    }

    sealed class MultiRouter : IDisposable {
        readonly object gate=new object();
        readonly SortedDictionary<int,PadLane> lanes=new SortedDictionary<int,PadLane>();
        readonly List<DesktopRule> desktop=new List<DesktopRule>();
        readonly DesktopMixer mixer;
        readonly ManualResetEvent quit=new ManualResetEvent(false);
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Thread worker;
        volatile bool enabled;
        volatile DesktopRule[] hooks=new DesktopRule[0];
        Func<string> message;
        internal bool MergePads { get; set; }
        PadMerge merged;
        long nextGuardCheck;
        internal bool Enabled { get { return enabled; } }
        internal MultiRouter() : this(Native.Emit) {}
        internal MultiRouter(Action<string,bool> emit) {
            mixer=new DesktopMixer(emit);
            worker=new Thread(Pump){IsBackground=true,Name="XInput multi-controller router"};
            worker.Start();
        }
        internal bool Input(string key,bool down) {
            if(!enabled) return false;
            bool hide=false;
            foreach(DesktopRule d in hooks) hide|=d.Controller.Process(key,down);
            return hide;
        }
        internal static bool IsVirtual(int index,RoutingView view) {
            return index>=0 && Array.IndexOf(view.Outputs,index)>=0;
        }
        // Route both wired pads in slot order, including a partner with no rules.
        // Passing the partner through unchanged prevents it jumping ahead of P1.
        internal static int PlanMerge(SortedDictionary<int,bool> needed,int physical) {
            bool match=false;
            foreach(var pair in needed) if(pair.Value && (physical & (1<<pair.Key))!=0) match=true;
            if(!match) return 0;
            int count=PadMerge.Bits(physical);
            if(count>2) throw new InvalidOperationException(L.MergeDevices);
            for(int i=0;i<4;i++) if((physical & (1<<i))!=0) needed[i]=true;
            return count;
        }
        internal void Arm(Profiles profile) {
            profile.Validate();
            lock(gate) {
                PauseLocked();
                message=null;
                var needed=new SortedDictionary<int,bool>();
                var samples=new Dictionary<int,PadReport>();
                var unavailable=new List<string>();
                int ruleCount=0;
                foreach(Settings s in profile.Rules) {
                    if(!s.Included) continue;
                    ruleCount++;
                    int index=Gamepads.SourceIndex(s.InputDevice);
                    if(index<0) continue;
                    if(!needed.ContainsKey(index)) needed[index]=false;
                    if(Gamepads.IsOutput(s.Output)) needed[index]=true;
                }
                if(ruleCount==0) { ClearLocked(); throw new InvalidOperationException(L.NoRules); }
                int mergeCount=0;
                if(MergePads && needed.ContainsValue(true)) {
                    int physical=0;
                    for(int i=0;i<4;i++) {
                        PadReport report;
                        if(Gamepads.Read(i,out report)) physical|=1<<i;
                    }
                    foreach(PadLane old in lanes.Values) if(old.VirtualIndex>=0) physical&=~(1<<old.VirtualIndex);
                    try { mergeCount=PlanMerge(needed,physical); }
                    catch { ClearLocked(); throw; }
                }
                // Keep a paused session only for the same physical-to-virtual routes.
                bool reset=merged!=null && merged.Count!=mergeCount;
                foreach(PadLane old in lanes.Values) {
                    if(old.Output==null) continue;
                    if(mergeCount>0 && (merged==null || old.Lost || old.Fault!=null ||
                        !needed.ContainsKey(old.Index) || !needed[old.Index])) reset=true;
                }
                if(reset) ClearLocked();
                // Keep existing outputs across pause/re-enable. Probe every source
                // before creating any output, so a virtual device cannot become an input.
                foreach(int id in new List<int>(lanes.Keys)) {
                    PadLane old=lanes[id];
                    if(!needed.ContainsKey(id) || needed[id]!=(old.Output!=null) || old.Fault!=null) {
                        old.Dispose(); lanes.Remove(id);
                    } else old.ClearRules();
                }
                foreach(DesktopRule d in desktop) d.Dispose();
                desktop.Clear(); hooks=new DesktopRule[0];
                foreach(int index in needed.Keys) {
                    bool own=false;
                    foreach(PadLane l in lanes.Values) if(l.VirtualIndex==index) own=true;
                    PadReport initial;
                    if(!own && Gamepads.Read(index,out initial)) samples.Add(index,initial);
                    else unavailable.Add(L.Pad+(index+1));
                }
                try {
                    int desktopCount=0;
                    foreach(Settings s in profile.Rules) if(s.Included && Gamepads.SourceIndex(s.InputDevice)<0) desktopCount++;
                    if(samples.Count==0 && desktopCount==0)
                        throw new InvalidOperationException(L.NoInputPad);
                    HashSet<int> used=new HashSet<int>(samples.Keys);
                    foreach(PadLane l in lanes.Values) if(l.VirtualIndex>=0) used.Add(l.VirtualIndex);
                    int occupied=0,required=0;
                    for(int i=0;i<4;i++) { PadReport unused; if(Gamepads.Read(i,out unused)) occupied++; }
                    foreach(int index in samples.Keys) if(needed[index] && !lanes.ContainsKey(index)) required++;
                    if(occupied+required>4) throw new InvalidOperationException(L.SlotError);
                    if(mergeCount>0 && merged==null) {
                        // No hiding unless all connected sources have an output.
                        if(occupied!=mergeCount || required!=mergeCount) throw new InvalidOperationException(L.MergeDevices);
                        merged=new PadMerge();
                        merged.Start(mergeCount);
                    }
                    foreach(int index in needed.Keys) {
                        if(!samples.ContainsKey(index)) {
                            if(lanes.ContainsKey(index)) lanes[index].Disconnect();
                            continue;
                        }
                        PadLane lane;
                        if(!lanes.TryGetValue(index,out lane)) {
                            lane=new PadLane(index); lanes.Add(index,lane);
                            if(needed[index]) {
                                lane.Output=new VirtualPad();
                                if(lane.VirtualIndex<0 || lane.VirtualIndex>3 || !used.Add(lane.VirtualIndex))
                                    throw new InvalidOperationException(L.SlotConflict);
                            }
                        }
                        lane.Lost=false; lane.Input=samples[index];
                    }
                    if(merged!=null) {
                        merged.Verify();
                        foreach(PadLane l in lanes.Values) {
                            PadReport source;
                            if(l.Output!=null && (l.Lost || !Gamepads.Read(l.Index,out source)))
                                throw new InvalidOperationException(L.MergeFailed);
                        }
                    }
                    for(int i=0;i<profile.Rules.Count;i++) {
                        Settings s=profile.Rules[i]; if(!s.Included) continue;
                        int index=Gamepads.SourceIndex(s.InputDevice);
                        if(index<0) desktop.Add(new DesktopRule(i,s,mixer.Emit));
                        else if(samples.ContainsKey(index)) {
                            PadLane l=lanes[index];
                            if(Gamepads.IsOutput(s.Output)) l.Pulses.Add(new Pulse(i,s,l.Input));
                            else l.DesktopRules.Add(new DesktopRule(i,s,mixer.Emit){WaitRelease=Gamepads.Pressed(l.Input,s.Trigger)});
                        }
                    }
                    foreach(PadLane l in lanes.Values) l.Armed=!l.Lost;
                    hooks=desktop.ToArray(); enabled=true;
                    if(unavailable.Count>0) message=()=>string.Join(L.Separator,unavailable.ToArray())+L.Skipped;
                } catch {
                    ClearLocked();
                    if(message!=null) throw new InvalidOperationException(message());
                    throw;
                }
            }
        }

        internal void Pause() { lock(gate) PauseLocked(); }
        internal void Stop() { lock(gate) ClearLocked(); }
        void PauseLocked() {
            enabled=false;
            foreach(DesktopRule d in desktop) d.Controller.Disarm();
            foreach(PadLane l in lanes.Values) l.Pause();
        }
        void ClearLocked() {
            PauseLocked(); hooks=new DesktopRule[0];
            foreach(DesktopRule d in desktop) d.Dispose();
            desktop.Clear();
            try {
                foreach(PadLane l in lanes.Values) l.Dispose();
            } finally {
                lanes.Clear(); message=null;
                PadMerge session=merged; merged=null;
                if(session!=null && !session.Close()) message=()=>L.RestoreError;
            }
        }
        internal RoutingView View() {
            lock(gate) {
                RoutingView v=new RoutingView {Enabled=enabled,Merged=merged!=null,Notice=message==null?null:message()};
                foreach(PadLane l in lanes.Values) {
                    v.Outputs[l.Index]=l.VirtualIndex; v.Lost[l.Index]=l.Lost; v.Input[l.Index]=l.Input;
                    foreach(Pulse p in l.Pulses) v.Rows[p.Row]=new RuleView{Armed=l.Armed,Active=p.Active,Count=p.Count,Total=p.Total,Error=l.Fault};
                    foreach(DesktopRule d in l.DesktopRules) v.Rows[d.Row]=DesktopView(d);
                }
                foreach(DesktopRule d in desktop) v.Rows[d.Row]=DesktopView(d);
                foreach(RuleView r in v.Rows.Values) if(r.Active) v.ActiveCount++;
                return v;
            }
        }
        static RuleView DesktopView(DesktopRule d) {
            return new RuleView{Armed=d.Controller.Enabled,Active=d.Engine.Running,Count=d.Engine.Count,Total=d.Engine.Total,Error=d.Engine.Error};
        }
        void Pump() {
            int waitMs=20;
            while(!quit.WaitOne(waitMs)) {
                lock(gate) {
                    waitMs=lanes.Count==0 ? 20 : 2;
                    if(merged!=null && clock.ElapsedMilliseconds>=nextGuardCheck) {
                        nextGuardCheck=clock.ElapsedMilliseconds+250;
                        if(!merged.Running) {
                            ClearLocked();
                            if(message==null) message=()=>L.MergeFailed;
                            continue;
                        }
                    }
                    bool any=false;
                    bool broken=false;
                    foreach(PadLane l in lanes.Values) {
                        if(l.Lost || l.Fault!=null) continue;
                        try {
                            PadReport source;
                            if(!Gamepads.Read(l.Index,out source)) {
                                l.Disconnect();
                                broken=true;
                                int lost=l.Index+1;
                                message=()=>L.Pad+lost+L.Lost;
                                continue;
                            }
                            l.Input=source;
                            if(l.Armed || l.Output!=null) l.Send(l.Compose(source,clock.ElapsedMilliseconds));
                            foreach(DesktopRule d in l.DesktopRules) CheckDesktop(d);
                            any|=l.Armed;
                        } catch(Exception ex) {
                            l.Pause(); l.Fault=ex.Message;
                            broken=true;
                            int paused=l.Index+1;string reason=ex.Message;
                            message=()=>L.Pad+paused+L.PadPaused+reason;
                            try { l.Send(new PadReport()); } catch { }
                        }
                    }
                    if(broken && merged!=null) {
                        var reason=message;
                        ClearLocked();
                        if(message==null) message=reason;
                        continue;
                    }
                    foreach(DesktopRule d in desktop) { CheckDesktop(d); any|=d.Controller.Enabled; }
                    if(!any) enabled=false;
                }
            }
        }
        void CheckDesktop(DesktopRule d) {
            if(d.Controller.Enabled && d.Engine.Error!=null) { d.Controller.Disarm(); string error=d.Engine.Error;message=()=>error; }
        }
        public void Dispose() {
            quit.Set(); worker.Join();
            lock(gate) ClearLocked();
            quit.Dispose();
        }
    }
}
