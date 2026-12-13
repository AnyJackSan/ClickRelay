// SPDX-License-Identifier: MIT
// Uses the shipped EXE's preview form. No hooks, global input or writes to user settings.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ClickRelay;

internal static class RuleSwitchTest {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static T Field<T>(object o,string name) { return (T)o.GetType().GetField(name,Private).GetValue(o); }
    static void Call(MainForm f,string name,params object[] args) { f.GetType().GetMethod(name,Private).Invoke(f,args); }
    static string Current(ComboBox box) {
        object item=box.SelectedItem;
        return item==null ? null : (string)item.GetType().GetField("Key").GetValue(item);
    }
    static void Check(bool ok,string reason) { if(!ok) throw new Exception(reason); }
    static Settings Rule(string device,string trigger,string output,int interval,bool toggle) {
        return new Settings{InputDevice=device,Trigger=trigger,Output=output,IntervalMs=interval,PressMs=10,ToggleMode=toggle};
    }
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
    static void Hover(ListView list,int x,int y) {
        SendMessage(list.Handle,0x200,IntPtr.Zero,(IntPtr)((y<<16)|x));
    }
    static void Pick(MainForm f,ListView list,Profiles p,int row) {
        ListViewItem item=list.Items[row];
        list.SelectedIndices.Clear();
        item.Selected=true; item.Focused=true; item.EnsureVisible();
        Application.DoEvents();
        Settings r=p.Rules[row];
        Check(Field<int>(f,"selected")==row && Current(Field<ComboBox>(f,"key"))==r.Trigger &&
            Current(Field<ComboBox>(f,"target"))==r.Output && Field<NumericUpDown>(f,"interval").Value==r.IntervalMs &&
            Field<NumericUpDown>(f,"duration").Value==r.PressMs && Field<RadioButton>(f,"toggleMode").Checked==r.ToggleMode,
            "Stale editor at "+row);
        Check(!Field<bool>(f,"dirty"),"Configuration modified by selection");
    }
    static void Time(MainForm f,ListView list,Profiles p,string label,int[] seq,int n) {
        foreach(int row in seq) Pick(f,list,p,row);
        List<double> samples=new List<double>();
        Stopwatch watch=new Stopwatch();
        for(int i=0;i<n;i++) {
            watch.Restart();
            Pick(f,list,p,seq[i%seq.Length]);
            watch.Stop();
            samples.Add(watch.Elapsed.TotalMilliseconds);
        }
        double total=0;
        foreach(double value in samples) total+=value;
        samples.Sort();
        Console.WriteLine("{0}: n={1} avg={2:F2} ms median={3:F2} ms p95={4:F2} ms max={5:F2} ms",label,n,total/n,
            samples[n/2],samples[(int)Math.Ceiling(.95*n)-1],samples[n-1]);
    }
    // Repeat just one subitem paint over a full frame, as on a hover or status change.
    // A cell must not clear its already painted neighbours.
    static int Partial(ListView list,string dest) {
        ListViewItem row=list.Items[1];
        int bad=0;
        using(Bitmap bmp=new Bitmap(list.ClientSize.Width,list.ClientSize.Height)) {
            list.DrawToBitmap(bmp,list.ClientRectangle);
            bmp.Save(dest+"-full.png");
            using(Bitmap original=new Bitmap(bmp))
            using(Graphics g=Graphics.FromImage(bmp)) {
                for(int i=0;i<2;i++) {
                    row=list.Items[1+i];
                    int[] cols=i==0 ? new[]{0} : new[]{0,2};
                    foreach(int col in cols) {
                        var e=new DrawListViewSubItemEventArgs(g,row.SubItems[col].Bounds,row,row.SubItems[col],row.Index,
                            col,list.Columns[col],ListViewItemStates.Default);
                        typeof(ListView).GetMethod("OnDrawSubItem",Private).Invoke(list,new object[]{e});
                    }
                }
                for(int i=1;i<=2;i++) for(int col=1;col<5;col++) {
                    var it=list.Items[i]; Check(!String.IsNullOrEmpty(it.SubItems[col].Text),"Empty cell data");
                    Rectangle region=it.SubItems[col].Bounds;
                    int before=0,after=0;
                    region.Intersect(list.ClientRectangle);
                    for(int y=region.Top+3;y<region.Bottom-3;y++)
                        for(int x=region.Left+1;x<region.Right-1;x++) {
                            if(original.GetPixel(x,y).GetBrightness()<.75f) before++;
                            if(bmp.GetPixel(x,y).GetBrightness()<.75f) after++;
                        }
                    Console.WriteLine("row={0} col={1} text={2} ink={3}->{4}",i+1,col+1,it.SubItems[col].Text,before,after);
                    if(before==0 || after<before/2) bad++;
                }
            }
            bmp.Save(dest+"-partial.png");
        }
        return bad;
    }
    [STAThread] static int Main(string[] args) {
        try {
            Console.OutputEncoding=new System.Text.UTF8Encoding(false);
            Native.SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var locale=typeof(MainForm).Assembly.GetType("ClickRelay.L");
            locale.GetField("Chinese",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,true);
            using(MainForm f=(MainForm)Activator.CreateInstance(typeof(MainForm),Private,null,new object[]{true},null)) {
                f.Opacity=0; f.ShowInTaskbar=false; f.Show(); Application.DoEvents();
                Console.WriteLine("{0}  {1}",f.Text,typeof(MainForm).Assembly.Location);
                Profiles p=Field<Profiles>(f,"profile");
                p.Rules.Clear();
                p.Rules.Add(Rule("XInput:1","Pad:RT","Pad:X",100,true));
                p.Rules.Add(Rule("XInput:0","Pad:A","Pad:Same",50,false));
                p.Rules.Add(Rule("Keyboard","VK:70","VK:69",50,false));
                p.Rules.Add(Rule("Mouse","XButton1","Left",50,false));
                p.Validate(); Call(f,"RefreshRules",3); Call(f,"RefreshStatus"); Application.DoEvents();
                ListView list=Field<ListView>(f,"list");
                Console.WriteLine("Rows: pad 2, pad 1, keyboard, mouse. Preview + selection + message pump + editor validation.");
                int n=int.Parse(args[1]);
                Time(f,list,p,"desktop",new[]{2,3},n);
                Time(f,list,p,"pad",new[]{0,1},n);
                Time(f,list,p,"mixed",new[]{0,2,1,3},n);
                Pick(f,list,p,3);
                int bad=Partial(list,args[0]);
                int partialDraws=0,empty=0;
                int[] masks=new int[list.Items.Count];
                list.DrawSubItem+=delegate(object sender,DrawListViewSubItemEventArgs e){masks[e.ItemIndex]|=1<<e.ColumnIndex;};
                for(int i=0;i<36;i++) {
                    Array.Clear(masks,0,masks.Length);
                    var cell=list.Items[(i/3)%4].SubItems[1+i%3].Bounds;
                    Hover(list,cell.Left+5,cell.Top+6); Application.DoEvents();
                    for(int j=0;j<masks.Length;j++) if((masks[j]&1)!=0 && masks[j]!=31) partialDraws++;
                    foreach(ListViewItem item in list.Items) foreach(ListViewItem.ListViewSubItem sub in item.SubItems)
                        if(String.IsNullOrEmpty(sub.Text)) empty++;
                }
                Console.WriteLine("Hover partial first-column draws={0}; empty cell data={1}; blank neighbours after partial paint={2}/8",partialDraws,empty,bad);
                Check(bad==0 && empty==0,"Missing cells");
                Console.WriteLine("PASS");
            }
            return 0;
        } catch(Exception ex) { Console.WriteLine("FAIL: "+ex); return 1; }
    }
}
