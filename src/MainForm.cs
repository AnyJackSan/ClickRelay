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
        public const string WindowTitle="ClickRelay  v0.3.6";
        readonly string mergePath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"merge-pads.txt");
        readonly string settingsPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.xml");
        readonly MultiRouter router=new MultiRouter();
        readonly bool preview;
        readonly Native.HookProc mouseProc,keyboardProc;
        IntPtr mouseHook,keyboardHook;
        readonly RuleList list=new RuleList();
        readonly ComboBox device=new ComboBox();
        readonly ComboBox desktopKey=new ComboBox(),desktopTarget=new ComboBox();
        readonly ComboBox padKey=new ComboBox(),padTarget=new ComboBox();
        ComboBox key,target;
        int virtualMask,deviceChoices=-1;
        readonly NumericUpDown interval=new NumericUpDown(),duration=new NumericUpDown();
        readonly CountBox limit=new CountBox();
        readonly Command language=new Command();
        readonly List<Action> translations=new List<Action>();
        void Bind(Action render) { translations.Add(render);render(); }
        readonly Slide suppress=new Slide();
        readonly Slide merge=new Slide();
        readonly ModeChoice mapMode=new ModeChoice(),hold=new ModeChoice(),toggleMode=new ModeChoice();
        readonly ToolTip tips=new ToolTip { InitialDelay=550,ReshowDelay=150,AutoPopDelay=5500,ShowAlways=true };
        readonly Command recordOutput=new Command(),record=new Command(),enable=new Command(),onTop=new Command(),copy=new Command(),remove=new Command(),save=new Command();
        readonly Label badge=new Label(),hint=new Label(),mapping=new Label(),monitor=new Label(),rate=new Label(),summary=new Label();
        readonly TestSurface test=new TestSurface();
        readonly HashSet<uint> testKeys=new HashSet<uint>();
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
        bool loading,building,recording,outputCapture,dirty,broken,ready,applied;
        const string DesktopDevice="Desktop";
        int selected=-1;
        bool aDown,shortcutA;
        Panel editor;
        Label editorTitle;
        Settings draft;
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
            loading=true; LayoutControls(); Scan(); loading=false;
            OpenDesktopEditor();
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
            if(c.AccessibleName!=s)c.AccessibleName=s;
        }
        Command Btn(Control p,string symbol,string text,int x,int y,int w,int h,Action action,Command b=null) {
            b=b??new Command();b.Text=text;b.Symbol=symbol;b.Font=Ui.Body;
            b.Click+=delegate{action();};
            return Put(p,b,x,y,w,h);
        }
        void Box(Control p,ComboBox c,int x,int y,int w,string name,ComboBox other=null) {
            Surface s=Put(p,new Surface(true),x,y,w,32);
            SetupBox(s,c,w,name);
            if(other!=null) {
                other.Visible=false;
                SetupBox(s,other,w,name);
            }
        }
        void SetupBox(Surface s,ComboBox c,int w,string name) {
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
            editor=p=Put(this,new Surface(),496,66,334,340);
            editorTitle=TextAt(p,()=>L.Editor,15,10,120,35,Ui.Title);
            rate.Font=Ui.Bold;rate.TextAlign=ContentAlignment.MiddleRight; rate.ForeColor=Ui.Accent;
            Put(p,rate,150,10,167,35);
            TextAt(p,()=>L.Device,15,55,62,32); Box(p,device,84,55,233,L.InputDevice);
            key=desktopKey; target=desktopTarget;
            TextAt(p,()=>L.Trigger,15,96,66,32); Box(p,key,84,96,143,L.Trigger,padKey);
            Btn(p,"scan",L.Detect,233,95,85,34,()=>StartCapture(false),record);

            TextAt(p,()=>L.Output,15,137,66,32);Box(p,target,84,137,143,L.Output,padTarget);
            Btn(p,"keyboard",L.Keyboard,233,136,85,34,()=>StartCapture(true),recordOutput);
            TextAt(p,()=>L.Mode,15,178,66,34);
            Panel segment=Put(p,new Panel{BackColor=Ui.Soft},84,178,233,34);

            Put(segment,hold,2,2,76,30);Put(segment,toggleMode,78,2,77,30);Put(segment,mapMode,155,2,76,30);

            Number(p,interval,16,93,10,10000,()=>L.IntervalMs);
            Number(p,duration,120,93,1,1000,()=>L.PressMs);
            Number(p,limit,224,93,0,10000000,()=>L.Count);

            Put(p,suppress,16,294,200,30);
            p=Put(this,new Surface(),16,418,814,58);
            Command rescan=Btn(p,"refresh",L.Refresh,10,11,112,36,Rescan);
            mapping.ForeColor=Ui.Ink;mapping.Font=Ui.Bold;mapping.AutoEllipsis=true;
            mapping.TextAlign=ContentAlignment.MiddleLeft;monitor.TextAlign=ContentAlignment.MiddleLeft;
            monitor.ForeColor=Ui.Muted;monitor.Font=Ui.Small;monitor.AutoEllipsis=true;
            Put(p,mapping,137,5,310,25);Put(p,monitor,137,29,310,23);
            Put(p,merge,452,14,150,30);
            try { merge.Checked=File.Exists(mergePath) && File.ReadAllText(mergePath).Trim()=="on"; }
            catch(Exception ex) { warning=L.LoadError+ex.Message; }
            merge.CheckedChanged+=delegate {
                StopAll();
                if(!preview) {
                    try { File.WriteAllText(mergePath,merge.Checked?"on":"off"); }
                    catch(Exception ex) { warning=ex.Message; }
                }
            };
            Put(p,test,608,10,194,38);
            Bind(delegate {
                stop.Text=L.Stop;onTop.Text=L.Pin;add.Text=L.Add;rescan.Text=L.Refresh;
                merge.Text=L.MergePads;Tip(merge,L.Help2.Trim());
                language.Text=L.Language;recordOutput.Text=L.Keyboard;recordOutput.Font=Ui.Small;mapMode.Text=L.Map;hold.Text=L.Hold;toggleMode.Text=L.Toggle;suppress.Text=L.Block;
                Tip(enable,L.EnableTip);Tip(stop,L.StopTip);Tip(onTop,L.PinTip);Tip(save,L.SaveTip);
                Tip(language,L.LangTip);Tip(help,L.GamepadHelp);Tip(remove,L.Delete);Tip(list.All,L.SelectAll);
                Tip(record,L.DetectTip);Tip(recordOutput,L.OutputTip);Tip(mapMode,L.MapTip);Tip(hold,L.HoldTip);Tip(toggleMode,L.ToggleTip);
                Tip(limit,L.CountTip);Tip(duration,L.PressTip);Tip(rescan,L.RefreshTip);Tip(test,L.TestTip);
                device.AccessibleName=L.InputDevice;desktopKey.AccessibleName=padKey.AccessibleName=L.Trigger;
                desktopTarget.AccessibleName=padTarget.AccessibleName=L.Output;
                list.Relabel();limit.Relabel();test.Invalidate();
            });
            BuildKeyChoices();
            list.SelectedIndexChanged+=delegate {
                if(building || released) return;
                // A normal row switch briefly has no selection. Do not disable and
                // re-enable every field between the two native notifications.
                if(list.SelectedIndices.Count==0) {
                    BeginInvoke((Action)delegate {
                        if(!released && !building && list.SelectedIndices.Count==0) SyncSelection();
                    });
                } else SyncSelection();
            };
            list.ItemCheck+=delegate(object sender,ItemCheckEventArgs e) {
                if(building||profile.Rules[e.Index].Included==(e.NewValue==CheckState.Checked)) return;
                InvalidateRun(); profile.Rules[e.Index].Included=e.NewValue==CheckState.Checked;
                UpdateRow(e.Index);
            };
            device.SelectedIndexChanged+=delegate {
                if(loading || (selected<0 && draft==null)) return;
                StopCapture();
                Settings current=draft??profile.Rules[selected];
                bool both=Gamepads.IsSource(current.InputDevice) && Gamepads.IsSource(DeviceId);
                loading=true;
                try {
                    string trigger=both ? current.Trigger : null;
                    if(!both && Gamepads.IsSource(DeviceId)) {
                        foreach(string name in Gamepads.Keys) {
                            if(!profile.Rules.Exists(r=>r.InputDevice==DeviceId && r.Trigger=="Pad:"+name)) {
                                trigger="Pad:"+name; break;
                            }
                        }
                    }
                    LoadKeys(trigger,both || KeyboardKeys.Supports(current.Output) ? current.Output : null);
                } finally { loading=false; }
                ApplyEditor();
            };
            foreach(ComboBox picker in new[]{desktopKey,desktopTarget,padKey,padTarget})
                picker.SelectedIndexChanged+=delegate(object sender,EventArgs e) {
                    if(sender==key || sender==target) Changed(sender,e);
                };
            hold.CheckedChanged+=ModeChanged;
            toggleMode.CheckedChanged+=ModeChanged; mapMode.CheckedChanged+=ModeChanged;
            interval.ValueChanged+=Changed; duration.ValueChanged+=Changed; limit.ValueChanged+=Changed; suppress.CheckedChanged+=Changed;

        }
        void SwitchLanguage() {
            L.Chinese=!L.Chinese;
            flash=null;warning=broken?L.Corrupt:null;
            StopCapture();
            SuspendLayout();
            try {
                loading=true;
                try {
                    foreach(Action render in translations)render();
                    BuildKeyChoices();
                    deviceChoices=-1;
                } finally { loading=false; }
                // Relabel the existing rows without discarding a multi-selection.
                list.BeginUpdate();
                try { for(int i=0;i<profile.Rules.Count;i++) UpdateRow(i); }
                finally { list.EndUpdate(); }
                Edit(selected);
                SyncSelection();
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
            if(id!=null && Id(box)==id) return;
            for(int i=0;i<box.Items.Count;i++) if(((Choice)box.Items[i]).Key==id) { box.SelectedIndex=i; return; }
            if(box.Items.Count>0 && box.SelectedIndex!=0) box.SelectedIndex=0;
        }
        void Scan() {
            RoutingView view=router.View();
            virtualMask=0;
            for(int i=0;i<4;i++) {
                if(MultiRouter.IsVirtual(i,view)) virtualMask|=1<<i;
                PadReport p; online[i]=(virtualMask&(1<<i))==0 && Gamepads.Read(i,out p);
            }
            nextScan=DateTime.UtcNow.AddSeconds(2);
        }
        void LoadDevices(string want) {
            // A selection change should not poll hardware or lock the router.
            int index=Gamepads.SourceIndex(want);
            int hidden=index<0?virtualMask:virtualMask & ~(1<<index);
            int stamp=hidden | (virtualMask<<4);
            for(int i=0;i<4;i++) if(online[i]) stamp|=1<<(8+i);
            if(stamp!=deviceChoices) {
                device.BeginUpdate();
                try {
                    device.Items.Clear();
                    device.Items.Add(new Choice(DesktopDevice,L.DesktopDevice));
                    for(int i=0;i<4;i++) {
                        if((hidden&(1<<i))!=0) continue;
                        string state=(virtualMask&(1<<i))!=0 ? L.Unavailable : online[i] ? L.Connected : L.Offline;
                        device.Items.Add(new Choice("XInput:"+i,L.Pad+(i+1)+"  ·  "+state));
                    }
                    deviceChoices=stamp;
                } finally { device.EndUpdate(); }
            }
            Choose(device,index>=0?want:DesktopDevice);
        }
        static void SetChoices(ComboBox box,List<Choice> choices) {
            box.BeginUpdate();
            try {
                box.Items.Clear();
                box.Items.AddRange(choices.ToArray());
            } finally { box.EndUpdate(); }
        }
        // Keep both native picker pairs alive. Replacing hundreds of native
        // combo items on every selection stalls the UI even with BeginUpdate.
        void BuildKeyChoices() {
            var mouseKeys=new List<Choice> { new Choice("XButton1",L.Side1Back),new Choice("XButton2",L.Side2Forward),
                new Choice("MButton",L.MouseMiddle),new Choice("RButton",L.MouseRight) };
            var common=new List<Choice> { new Choice("Left",L.MouseLeft),new Choice("Right",L.MouseRight),new Choice("Middle",L.MouseMiddle) };
            foreach(string id in KeyboardKeys.All) {
                string label=KeyboardKeys.Label(id);
                mouseKeys.Add(new Choice(id,label));
                common.Add(new Choice(id,L.KeyPrefix+label));
            }
            var padKeys=new List<Choice>();
            var padOutputs=new List<Choice>{new Choice("Pad:Same",L.SameButton)};
            foreach(string button in Gamepads.Keys) {
                string name="Pad:"+button;
                string label=CompactKey(name);
                padKeys.Add(new Choice(name,label));
                padOutputs.Add(new Choice(name,L.PadPrefix+(button=="Start"||button=="Back"?button:label)));
            }
            padOutputs.AddRange(common);
            SetChoices(desktopKey,mouseKeys); SetChoices(desktopTarget,common);
            SetChoices(padKey,padKeys); SetChoices(padTarget,padOutputs);
        }
        void LoadKeys(string trigger,string output) {
            bool pad=Gamepads.IsSource(DeviceId);
            ComboBox oldKey=key,oldTarget=target;
            key=pad?padKey:desktopKey; target=pad?padTarget:desktopTarget;
            if(!pad && trigger!=null && trigger.StartsWith("VK:") && !HasKey(trigger))
                key.Items.Add(new Choice(trigger,ShortKey(trigger)));
            Choose(key,trigger); Choose(target,output);
            if(key!=oldKey) {
                // Show the prepared fields before hiding their siblings.
                key.Visible=target.Visible=true;
                oldKey.Visible=oldTarget.Visible=false;
            }
            Tip(suppress,pad?L.BlockPadTip:L.BlockInputTip);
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
            if(id.StartsWith("VK:")) return KeyboardKeys.Label(id);
            switch(id) {
                case "XButton1":return L.Side1; case "XButton2":return L.Side2;
                case "MButton":case "Middle":return L.Chinese?L.MouseMiddle:"Middle"; case "RButton":case "Right":return L.Chinese?L.MouseRight:"Right";
                case "Left":return L.Chinese?L.MouseLeft:"Left"; default:return id;
            }
        }

        // Desktop is a picker option only. Each stored rule keeps its original
        // Mouse/Keyboard source so the router and existing profiles stay compatible.
        void OpenDesktopEditor() {
            int index=profile.Rules.FindIndex(s=>!Gamepads.IsSource(s.InputDevice));
            // A pad-only profile gets an editable draft, not another active binding.
            draft=!broken && index<0 ? new Settings {InputDevice="Mouse"} : null;
            RefreshRules(index);
        }
        void RefreshRules(int index) {
            building=true; list.BeginUpdate();
            try {
                list.Items.Clear();
                for(int i=0;i<profile.Rules.Count;i++) {
                    ListViewItem row=new ListViewItem(new string[]{"","","","",""});
                    row.Checked=profile.Rules[i].Included; FillRow(row,profile.Rules[i]); list.Items.Add(row);
                }
                if(index>=0) { list.Items[index].Selected=true; list.Items[index].Focused=true; list.Items[index].EnsureVisible(); }
            } finally { list.EndUpdate(); building=false; }
            Edit(index);
            SyncSelection();
        }
        // Checked rows run on F8. Highlighted rows are the only deletion targets.
        void SyncSelection() {
            int count=list.SelectedIndices.Count;
            bool multi=count>1;
            if(count>0 && (selected<0 || !list.Items[selected].Selected)) Edit(list.SelectedIndices[0]);
            if(recording && count!=1 && draft==null) StopCapture();
            bool editable=count==1 || draft!=null;
            if(editor.Enabled!=editable) editor.Enabled=editable;
            remove.Enabled=count>0;
            copy.Visible=!multi;
            remove.Bounds=multi ? Ui.R(275,11,180,32) : Ui.R(421,11,34,32);
            remove.Text=multi ? L.DeleteMany(count) : "";
            Tip(remove,multi ? remove.Text : L.Delete);
            UpdateCopy();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            if(keyData!=(Keys.Control|Keys.A) || recording || device.DroppedDown || key.DroppedDown || target.DroppedDown)
                return base.ProcessCmdKey(ref msg,keyData);
            foreach(NumericUpDown box in new NumericUpDown[]{interval,duration,limit}) {
                if(box.ContainsFocus) { box.Select(0,box.Text.Length); return true; }
            }
            if(list.Items.Count==0) return true;
            list.Focus();
            if(list.SelectedIndices.Count==list.Items.Count) return true;
            building=true; list.BeginUpdate();
            try {
                foreach(ListViewItem row in list.Items) row.Selected=true;
                if(list.FocusedItem==null) list.Items[0].Focused=true;
            } finally { list.EndUpdate(); building=false; }
            SyncSelection();
            return true;
        }
        void UpdateRow(int i) {
            FillRow(list.Items[i],profile.Rules[i]);
        }
        static void FillRow(ListViewItem row,Settings s) {
            row.Text=DeviceName(s.InputDevice);
            string output=ShortKey(s.Target);
            if(Gamepads.IsSource(s.InputDevice) && KeyboardKeys.Supports(s.Target))
                output=(L.Chinese?"键盘 ":"Key ")+output;
            row.SubItems[1].Text=ShortKey(s.Trigger)+" → "+output;
            row.SubItems[2].Text=s.MapMode ? L.Map : s.ToggleMode ? L.Toggle : L.Hold;
            row.SubItems[3].Text=s.MapMode ? "—" : s.IntervalMs+" ms";
            row.SubItems[4].Text=s.Included ? L.Idle : L.Unchecked;
            row.ToolTipText=row.Text+"    "+row.SubItems[1].Text+"    "+(s.MapMode?L.Map:s.IntervalMs+" ms");
        }
        void Edit(int index) {
            if(recording) StopCapture();
            selected=index; loading=true;
            try {
                if(index>=0) draft=null;
                editorTitle.Text=draft==null?L.Editor:L.NewRule;
                if(index<0 && draft==null) {
                    device.SelectedIndex=-1; key.SelectedIndex=target.SelectedIndex=-1;rate.Text="";
                    copy.Enabled=false;mapMode.Checked=hold.Checked=toggleMode.Checked=false;
                    interval.Value=50;duration.Maximum=49;duration.Value=16;limit.Value=0;suppress.Checked=false;
                    return;
                }
                Settings s=draft??profile.Rules[index];
                LoadDevices(s.InputDevice); LoadKeys(s.Trigger,s.Output);
                hold.Checked=!s.ToggleMode&&!s.MapMode;toggleMode.Checked=s.ToggleMode;mapMode.Checked=s.MapMode;
                interval.Value=s.IntervalMs;
                int maxPress=Math.Min(1000,s.IntervalMs-1);
                if(duration.Maximum!=maxPress) duration.Maximum=maxPress;
                duration.Value=s.PressMs; limit.Value=s.Limit; suppress.Checked=s.SuppressTrigger; SetModeState(s); Speed();
            } finally { loading=false; }
        }
        void ModeChanged(object sender,EventArgs e) {
            if(!loading && ((ModeChoice)sender).Checked) ApplyEditor();
        }
        void SetModeState(Settings s) {
            interval.Enabled=duration.Enabled=limit.Enabled=!s.MapMode;
            suppress.Enabled=!s.SameKey;
            if(s.SameKey) suppress.Checked=true;
        }
        void Speed() {
            rate.Text=mapMode.Checked ? "" : (1000m/interval.Value).ToString("0.#")+L.PerSecond;
            UpdateCopy();
        }
        int OtherPad() {
            int id=Gamepads.SourceIndex(DeviceId);
            for(int i=0;i<4;i++) if(online[i]&&i!=id) return i;
            return id==0?1:0;
        }
        void UpdateCopy() {
            copy.Enabled=selected>=0 && list.SelectedIndices.Count==1 && Gamepads.IsSource(DeviceId);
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
            if(loading || (selected<0 && draft==null)) return;
            if(device.SelectedIndex<0 || key.SelectedIndex<0 || target.SelectedIndex<0) return;
            InvalidateRun();
            Settings s=draft??profile.Rules[selected];
            loading=true;
            try {
                duration.Maximum=Math.Min(1000,interval.Value-1);
                s.Trigger=Id(key);
                s.InputDevice=DeviceId==DesktopDevice ? (s.Trigger.StartsWith("VK:")?"Keyboard":"Mouse") : DeviceId;
                s.Output=Id(target); s.ToggleMode=toggleMode.Checked; s.MapMode=mapMode.Checked;
                SetModeState(s);
            } finally { loading=false; }
            s.IntervalMs=(int)interval.Value; s.PressMs=(int)duration.Value; s.Limit=(int)limit.Value; s.SuppressTrigger=suppress.Checked;
            if(draft!=null) AppendRule(s);
            else { UpdateRow(selected); Speed(); }
        }
        void AppendRule(Settings s) {
            int index=profile.Rules.Count;
            profile.Rules.Add(s);
            building=true;
            try {
                // Populate a detached row before publishing it to the list.
                var row=new ListViewItem(new string[]{"","","","",""});
                row.Checked=s.Included; FillRow(row,s);
                list.Items.Add(row);
                list.SelectedIndices.Clear();
                row.Selected=true; row.Focused=true; row.EnsureVisible();
            } finally { building=false; }
            Edit(index);
            SyncSelection();
        }
        void NewRule() {
            Settings s=new Settings {InputDevice="Mouse"};
            if(profile.Rules.Exists(r=>r.Trigger=="XButton1")) s.Trigger="XButton2";
            InvalidateRun(); AppendRule(s);
        }
        void Duplicate() {
            if(selected<0 || !Gamepads.IsSource(DeviceId)) { warning=L.SelectPad; return; }
            int dest=OtherPad();
            Settings s=profile.Rules[selected].Copy(); s.InputDevice="XInput:"+dest;
            int existing=profile.Rules.FindIndex(r=>r.InputDevice==s.InputDevice && r.Trigger==s.Trigger && r.Target==s.Target);
            if(existing>=0) {
                var row=list.Items[existing];
                list.SelectedIndices.Clear();
                row.Selected=true; row.Focused=true; row.EnsureVisible();
                Flash(L.Duplicate); return;
            }
            InvalidateRun(); AppendRule(s);
            Flash(L.Copied+(dest+1));
        }
        void DeleteSelected() {
            int count=list.SelectedIndices.Count;
            if(count==0) return;
            int[] rows=new int[count];
            list.SelectedIndices.CopyTo(rows,0);
            Array.Sort(rows);
            InvalidateRun();
            if(count==profile.Rules.Count) profile.Rules.Clear();
            else for(int i=count-1;i>=0;i--) profile.Rules.RemoveAt(rows[i]);
            if(profile.Rules.Count==0) OpenDesktopEditor();
            else RefreshRules(Math.Min(rows[0],profile.Rules.Count-1));
            RefreshStatus();
        }
        void SelectAll() {
            bool check=profile.Rules.Exists(r=>!r.Included);
            foreach(ListViewItem row in list.Items) row.Checked=check;
            RefreshStatus();
        }
        void Rescan() {
            Scan(); loading=true; string id=DeviceId; LoadDevices(id); loading=false;
            if(selected<0 && draft==null)device.SelectedIndex=-1;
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
            router.MergePads=merge.Checked;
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
            if(router.Enabled) { router.Pause(); RefreshStatus(); return; }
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
            StopCapture(); router.Stop(); applied=false; Flash(L.Stopped);
            if(!broken) warning=null;
            RefreshStatus();
        }
        void HelpPads() {
            MessageBox.Show(this,
                L.Help1+
                L.Help2+
                L.Help3+"\n\n"+L.DriverHelp,
                L.GamepadHelp,MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        void StopCapture() {
            recording=outputCapture=false; captureTimer.Stop();
            record.Symbol="scan"; record.Text=L.Detect; record.Active=false;
            recordOutput.Symbol="keyboard"; recordOutput.Text=L.Keyboard; recordOutput.Active=false;
        }
        void StartCapture(bool output) {
            StopPendingEnable();
            bool cancel=recording && outputCapture==output;
            StopCapture();
            if(cancel || (selected<0 && draft==null)) return;
            router.Pause(); warning=null; flash=null;
            int i=Gamepads.SourceIndex(DeviceId);
            if(!output && i>=0) {
                if(MultiRouter.IsVirtual(i,router.View()) || !Gamepads.Read(i,out captureBase)) { Flash(L.NoPad); return; }
                captureTimer.Start();
            }
            deadline=DateTime.UtcNow.AddSeconds(8); recording=true; outputCapture=output;
            Command action=output?recordOutput:record;
            action.Symbol="cancel";action.Text=L.Cancel;action.Active=true;
            RefreshStatus();
        }
        void CapturePad() {
            if(outputCapture) return;
            int i=Gamepads.SourceIndex(DeviceId); PadReport pad;
            if(!recording || !Gamepads.Read(i,out pad)) { StopCapture(); return; }
            string pressed=Gamepads.FirstNewPress(captureBase,pad); captureBase=pad;
            if(pressed!=null) Captured(pressed);
        }
        void Captured(string id) {
            StopCapture();
            if(!HasKey(id)) key.Items.Add(new Choice(id,ShortKey(id)));
            Choose(key,id);
            if(draft!=null) ApplyEditor();
            Flash(L.Detected+ShortKey(id));
        }
        bool HandleKey(string id,bool down) {
            if(releaseKey==id) { if(!down) releaseKey=null; return true; }
            if(!recording) return router.Input(id,down);
            if(!down) return false;
            if(id=="VK:119") { releaseKey=id; return true; }
            if(id=="VK:27") { releaseKey=id; StopCapture(); Flash(L.Canceled); return true; }
            if(outputCapture) {
                if(!KeyboardKeys.Supports(id)) return false;
                releaseKey=id; StopCapture(); Choose(target,id); Flash(L.Detected+L.KeyPrefix+ShortKey(id));
                return true;
            }
            if(DeviceId==DesktopDevice && !id.StartsWith("VK:") && id!="LButton") { releaseKey=id; Captured(id); return true; }
            if(DeviceId==DesktopDevice && id.StartsWith("VK:")) {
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
        // Our generated keys must never start another rule. While the editor
        // has focus, route them to the test panel rather than its live controls.
        // Pair releases with their original destination even after focus changes.
        bool KeyboardEvent(Native.KeyboardHookData data,bool down) {
            if(data.extra.ToUInt64()!=Native.Marker) {
                // A can itself be a blocked trigger. Keep its repeats and release
                // with the original destination even if Ctrl is released first.
                if(data.vkCode==(uint)Keys.A) {
                    if(down && !aDown) shortcutA=!recording && ModifierKeys==Keys.Control &&
                        Native.GetForegroundWindow()==Handle;
                    aDown=down;
                    if(shortcutA) {
                        if(!down) shortcutA=false;
                        return false;
                    }
                }
                return HandleKey(Native.KeyboardKey(data.vkCode),down);
            }
            return RouteTestKey(data.vkCode,down,!preview && Native.GetForegroundWindow()==Handle);
        }
        bool RouteTestKey(uint vk,bool down,bool inEditor) {
            if(!down) return testKeys.Remove(vk);
            if(!inEditor) return false;
            testKeys.Add(vk);
            test.CountOutput(Native.KeyboardKey(vk));
            return true;
        }
        IntPtr KeyboardHook(int code,IntPtr w,IntPtr l) {
            if(code>=0) {
                Native.KeyboardHookData data=(Native.KeyboardHookData)Marshal.PtrToStructure(l,typeof(Native.KeyboardHookData));
                bool down=w.ToInt32()==0x100 || w.ToInt32()==0x104;
                if(KeyboardEvent(data,down)) return new IntPtr(1);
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
                int oldMask=virtualMask;
                bool[] before=(bool[])online.Clone(); Scan();
                for(int i=0;i<4;i++) if(oldMask!=virtualMask || before[i]!=online[i]) {
                    loading=true; string id=DeviceId; LoadDevices(id); if(selected<0 && draft==null)device.SelectedIndex=-1; loading=false; break;
                }
            }
            RoutingView view=router.View();
            List<string> routes=new List<string>(),live=new List<string>();
            for(int i=0;i<4;i++) {
                if(view.Outputs[i]>=0)
                    routes.Add(L.Pad+(i+1)+(view.Merged ? L.Merged : L.ToVirtual+(view.Outputs[i]+1))+(view.Lost[i] ? L.Disconnected : ""));
                if(online[i] && !MultiRouter.IsVirtual(i,view)) {
                    PadReport p;
                    if(Gamepads.Read(i,out p)) live.Add("#"+(i+1)+"  "+Gamepads.PressedLabels(p));
                }
            }
            mapping.Text=routes.Count==0 ? live.Count==0 ? (DeviceId==DesktopDevice ? L.DesktopDevice : L.NoPad) : L.ConnectedPrefix+live.Count+L.ConnectedSuffix : string.Join("　　 ",routes.ToArray());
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
                    else if(r.Armed && s.MapMode) state=r.Active?L.Mapped:L.Ready.Trim();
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
                recording?(outputCapture?L.OutputPrompt:L.AwaitingTrigger):
                (warning??view.Notice??(DateTime.UtcNow<flashEnd?flash:null));
            hint.Visible=message!=null;badge.Visible=message==null;
            if(message!=null) {
                hint.Text=message;hint.ForeColor=recording?Ui.Accent:warning!=null||view.Notice!=null?Ui.Red:Ui.Muted;
                Tip(hint,message);
            }
            if(!preview) {
                string trayText=WindowTitle+" · "+badge.Text;
                if(tray.Text!=trayText) tray.Text=trayText;
            }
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
                    int desktop=form.profile.Rules.FindIndex(r=>!Gamepads.IsSource(r.InputDevice));
                    if(form.selected!=desktop || form.DeviceId!=DesktopDevice || form.device.SelectedIndex!=0 ||
                        !form.record.Enabled || form.copy.Enabled || form.device.Text!=L.DesktopDevice ||
                        ((desktop<0)!=(form.draft!=null)))
                        throw new Exception("Startup editor or device order is incorrect.");
                    form.RefreshStatus();form.Snapshot(path+".start.png");
                    form.Rescan();
                    if(form.DeviceId!=DesktopDevice || form.dirty) throw new Exception("Refresh reset the desktop editor.");
                    bool original=L.Chinese;
                    bool changed=form.dirty;string source=form.DeviceId;
                    form.language.PerformClick();Application.DoEvents();
                    if(L.Chinese==original||form.DeviceId!=source||form.dirty!=changed||form.language.Text!=L.Language||
                        form.hold.Text!=L.Hold||form.merge.Text!=L.MergePads||form.list.All.Text!=L.Device||form.list.Columns[1].Text!=L.Mapping||
                        form.tips.GetToolTip(form.enable)!=L.EnableTip||form.enable.Text!=L.Enable)
                        throw new Exception("Live language switch failed.");
                    form.Snapshot(path+".switched.png");form.language.PerformClick();Application.DoEvents();
                    if(L.Chinese!=original||form.DeviceId!=source||form.dirty!=changed)throw new Exception("Language round trip failed.");
                    if(form.appIcon.Width!=Ui.U(32)||form.trayIcon.Width!=Ui.U(16))
                        throw new Exception("Unexpected runtime icon sizes.");
                    // Remaining checks edit only known fixtures, never the loaded profile.
                    form.profile=new Profiles();
                    form.profile.Rules.Add(new Settings{InputDevice="Mouse"});
                    form.OpenDesktopEditor();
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
                    if(form.DeviceId!=DesktopDevice || form.copy.Enabled) throw new Exception("Add did not default to keyboard and mouse.");
                    Choose(form.device,"XInput:0");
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
                    Choose(form.device,DesktopDevice);Choose(form.key,"XButton2");Choose(form.target,"Left");
                    if(form.copy.Enabled||form.profile.Rules[form.selected].Trigger!="XButton2") throw new Exception("Mouse editor failed.");
                    form.onTop.PerformClick();form.RefreshStatus();form.Snapshot(path+".mouse.png");
                    form.remove.PerformClick(); form.RefreshStatus();
                    if(form.profile.Rules.Count!=loaded.Rules.Count-1) throw new Exception("Rule delete failed.");
                    while(form.profile.Rules.Count>0) {
                        if(!form.remove.Enabled) throw new Exception("No selection after a single deletion.");
                        form.remove.PerformClick();
                    }
                    form.RefreshStatus();
                    if(form.remove.Enabled||form.copy.Enabled||!form.device.Enabled||form.list.All.Enabled||form.DeviceId!=DesktopDevice)
                        throw new Exception("Empty list checks failed.");
                    form.NewRule();form.RefreshStatus();
                    if(form.selected!=0||!form.device.Enabled||form.DeviceId!=DesktopDevice||form.copy.Enabled||Id(form.key)!="XButton1")
                        throw new Exception("New rule from empty state failed.");
                    form.CheckKeyboard(path);
                    form.CheckBatchDelete(path);
                    form.CheckDesktopDefaults(path);
                }
                File.WriteAllText(path+".txt","PASS ("+(L.Chinese?"zh-CN":"en")+"): keyboard/mouse default (startup, pad-only draft, mixed, empty, after pad, rescan), both trigger types with no device switch, pad preservation, pending setup stop/edit, live language switch, draft preserved, runtime icons, add, device-specific copy, XML reload, select all/none/partial, hold/toggle, suppress, 12/0 count, timing clamp, mouse shortcut, single delete, Ctrl+A, number focus, multi-selection, partial deletion, clear and reload, empty list, reset, keyboard capture/cancel, feedback guard, focused test panel, Map/Hold/Toggle, profile v5 reload and layout render.");
            } catch(Exception ex) { File.WriteAllText(path+".txt","FAIL: "+ex); Environment.ExitCode=1; }
        }
        void CheckBatchDelete(string path) {
            // Use the four mixed keyboard/mouse/pad rules from CheckKeyboard.
            list.Items[1].Checked=false;
            dirty=false; RefreshStatus();
            Message msg=Message.Create(list.Handle,0x100,(IntPtr)Keys.A,IntPtr.Zero);
            const Keys selectAll=Keys.Control|Keys.A;
            list.SelectedIndices.Clear(); Application.DoEvents();
            remove.PerformClick();
            if(remove.Enabled || profile.Rules.Count!=4 || dirty) throw new Exception("Delete without a selection.");
            list.Items[0].Selected=true;
            foreach(NumericUpDown box in new NumericUpDown[]{interval,duration,limit}) {
                box.Focus();
                ProcessCmdKey(ref msg,selectAll);
                TextBox input=null;
                foreach(Control c in box.Controls) if(c is TextBox) input=(TextBox)c;
                if(!box.ContainsFocus || list.SelectedIndices.Count!=1 || input==null ||
                   input.Text.Length==0 || input.SelectionLength!=input.Text.Length)
                    throw new Exception("Ctrl+A did not select just the number.");
            }
            list.Focus();
            if(!ProcessCmdKey(ref msg,selectAll) || list.SelectedIndices.Count!=4 || !remove.Enabled ||
               remove.Text!=L.DeleteMany(4) || editor.Enabled || copy.Visible || dirty ||
               list.CheckedItems.Count!=3 || list.Items[1].Checked || profile.Rules[1].Included)
                throw new Exception("Ctrl+A changed the wrong rows or checkboxes.");
            Snapshot(path+".selected.png");
            language.PerformClick();
            if(list.SelectedIndices.Count!=4 || remove.Text!=L.DeleteMany(4) || dirty)
                throw new Exception("Language switch changed the selection.");
            language.PerformClick();
            list.Items[0].Selected=list.Items[2].Selected=false;
            Settings first=profile.Rules[0],second=profile.Rules[2];
            remove.PerformClick();
            if(profile.Rules.Count!=2 || profile.Rules[0]!=first || profile.Rules[1]!=second ||
               list.SelectedIndices.Count!=1 || selected!=1 || !editor.Enabled || !dirty)
                throw new Exception("Non-contiguous deletion removed the wrong rules.");
            ProcessCmdKey(ref msg,selectAll);
            NewRule();
            if(list.SelectedIndices.Count!=1 || selected!=2 || remove.Text!="" || !editor.Enabled)
                throw new Exception("Add kept a stale multi-selection.");
            ProcessCmdKey(ref msg,selectAll);
            remove.PerformClick();
            ProcessCmdKey(ref msg,selectAll);
            profile.Save(path+".empty.xml");
            if(Profiles.Load(path+".empty.xml").Rules.Count!=0 || list.Items.Count!=0 || remove.Enabled ||
               draft==null || !device.Enabled || DeviceId!=DesktopDevice || list.All.Enabled)
                throw new Exception("Clearing and reopening an empty list failed.");
            Snapshot(path+".cleared.png");
        }
        void CheckDesktopDefaults(string path) {
            profile=new Profiles();
            profile.Rules.Add(new Settings{InputDevice="XInput:0",Trigger="Pad:RT",Output="Pad:X",ToggleMode=true,IntervalMs=100});
            dirty=false;
            OpenDesktopEditor(); Rescan(); language.PerformClick(); language.PerformClick();
            if(dirty || selected!=-1 || profile.Rules.Count!=1 || DeviceId!=DesktopDevice || draft==null || remove.Enabled)
                throw new Exception("Opening a pad-only profile changed a rule.");
            record.PerformClick();
            if(!HandleKey("VK:81",true) || !HandleKey("VK:81",false) || selected!=1 || draft!=null ||
               profile.Rules.Count!=2 || profile.Rules[1].InputDevice!="Keyboard" || profile.Rules[1].Trigger!="VK:81")
                throw new Exception("Keyboard capture in a blank desktop editor failed.");
            record.PerformClick();
            if(!HandleKey("XButton2",true) || !HandleKey("XButton2",false) || profile.Rules[1].InputDevice!="Mouse")
                throw new Exception("Mouse capture without a device switch failed.");
            Choose(key,"VK:69"); Choose(target,"VK:70");
            profile.Save(path+".desktop.xml"); profile=Profiles.Load(path+".desktop.xml"); OpenDesktopEditor();
            Settings pad=profile.Rules[0];
            if(selected!=1 || DeviceId!=DesktopDevice || Id(key)!="VK:69" || Id(target)!="VK:70" ||
               profile.Rules[1].InputDevice!="Keyboard" || pad.InputDevice!="XInput:0" || pad.Trigger!="Pad:RT" ||
               pad.Output!="Pad:X" || !pad.ToggleMode || pad.IntervalMs!=100 || !pad.Included)
                throw new Exception("Existing rules changed, or a pad was preferred over a saved desktop rule.");
            RefreshRules(0); NewRule();
            if(DeviceId!=DesktopDevice || profile.Rules[selected].InputDevice!="Mouse")
                throw new Exception("New rule after selecting a pad was not a desktop rule.");
            profile=new Profiles();
            profile.Rules.Add(new Settings{InputDevice="XInput:0",Trigger="Pad:A",Output="Pad:Same"});
            OpenDesktopEditor();
            Choose(device,"XInput:0");
            if(selected!=1 || profile.Rules[1].Trigger!="Pad:B" || !copy.Enabled)
                throw new Exception("Manual pad selection after desktop draft failed.");
            profile.Validate();
        }
        void CheckKeyboard(string path) {
            Choose(device,DesktopDevice); Choose(key,"XButton1");
            recordOutput.PerformClick();
            if(!recording || !outputCapture || !HandleKey("VK:27",true) || !HandleKey("VK:27",false) || recording || Id(target)!="Left")
                throw new Exception("Output capture cancellation failed.");
            recordOutput.PerformClick();
            Native.KeyboardHookData own=new Native.KeyboardHookData{vkCode=65,extra=new UIntPtr(Native.Marker)};
            if(KeyboardEvent(own,true) || !recording || HandleKey("XButton2",true) || Id(key)!="XButton1")
                throw new Exception("Synthetic key or mouse accepted during keyboard capture.");
            if(!HandleKey("VK:32",true) || !HandleKey("VK:32",false) || Id(target)!="VK:32" || Id(key)!="XButton1")
                throw new Exception("Side button to Space failed.");
            NewRule(); Choose(device,"XInput:0"); Choose(key,"Pad:RT"); recordOutput.PerformClick();
            if(!HandleKey("VK:74",true) || !HandleKey("VK:74",false) || Id(target)!="VK:74" || Id(key)!="Pad:RT")
                throw new Exception("Pad to keyboard capture failed.");
            toggleMode.PerformClick(); limit.Value=5;
            NewRule(); Choose(key,"VK:70"); suppress.Checked=false;
            Choose(target,"VK:70");
            if(!suppress.Checked || suppress.Enabled || !profile.Rules[selected].SuppressTrigger)
                throw new Exception("Same-key blocking failed.");
            NewRule(); record.PerformClick();
            if(!HandleKey("VK:81",true) || !HandleKey("VK:81",false) || Id(key)!="VK:81")
                throw new Exception("Keyboard trigger detection failed.");
            Choose(target,"VK:69"); mapMode.PerformClick();
            if(interval.Enabled || duration.Enabled || limit.Enabled || !suppress.Enabled || !profile.Rules[selected].MapMode)
                throw new Exception("Map mode did not disable timing or update profile.");
            hold.PerformClick();
            if(!interval.Enabled || profile.Rules[selected].MapMode) throw new Exception("Map to Hold failed.");
            mapMode.PerformClick(); language.PerformClick(); language.PerformClick();
            if(!mapMode.Checked || Id(target)!="VK:69" || !recordOutput.Enabled || recordOutput.Text!=L.Keyboard)
                throw new Exception("Language switch changed the mapping.");
            onTop.Active=profile.AlwaysOnTop=false;
            profile.Save(path+".keyboard.xml");
            Profiles check=Profiles.Load(path+".keyboard.xml");
            if(check.Version!=5 || check.Rules.Count!=4 || check.Rules[0].Output!="VK:32" ||
               check.Rules[1].Output!="VK:74" || !check.Rules[1].ToggleMode || check.Rules[1].Limit!=5 ||
               !check.Rules[2].SameKey || !check.Rules[3].MapMode || check.Rules[3].Trigger!="VK:81" || check.Rules[3].Output!="VK:69")
                throw new Exception("Mapping profile round trip failed.");
            if(RouteTestKey(70,true,false) || RouteTestKey(70,false,true) || !RouteTestKey(69,true,true) ||
               !RouteTestKey(69,false,false) || test.LastButton!="VK:69" || test.ClickCount!=1)
                throw new Exception("Focused keyboard test or release after focus change failed.");
            dirty=false; flash=null; RefreshStatus(); Snapshot(path+".keyboard.png");
        }
        void Snapshot(string path) {
            Application.DoEvents();
            using(Bitmap img=new Bitmap(Width,Height)) { DrawToBitmap(img,new Rectangle(0,0,Width,Height));img.Save(path); }
        }
    }
}
