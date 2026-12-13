// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace ClickRelay {
    public sealed class MainForm : Form {
        public const string WindowTitle="ClickRelay  v0.3.1";
        readonly string settingsPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.xml");
        readonly MultiRouter router=new MultiRouter();
        readonly bool preview;
        readonly Native.HookProc mouseProc,keyboardProc;
        IntPtr mouseHook,keyboardHook;
        readonly RuleList list=new RuleList();
        readonly ComboBox device=new ComboBox(),key=new ComboBox(),target=new ComboBox();
        readonly NumericUpDown interval=new NumericUpDown(),duration=new NumericUpDown();
        readonly CountBox limit=new CountBox();
        readonly Command language=new Command();
        readonly List<Action> translations=new List<Action>();
        void Bind(Action render) { translations.Add(render);render(); }
        readonly Slide suppress=new Slide();
        readonly ModeChoice hold=new ModeChoice(),toggleMode=new ModeChoice();
        readonly ToolTip tips=new ToolTip { InitialDelay=550,ReshowDelay=150,AutoPopDelay=5500,ShowAlways=true };
        readonly Command record=new Command(),enable=new Command(),onTop=new Command(),copy=new Command(),remove=new Command(),save=new Command();
        readonly Label badge=new Label(),hint=new Label(),mapping=new Label(),monitor=new Label(),rate=new Label(),summary=new Label();
        readonly TestSurface test=new TestSurface();
        readonly NotifyIcon tray=new NotifyIcon();
        readonly Timer refresh=new Timer();
        readonly Timer captureTimer=new Timer();
        readonly Icon appIcon,trayIcon;
        Profiles profile;
        DriverSetup setup;
        System.Threading.CancellationTokenSource setupStop;
        void StopPendingEnable() {
            if(setupStop!=null)setupStop.Cancel();
        }
        bool loading,building,recording,dirty,broken,ready,applied;
        int selected=-1;
        string releaseKey,warning;
        DateTime deadline,nextScan;
        PadReport captureBase;
        readonly bool[] online=new bool[4];
        DateTime flashEnd;
        string flash;
        void Flash(string message) { warning=null; flash=message;flashEnd=DateTime.UtcNow.AddSeconds(2); }
        public MainForm() : this(false) {}
        MainForm(bool checking) {
            preview=checking;
            mouseProc=MouseHook; keyboardProc=KeyboardHook;
            Text=WindowTitle; Font=Ui.Body; BackColor=Ui.Canvas; ForeColor=Ui.Ink;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen; ClientSize=new Size(Ui.U(846),Ui.U(492));
            AutoScroll=true;appIcon=Program.MakeIcon(Ui.U(32));trayIcon=Program.MakeIcon(Ui.U(16));Icon=appIcon;
            try { profile=Profiles.Load(settingsPath); }
            catch(Exception ex) { broken=true; profile=new Profiles(); warning=L.LoadError+ex.Message; }
            loading=true; LayoutControls(); Scan(); LoadDevices("Mouse"); loading=false;
            RefreshRules(profile.Rules.Count==0 ? -1 : 0);
            onTop.Active=profile.AlwaysOnTop;
            if(!preview) TopMost=onTop.Active;
            refresh.Interval=120; refresh.Tick+=delegate { RefreshStatus(); };
            captureTimer.Interval=12; captureTimer.Tick+=delegate { CapturePad(); };
            if(!preview) {
                Shown+=delegate { InstallHooks(); ready=true; refresh.Start(); RefreshStatus(); };
                ContextMenuStrip menu=new ContextMenuStrip();
                menu.Items.Add(L.Open,null,delegate { Show(); WindowState=FormWindowState.Normal; Activate(); });
                menu.Items.Add(L.StopAll,null,delegate { StopAll(); });
                menu.Items.Add(L.Exit,null,delegate { Close(); });
                Bind(delegate{menu.Items[0].Text=L.Open;menu.Items[1].Text=L.StopAll;menu.Items[2].Text=L.Exit;});
                tray.Icon=trayIcon; tray.ContextMenuStrip=menu; tray.Text=WindowTitle; tray.Visible=true;
                tray.DoubleClick+=delegate { Show(); WindowState=FormWindowState.Normal; Activate(); };
            }
            FormClosing+=ClosingWindow;
            RefreshStatus();
        }
        T Put<T>(Control parent,T c,int x,int y,int w,int h) where T:Control {
            c.Bounds=Ui.R(x,y,w,h); parent.Controls.Add(c); return c;
        }
        Label TextAt(Control parent,Func<string> text,int x,int y,int w,int h,Font font=null) {
            Label label=Put(parent,new Label {ForeColor=font==null?Ui.Muted:Ui.Ink,
                TextAlign=ContentAlignment.MiddleLeft,Font=font??Ui.Body},x,y,w,h);
            Bind(delegate{label.Text=text();});return label;
        }
        void Tip(Control c,string s) {
            if(tips.GetToolTip(c)!=s) tips.SetToolTip(c,s);
            c.AccessibleName=s;
        }
        Command Btn(Control p,string symbol,string text,int x,int y,int w,int h,Action action,Command b=null) {
            b=b??new Command();b.Text=text;b.Symbol=symbol;b.Font=Ui.Body;
            b.Click+=delegate{action();};
            return Put(p,b,x,y,w,h);
        }
        void Box(Control p,ComboBox c,int x,int y,int w,string name) {
            Surface s=Put(p,new Surface(true),x,y,w,32);
            c.AccessibleName=name;c.DropDownStyle=ComboBoxStyle.DropDownList;
            c.DropDownWidth=Ui.U(Math.Max(w,215));
            c.MaxDropDownItems=14; c.IntegralHeight=true;c.Font=Ui.Body;
            c.FlatStyle=FlatStyle.Flat;c.BackColor=Color.White;c.ForeColor=Ui.Ink;c.Cursor=Cursors.Hand;
            c.Enter+=delegate{s.Invalidate();};c.Leave+=delegate{s.Invalidate();};
            Put(s,c,6,4,w-11,24);c.Top=(s.Height-c.Height)/2;
        }
        void Number(Control p,NumericUpDown n,int x,int w,int min,int max,Func<string> label) {
            TextAt(p,label,x,224,w,22);
            Surface s=Put(p,new Surface(true),x,250,w,32);
            n.Minimum=min;n.Maximum=max;n.BorderStyle=BorderStyle.None;n.Font=Ui.Body;n.ForeColor=Ui.Ink;
            Bind(delegate{n.AccessibleName=label();});n.Enter+=delegate{s.Invalidate();};n.Leave+=delegate{s.Invalidate();};
            Put(s,n,8,5,w-13,23);n.Top=(s.Height-n.Height)/2;
        }
        void LayoutControls() {
            Btn(this,"play",L.Enable,16,14,123,38,Toggle,enable);enable.Primary=true;enable.Hotkey="F8";enable.Font=Ui.Bold;

            var stop=Btn(this,"stop",L.Stop,147,14,117,38,StopAll);stop.Alert=true;stop.Hotkey="F12";

            badge.TextAlign=ContentAlignment.MiddleLeft;badge.Font=Ui.Bold;Put(this,badge,280,15,205,36);
            hint.TextAlign=ContentAlignment.MiddleLeft;hint.AutoEllipsis=true;hint.Visible=false;
            hint.Cursor=Cursors.Hand;hint.Font=Ui.Small;Put(this,hint,278,14,217,38);
            hint.Click+=delegate {MessageBox.Show(this,hint.Text,WindowTitle,MessageBoxButtons.OK,MessageBoxIcon.Information);};
            Btn(this,"globe",L.Language,500,15,98,36,SwitchLanguage,language);
            Btn(this,"pin",L.Pin,605,15,80,36,delegate {
                onTop.Active=!onTop.Active;
                profile.AlwaysOnTop=onTop.Active;dirty=true;
                if(!preview) TopMost=onTop.Active;
            },onTop);

            Btn(this,"save",L.Save,692,15,92,36,Save,save);
            Command help=Btn(this,"help","",791,15,39,36,HelpPads);
            Panel p=Put(this,new Surface(),16,66,468,340);
            TextAt(p,()=>L.Rules,14,10,80,35,Ui.Title);
            summary.TextAlign=ContentAlignment.MiddleLeft;summary.ForeColor=Ui.Muted;summary.Font=Ui.Small;
            Put(p,summary,96,10,94,35);
            Command add=Btn(p,"plus",L.Add,195,11,74,32,NewRule);add.Soft=true;
            Btn(p,"copy",L.CopyDefault,275,11,140,32,Duplicate,copy);
            Btn(p,"trash","",421,11,34,32,DeleteSelected,remove);remove.Alert=true;
            list.MakeHeader(p);
            list.All.Click+=delegate{SelectAll();};Put(p,list,1,86,466,244);
            p=Put(this,new Surface(),496,66,334,340);
            TextAt(p,()=>L.Editor,15,10,120,35,Ui.Title);
            rate.Font=Ui.Bold;rate.TextAlign=ContentAlignment.MiddleRight; rate.ForeColor=Ui.Accent;
            Put(p,rate,150,10,167,35);
            TextAt(p,()=>L.Device,15,55,62,32); Box(p,device,84,55,233,L.InputDevice);
            TextAt(p,()=>L.Trigger,15,96,66,32); Box(p,key,84,96,143,L.Trigger);
            Btn(p,"scan",L.Detect,233,95,85,34,StartCapture,record);

            TextAt(p,()=>L.Output,15,137,66,32);Box(p,target,84,137,233,L.Output);
            TextAt(p,()=>L.Mode,15,178,66,34);
            Panel segment=Put(p,new Panel{BackColor=Ui.Soft},84,178,233,34);

            Put(segment,hold,2,2,114,30);Put(segment,toggleMode,117,2,114,30);

            Number(p,interval,16,93,10,10000,()=>L.IntervalMs);
            Number(p,duration,120,93,1,1000,()=>L.PressMs);
            Number(p,limit,224,93,0,10000000,()=>L.Count);

            Put(p,suppress,16,294,200,30);
            p=Put(this,new Surface(),16,418,814,58);
            Command rescan=Btn(p,"refresh",L.Refresh,10,11,112,36,Rescan);
            mapping.ForeColor=Ui.Ink;mapping.Font=Ui.Bold;mapping.AutoEllipsis=true;
            mapping.TextAlign=ContentAlignment.MiddleLeft;monitor.TextAlign=ContentAlignment.MiddleLeft;
            monitor.ForeColor=Ui.Muted;monitor.Font=Ui.Small;monitor.AutoEllipsis=true;
            Put(p,mapping,137,5,462,25);Put(p,monitor,137,29,462,23);
            Put(p,test,608,10,194,38);
            Bind(delegate {
                stop.Text=L.Stop;onTop.Text=L.Pin;add.Text=L.Add;rescan.Text=L.Refresh;
                language.Text=L.Language;hold.Text=L.Hold;toggleMode.Text=L.Toggle;suppress.Text=L.Block;
                Tip(enable,L.EnableTip);Tip(stop,L.StopTip);Tip(onTop,L.PinTip);Tip(save,L.SaveTip);
                Tip(language,L.LangTip);Tip(help,L.GamepadHelp);Tip(remove,L.Delete);Tip(list.All,L.SelectAll);
                Tip(record,L.DetectTip);Tip(hold,L.HoldTip);Tip(toggleMode,L.ToggleTip);
                Tip(limit,L.CountTip);Tip(duration,L.PressTip);Tip(rescan,L.RefreshTip);Tip(test,L.TestTip);
                device.AccessibleName=L.InputDevice;key.AccessibleName=L.Trigger;target.AccessibleName=L.Output;
                list.Relabel();limit.Relabel();test.Invalidate();
            });
            list.SelectedIndexChanged+=delegate {
                if(building || list.SelectedIndices.Count==0) return;
                int index=list.SelectedIndices[0];
                if(index!=selected) Edit(index);
            };
            list.ItemCheck+=delegate(object sender,ItemCheckEventArgs e) {
                if(building||profile.Rules[e.Index].Included==(e.NewValue==CheckState.Checked)) return;
                InvalidateRun(); profile.Rules[e.Index].Included=e.NewValue==CheckState.Checked;
                UpdateRow(e.Index);
            };
            device.SelectedIndexChanged+=delegate {
                if(loading || selected<0) return;
                StopCapture();
                Settings current=profile.Rules[selected];
                bool both=Gamepads.IsSource(current.InputDevice) && Gamepads.IsSource(DeviceId);
                loading=true;
                LoadKeys(both ? current.Trigger : null,both ? current.Output : null);
                loading=false; ApplyEditor();
            };
            key.SelectedIndexChanged+=Changed; target.SelectedIndexChanged+=Changed; toggleMode.CheckedChanged+=Changed;
            interval.ValueChanged+=Changed; duration.ValueChanged+=Changed; limit.ValueChanged+=Changed; suppress.CheckedChanged+=Changed;

        }
        void SwitchLanguage() {
            L.Chinese=!L.Chinese;
            flash=null;warning=broken?L.Corrupt:null;
            StopCapture();
            SuspendLayout();
            try {
                foreach(Action render in translations)render();
                RefreshRules(selected);
                if(!preview) {
                    try { L.Persist(); }
                    catch(Exception ex){warning=L.LangError+ex.Message;}
                }
                RefreshStatus();
            } finally { ResumeLayout(true); }
        }
        static string Id(ComboBox box) { return box.SelectedItem==null ? "" : ((Choice)box.SelectedItem).Key; }
        string DeviceId { get { return Id(device); } }
        static void Choose(ComboBox box,string id) {
            for(int i=0;i<box.Items.Count;i++) if(((Choice)box.Items[i]).Key==id) { box.SelectedIndex=i; return; }
            if(box.Items.Count>0) box.SelectedIndex=0;
        }
        void Scan() {
            RoutingView view=router.View();
            for(int i=0;i<4;i++) { PadReport p; online[i]=!MultiRouter.IsVirtual(i,view) && Gamepads.Read(i,out p); }
            nextScan=DateTime.UtcNow.AddSeconds(2);
        }
        void LoadDevices(string want) {
            device.Items.Clear();
            RoutingView view=router.View();
            for(int i=0;i<4;i++) {
                if(MultiRouter.IsVirtual(i,view) && want!="XInput:"+i) continue;
                string state=MultiRouter.IsVirtual(i,view) ? L.Unavailable : online[i] ? L.Connected : L.Offline;
                device.Items.Add(new Choice("XInput:"+i,L.Pad+(i+1)+"  ·  "+state));
            }
            device.Items.Add(new Choice("Mouse",L.Mouse)); device.Items.Add(new Choice("Keyboard",L.Keyboard));
            Choose(device,want);
        }
        void LoadKeys(string trigger,string output) {
            key.Items.Clear(); target.Items.Clear();
            if(Gamepads.IsSource(DeviceId)) {
                target.Items.Add(new Choice("Pad:Same",L.SameButton));
                foreach(string button in Gamepads.Keys) {
                    string name="Pad:"+button;
                    key.Items.Add(new Choice(name,CompactKey(name)));
                    target.Items.Add(new Choice(name,L.PadPrefix+Gamepads.KeyLabel(name)));
                }
                suppress.Text=L.Block;Tip(suppress,L.BlockPadTip);
            } else {
                suppress.Text=L.Block;Tip(suppress,L.BlockInputTip);
                if(DeviceId=="Mouse") {
                    key.Items.AddRange(new object[]{new Choice("XButton1",L.Side1Back),new Choice("XButton2",L.Side2Forward),
                        new Choice("MButton",L.MouseMiddle),new Choice("RButton",L.MouseRight)});
                } else {
                    key.Items.Add(new Choice("VK:32",L.Space));
                    for(int i=1;i<=24;i++) if(i!=8 && i!=12) key.Items.Add(new Choice("VK:"+(111+i),"F"+i));
                    if(trigger!=null && trigger.StartsWith("VK:") && !HasKey(trigger)) key.Items.Add(new Choice(trigger,ShortKey(trigger)));
                }
            }
            target.Items.AddRange(new object[]{new Choice("Left",L.MouseLeft),new Choice("Right",L.MouseRight),new Choice("Middle",L.MouseMiddle)});
            Choose(key,trigger); Choose(target,output);
        }
        static string CompactKey(string name) {
            string label=Gamepads.KeyLabel(name);
            int cut=label.IndexOf(L.Chinese?"（":" (",StringComparison.Ordinal);
            return cut>0 ? label.Substring(0,cut) : label=="Back / View / Select"?"Back / View":label;
        }
        bool HasKey(string id) { foreach(Choice c in key.Items) if(c.Key==id) return true; return false; }
        static string DeviceName(string id) { return id=="Mouse" ? L.Mouse : id=="Keyboard" ? L.Keyboard : L.Pad+(Gamepads.SourceIndex(id)+1); }
        static string ShortKey(string id) {
            if(Gamepads.ValidKey(id)) return id.Substring(4);
            if(id.StartsWith("VK:")) return ((Keys)int.Parse(id.Substring(3))).ToString();
            switch(id) {
                case "XButton1":return L.Side1; case "XButton2":return L.Side2;
                case "MButton":case "Middle":return L.Chinese?L.MouseMiddle:"Middle"; case "RButton":case "Right":return L.Chinese?L.MouseRight:"Right";
                case "Left":return L.Chinese?L.MouseLeft:"Left"; default:return id;
            }
        }

        void RefreshRules(int index) {
            building=true; list.BeginUpdate();
            try {
                list.Items.Clear();
                for(int i=0;i<profile.Rules.Count;i++) {
                    ListViewItem row=new ListViewItem(new string[]{"","","","",""});
                    list.Items.Add(row); row.Checked=profile.Rules[i].Included; UpdateRow(i);
                }
                if(index>=0) { list.Items[index].Selected=true; list.Items[index].Focused=true; list.Items[index].EnsureVisible(); }
            } finally { list.EndUpdate(); building=false; }
            Edit(index);
        }
        void UpdateRow(int i) {
            Settings s=profile.Rules[i]; ListViewItem row=list.Items[i];
            row.Text=DeviceName(s.InputDevice);
            row.SubItems[1].Text=ShortKey(s.Trigger)+" → "+ShortKey(s.Target);
            row.SubItems[2].Text=s.ToggleMode ? L.Toggle : L.Hold;
            row.SubItems[3].Text=s.IntervalMs+" ms";
            row.SubItems[4].Text=s.Included ? L.Idle : L.Unchecked;
            row.ToolTipText=row.Text+"    "+row.SubItems[1].Text+"    "+s.IntervalMs+" ms";
        }
        void Edit(int index) {
            StopCapture(); selected=index; loading=true;
            try {
                foreach(Control c in new Control[]{device,key,target,hold,toggleMode,interval,duration,limit,suppress,record,remove}) c.Enabled=index>=0;
                if(index<0) {
                    device.SelectedIndex=-1; key.Items.Clear();target.Items.Clear();rate.Text="";
                    copy.Enabled=false;hold.Checked=toggleMode.Checked=false;
                    interval.Value=50;duration.Maximum=49;duration.Value=16;limit.Value=0;suppress.Checked=false;
                    return;
                }
                Settings s=profile.Rules[index];
                LoadDevices(s.InputDevice); LoadKeys(s.Trigger,s.Output);
                hold.Checked=!s.ToggleMode;toggleMode.Checked=s.ToggleMode;
                interval.Value=s.IntervalMs; duration.Maximum=Math.Min(1000,s.IntervalMs-1);
                duration.Value=s.PressMs; limit.Value=s.Limit; suppress.Checked=s.SuppressTrigger; Speed();
            } finally { loading=false; }
        }
        void Speed() {
            rate.Text=(1000m/interval.Value).ToString("0.#")+L.PerSecond;
            UpdateCopy();
        }
        int OtherPad() {
            int id=Gamepads.SourceIndex(DeviceId);
            for(int i=0;i<4;i++) if(online[i]&&i!=id) return i;
            return id==0?1:0;
        }
        void UpdateCopy() {
            copy.Enabled=selected>=0&&Gamepads.IsSource(DeviceId);
            copy.Text=copy.Enabled?L.CopyTo+(OtherPad()+1):L.CopyPad;
        }
        void Changed(object sender,EventArgs e) { if(!loading) ApplyEditor(); }
        void InvalidateRun() {
            StopPendingEnable();
            StopCapture();
            if(!broken) warning=null;
            if(router.Enabled) { router.Pause(); Flash(L.Changed); }
            dirty=true; applied=false;
        }
        void ApplyEditor() {
            if(loading || selected<0) return;
            InvalidateRun();
            loading=true; duration.Maximum=Math.Min(1000,interval.Value-1); loading=false;
            Settings s=profile.Rules[selected];
            s.InputDevice=DeviceId; s.Trigger=Id(key); s.Output=Id(target); s.ToggleMode=toggleMode.Checked;
            s.IntervalMs=(int)interval.Value; s.PressMs=(int)duration.Value; s.Limit=(int)limit.Value; s.SuppressTrigger=suppress.Checked;
            UpdateRow(selected); Speed();
        }
        void NewRule() {
            string source=selected<0 ? "XInput:0" : DeviceId;
            Settings s=new Settings {InputDevice=source};
            if(Gamepads.IsSource(source)) {
                s.Output="Pad:Same"; s.Trigger="Pad:A";
                foreach(string name in Gamepads.Keys) {
                    if(!profile.Rules.Exists(r=>r.InputDevice==source && r.Trigger=="Pad:"+name)) { s.Trigger="Pad:"+name; break; }
                }
            } else if(source=="Keyboard") s.Trigger="VK:32";
            else if(profile.Rules.Exists(r=>r.Trigger=="XButton1")) s.Trigger="XButton2";
            InvalidateRun(); profile.Rules.Add(s); RefreshRules(profile.Rules.Count-1);
        }
        void Duplicate() {
            if(selected<0 || !Gamepads.IsSource(DeviceId)) { warning=L.SelectPad; return; }
            int dest=OtherPad();
            Settings s=profile.Rules[selected].Copy(); s.InputDevice="XInput:"+dest;
            int existing=profile.Rules.FindIndex(r=>r.InputDevice==s.InputDevice && r.Trigger==s.Trigger && r.Target==s.Target);
            if(existing>=0) { RefreshRules(existing); Flash(L.Duplicate); return; }
            InvalidateRun(); profile.Rules.Add(s); RefreshRules(profile.Rules.Count-1);
            Flash(L.Copied+(dest+1));
        }
        void DeleteSelected() {
            if(selected<0) return;
            InvalidateRun(); profile.Rules.RemoveAt(selected); RefreshRules(Math.Min(selected,profile.Rules.Count-1));
        }
        void SelectAll() {
            bool check=profile.Rules.Exists(r=>!r.Included);
            foreach(ListViewItem row in list.Items) row.Checked=check;
            RefreshStatus();
        }
        void Rescan() {
            Scan(); loading=true; string id=DeviceId; LoadDevices(id); loading=false;
            if(selected<0)device.SelectedIndex=-1;
            Flash(L.Refreshed); RefreshStatus();
        }

        void SaveCore() {
            if(broken) throw new InvalidOperationException(L.Corrupt);
            profile.Save(settingsPath); dirty=false;
        }
        void Save() {
            try { SaveCore(); Flash(L.Saved); }
            catch(Exception ex) { warning=ex.Message; }
            RefreshStatus();
        }
        void ArmRules() {
            router.Arm(profile); applied=true; warning=flash=null;
            Scan(); loading=true;
            try { string id=DeviceId; LoadDevices(id); } finally { loading=false; }
        }
        async void InstallAndRetry() {
            applied=false;warning=flash=null;
            var driver=new DriverSetup();
            var stop=new System.Threading.CancellationTokenSource();
            setup=driver;setupStop=stop;
            enable.Enabled=false;RefreshStatus();
            try {
                // No hooks or UI work on the setup thread. Retry the original
                // request once, only if the user hasn't stopped or changed it.
                SetupResult result=await Task.Run(()=>driver.Ensure(stop.Token));
                if(released||stop.IsCancellationRequested)return;
                if(result==SetupResult.Ready)ArmRules();
                else if(result==SetupResult.Restart)warning=L.DriverRestart;
                else if(result==SetupResult.Cancelled)Flash(L.DriverCancelled);
                else warning=L.SetupUnavailable;
            } catch(Exception ex) {
                if(!released&&!stop.IsCancellationRequested)warning=ex.Message;
            } finally {
                setupStop=null;setup=null;stop.Dispose();
                if(!released){enable.Enabled=true;RefreshStatus();}
            }
        }
        void Toggle() {
            if(setup!=null)return;
            if(router.Enabled) { StopAll(); return; }
            StopCapture();
            try {
                if(!preview && (mouseHook==IntPtr.Zero || keyboardHook==IntPtr.Zero) && profile.Rules.Exists(r=>r.Included && !Gamepads.IsSource(r.InputDevice)))
                    throw new InvalidOperationException(L.HookError);
                SaveCore();
                try { ArmRules(); }
                catch(MissingBusException) {
                    if(preview)throw;
                    InstallAndRetry();
                }
            } catch(Exception ex) { warning=ex.Message; }
            if(!released)RefreshStatus();
        }
        void StopAll() {
            StopPendingEnable();
            StopCapture(); router.Pause(); Flash(L.Stopped);
            RefreshStatus();
        }
        void HelpPads() {
            MessageBox.Show(this,
                L.Help1+
                L.Help2+
                L.Help3+"\n\n"+L.DriverHelp,
                L.GamepadHelp,MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        void StopCapture() { recording=false; captureTimer.Stop(); record.Symbol="scan";record.Text=L.Detect;record.Active=false; }
        void StartCapture() {
            StopPendingEnable();
            if(recording) { StopCapture(); return; }
            if(selected<0) return;
            router.Pause(); warning=null;
            int i=Gamepads.SourceIndex(DeviceId);
            if(i>=0) {
                if(MultiRouter.IsVirtual(i,router.View()) || !Gamepads.Read(i,out captureBase)) { Flash(L.NoPad); return; }
                captureTimer.Start();
            }
            deadline=DateTime.UtcNow.AddSeconds(8); recording=true; record.Symbol="cancel";record.Text=L.Cancel;record.Active=true;
            RefreshStatus();
        }
        void CapturePad() {
            int i=Gamepads.SourceIndex(DeviceId); PadReport pad;
            if(!recording || !Gamepads.Read(i,out pad)) { StopCapture(); return; }
            string pressed=Gamepads.FirstNewPress(captureBase,pad); captureBase=pad;
            if(pressed!=null) Captured(pressed);
        }
        void Captured(string id) {
            StopCapture();
            if(!HasKey(id)) key.Items.Add(new Choice(id,ShortKey(id)));
            Choose(key,id); Flash(L.Detected+ShortKey(id));
        }
        bool HandleKey(string id,bool down) {
            if(releaseKey==id) { if(!down) releaseKey=null; return true; }
            if(!recording) return router.Input(id,down);
            if(!down) return false;
            if(id=="VK:27") { StopCapture(); Flash(L.Canceled); return true; }
            if(DeviceId=="Mouse" && !id.StartsWith("VK:") && id!="LButton") { releaseKey=id; Captured(id); return true; }
            if(DeviceId=="Keyboard" && id.StartsWith("VK:")) {
                int vk=int.Parse(id.Substring(3));
                if(vk==119 || vk==123 || vk==91 || vk==92 || (vk>=160 && vk<=165) || (vk>=16 && vk<=18)) return false;
                releaseKey=id; Captured(id); return true;
            }
            return false;
        }
        void InstallHooks() {
            IntPtr module=Native.GetModuleHandle(null);
            mouseHook=Native.SetWindowsHookEx(14,mouseProc,module,0);
            keyboardHook=Native.SetWindowsHookEx(13,keyboardProc,module,0);
            Native.WTSRegisterSessionNotification(Handle,0);
            bool f8=Native.RegisterHotKey(Handle,8,0x4000,119),f12=Native.RegisterHotKey(Handle,12,0x4000,123);
            if(!f8 || !f12) warning=L.HotkeyError;
        }
        IntPtr MouseHook(int code,IntPtr w,IntPtr l) {
            if(code>=0 && w.ToInt32()!=0x200) {
                Native.MouseHookData data=(Native.MouseHookData)Marshal.PtrToStructure(l,typeof(Native.MouseHookData));
                bool down; string id=Native.MouseKey(w.ToInt32(),data.mouseData,out down);
                if(id!=null && data.extra.ToUInt64()!=Native.Marker && HandleKey(id,down)) return new IntPtr(1);
            }
            return Native.CallNextHookEx(mouseHook,code,w,l);
        }
        IntPtr KeyboardHook(int code,IntPtr w,IntPtr l) {
            if(code>=0) {
                Native.KeyboardHookData data=(Native.KeyboardHookData)Marshal.PtrToStructure(l,typeof(Native.KeyboardHookData));
                bool down=w.ToInt32()==0x100 || w.ToInt32()==0x104;
                if(data.extra.ToUInt64()!=Native.Marker && HandleKey(Native.KeyboardKey(data.vkCode),down)) return new IntPtr(1);
            }
            return Native.CallNextHookEx(keyboardHook,code,w,l);
        }
        protected override void WndProc(ref Message m) {
            if(ready && m.Msg==0x312) {
                if(m.WParam.ToInt32()==12) StopAll();
                else if(m.WParam.ToInt32()==8) Toggle();
            }
            if(ready && ((m.Msg==0x2B1 && m.WParam.ToInt32()==7) || (m.Msg==0x218 && m.WParam.ToInt32()==4))) StopAll();
            base.WndProc(ref m);
        }

        void RefreshStatus() {
            if(recording && DateTime.UtcNow>=deadline) { StopCapture(); Flash(L.TimedOut); }
            if(DateTime.UtcNow>=nextScan && !device.DroppedDown && !recording) {
                bool[] before=(bool[])online.Clone(); Scan();
                for(int i=0;i<4;i++) if(before[i]!=online[i]) {
                    loading=true; string id=DeviceId; LoadDevices(id); if(selected<0)device.SelectedIndex=-1; loading=false; break;
                }
            }
            RoutingView view=router.View();
            List<string> routes=new List<string>(),live=new List<string>();
            for(int i=0;i<4;i++) {
                if(view.Outputs[i]>=0)
                    routes.Add(L.Pad+(i+1)+L.ToVirtual+(view.Outputs[i]+1)+(view.Lost[i] ? L.Disconnected : ""));
                if(online[i] && !MultiRouter.IsVirtual(i,view)) {
                    PadReport p;
                    if(Gamepads.Read(i,out p)) live.Add("#"+(i+1)+"  "+Gamepads.PressedLabels(p));
                }
            }
            mapping.Text=routes.Count==0 ? live.Count==0 ? L.NoPad : L.ConnectedPrefix+live.Count+L.ConnectedSuffix : string.Join("　　 ",routes.ToArray());
            monitor.Visible=live.Count>0;
            monitor.Text=string.Join("　　 ",live.ToArray());
            mapping.Top=Ui.U(monitor.Visible?5:16);
            int checkedCount=0;
            for(int i=0;i<profile.Rules.Count;i++) {
                Settings s=profile.Rules[i]; RuleView r; int id=Gamepads.SourceIndex(s.InputDevice);
                if(s.Included) checkedCount++;
                string state=!s.Included ? L.Off : id>=0 && (!online[id] || view.Lost[id]) ? L.Offline : L.Idle;
                if(applied && view.Rows.TryGetValue(i,out r)) {
                    if(r.Error!=null) state=L.OutputError;
                    else if(r.Armed) state=(r.Active ? L.Repeating : L.Ready)+r.Count;
                    else if(r.Total>0 && (id<0 || !view.Lost[id])) state=L.Inactive+r.Total;
                }
                if(list.Items[i].SubItems[4].Text!=state) list.Items[i].SubItems[4].Text=state;
            }
            int total=profile.Rules.Count;
            summary.Text=checkedCount+" / "+total;
            list.All.Enabled=total>0;
            list.All.CheckState=checkedCount==0?CheckState.Unchecked:checkedCount==total?CheckState.Checked:CheckState.Indeterminate;
            save.Text=dirty?L.SaveDirty:L.Save;save.Active=dirty;
            UpdateCopy();
            badge.Text=view.Enabled ? view.ActiveCount==0?L.Enabled:view.ActiveCount+L.ActiveCount : L.Paused;
            badge.ForeColor=view.Enabled?Ui.Green:Ui.Muted;
            enable.Symbol=view.Enabled?"pause":"play"; enable.Active=view.Enabled;
            enable.Text=view.Enabled?L.Pause:L.Enable;
            string message=setup!=null&&!setupStop.IsCancellationRequested?L.DriverStatus(setup.Stage):
                recording?L.AwaitingTrigger:
                (warning??(view.Enabled?view.Notice:null)??(DateTime.UtcNow<flashEnd?flash:null));
            hint.Visible=message!=null;badge.Visible=message==null;
            if(message!=null) {
                hint.Text=message;hint.ForeColor=recording?Ui.Accent:warning!=null||view.Enabled&&view.Notice!=null?Ui.Red:Ui.Muted;
                Tip(hint,message);
            }
            if(!preview) tray.Text=WindowTitle+" · "+badge.Text;
        }
        void ClosingWindow(object sender,FormClosingEventArgs e) {
            if(preview) return;
            StopPendingEnable();router.Pause();
            if(dirty && !broken) {
                var result=MessageBox.Show(this,L.SavePrompt,L.Exit,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
                if(result==DialogResult.Cancel) { e.Cancel=true; return; }
                if(result==DialogResult.Yes) try { SaveCore(); } catch(Exception ex) { warning=ex.Message; e.Cancel=true; }
            }
        }
        bool released;
        protected override void Dispose(bool disposing) {
            if(disposing && !released) {
                released=true; ready=false;StopPendingEnable();
                refresh.Dispose(); captureTimer.Dispose();
                if(mouseHook!=IntPtr.Zero) Native.UnhookWindowsHookEx(mouseHook);
                if(keyboardHook!=IntPtr.Zero) Native.UnhookWindowsHookEx(keyboardHook);
                if(!preview && IsHandleCreated) {
                    Native.UnregisterHotKey(Handle,8); Native.UnregisterHotKey(Handle,12); Native.WTSUnRegisterSessionNotification(Handle);
                }
                router.Dispose(); tray.Visible=false; tray.Dispose(); tips.Dispose();trayIcon.Dispose();appIcon.Dispose();
            }
            base.Dispose(disposing);
        }
        internal static void CheckLayout(string path) {
            try {
                using(MainForm form=new MainForm(true)) {
                    form.Opacity=0; form.ShowInTaskbar=false; form.Show(); Application.DoEvents();
                    if(form.broken) throw new Exception(form.warning);
                    if(form.dirty) throw new Exception("An unchanged profile was marked dirty on startup.");
                    form.RefreshStatus();form.Snapshot(path+".start.png");
                    bool original=L.Chinese;
                    bool changed=form.dirty;string source=form.DeviceId;
                    form.language.PerformClick();Application.DoEvents();
                    if(L.Chinese==original||form.DeviceId!=source||form.dirty!=changed||form.language.Text!=L.Language||
                        form.hold.Text!=L.Hold||form.list.All.Text!=L.Device||form.list.Columns[1].Text!=L.Mapping||
                        form.tips.GetToolTip(form.enable)!=L.EnableTip||form.enable.Text!=L.Enable)
                        throw new Exception("Live language switch failed.");
                    form.Snapshot(path+".switched.png");form.language.PerformClick();Application.DoEvents();
                    if(L.Chinese!=original||form.DeviceId!=source||form.dirty!=changed)throw new Exception("Language round trip failed.");
                    if(form.appIcon.Width!=Ui.U(32)||form.trayIcon.Width!=Ui.U(16))
                        throw new Exception("Unexpected runtime icon sizes.");
                    form.setup=new DriverSetup();
                    form.setupStop=new System.Threading.CancellationTokenSource();
                    form.StopAll();
                    if(!form.setupStop.IsCancellationRequested)throw new Exception("Stop did not cancel pending enable.");
                    form.setupStop.Dispose();
                    form.setupStop=new System.Threading.CancellationTokenSource();
                    form.NewRule(); form.RefreshStatus();
                    if(!form.setupStop.IsCancellationRequested)throw new Exception("Edit did not cancel pending enable.");
                    form.setupStop.Dispose();form.setupStop=null;form.setup=null;
                    if(form.profile.Rules.Count<1) throw new Exception("Adding row failed.");
                    form.device.SelectedIndex=0;
                    Choose(form.key,"Pad:RB"); Choose(form.target,"Pad:Same");
                    form.copy.PerformClick(); form.RefreshStatus();
                    if(!form.dirty) throw new Exception("An edited profile was not marked dirty.");
                    if(form.DeviceId=="XInput:0" || Id(form.key)!="Pad:RB") throw new Exception("Copy to different input failed.");
                    string xml=Path.ChangeExtension(path,"xml");
                    form.profile.Save(xml);
                    Profiles loaded=Profiles.Load(xml);
                    if(loaded.Rules.Count!=form.profile.Rules.Count || loaded.Rules[loaded.Rules.Count-1].Trigger!="Pad:RB") throw new Exception("Rule list save/reload failed.");
                    form.language.PerformClick();
                    if(!form.dirty||Id(form.key)!="Pad:RB"||form.profile.Rules.Count!=loaded.Rules.Count)
                        throw new Exception("Language change lost an unsaved edit.");
                    form.language.PerformClick();
                    form.flash=null;form.dirty=false;form.RefreshStatus();form.Snapshot(path);
                    form.language.PerformClick();form.Snapshot(path+".other.png");form.language.PerformClick();
                    form.SelectAll();
                    if(form.profile.Rules.Exists(r=>r.Included))throw new Exception("Clear selection failed");
                    form.SelectAll();
                    if(form.profile.Rules.Exists(r=>!r.Included))throw new Exception("Select all failed");
                    form.list.Items[0].Checked=false;form.RefreshStatus();
                    if(form.list.All.CheckState!=CheckState.Indeterminate||form.profile.Rules[0].Included) throw new Exception("Partial check failed.");
                    form.toggleMode.PerformClick();
                    if(!form.profile.Rules[form.selected].ToggleMode||form.hold.Checked)throw new Exception("Toggle button failed.");
                    form.hold.PerformClick();
                    if(form.profile.Rules[form.selected].ToggleMode||form.toggleMode.Checked)throw new Exception("Hold button failed.");
                    form.suppress.Checked=false;
                    form.limit.Focus();form.limit.Text="12";form.interval.Focus(); Application.DoEvents();
                    if(form.profile.Rules[form.selected].Limit!=12||form.profile.Rules[form.selected].SuppressTrigger)throw new Exception("Count field or suppress switch failed.");
                    form.limit.Focus();form.limit.Text="0";form.interval.Focus();Application.DoEvents();
                    if(form.limit.Value!=0||form.limit.Text!=L.Unlimited)throw new Exception("Unlimited display failed: "+form.limit.Text);
                    form.interval.Value=10;
                    if(form.duration.Value>9) throw new Exception("Duration not clamped.");
                    Choose(form.device,"Mouse");Choose(form.key,"XButton2");Choose(form.target,"Left");
                    if(form.copy.Enabled||form.profile.Rules[form.selected].Trigger!="XButton2") throw new Exception("Mouse editor failed.");
                    form.onTop.PerformClick();form.RefreshStatus();form.Snapshot(path+".mouse.png");
                    form.remove.PerformClick(); form.RefreshStatus();
                    if(form.profile.Rules.Count!=loaded.Rules.Count-1) throw new Exception("Rule delete failed.");
                    while(form.profile.Rules.Count>0)form.DeleteSelected();
                    form.RefreshStatus();
                    if(form.remove.Enabled||form.copy.Enabled||form.device.Enabled||form.list.All.Enabled)throw new Exception("Empty list checks failed.");
                    form.NewRule();form.RefreshStatus();
                    if(form.selected!=0||!form.device.Enabled||form.copy.Text!=L.CopyTo+(form.OtherPad()+1))throw new Exception("New rule from empty state failed.");
                }
                File.WriteAllText(path+".txt","PASS ("+(L.Chinese?"zh-CN":"en")+"): pending setup stop/edit, live language switch, draft preserved, runtime icons, add, device-specific copy, XML reload, select all/none/partial, hold/toggle, suppress, 12/0 count, timing clamp, mouse shortcut, delete, empty list, reset and layout render.");
            } catch(Exception ex) { File.WriteAllText(path+".txt","FAIL: "+ex); Environment.ExitCode=1; }
        }
        void Snapshot(string path) {
            Application.DoEvents();
            using(Bitmap img=new Bitmap(Width,Height)) { DrawToBitmap(img,new Rectangle(0,0,Width,Height));img.Save(path); }
        }
    }
}
