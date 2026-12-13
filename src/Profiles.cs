// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace ClickRelay {
    [XmlRoot("MultiClicker")]
    public class Profiles {
        public int Version=4;
        public bool AlwaysOnTop;
        [XmlArrayItem("Rule")] public List<Settings> Rules=new List<Settings>();
        public static Profiles Load(string path) {
            Profiles p=new Profiles();
            if(!File.Exists(path)) {
                Settings s=new Settings {InputDevice="Mouse"};
                string ini=Path.Combine(Path.GetDirectoryName(path),"settings.ini");
                if(File.Exists(ini)) foreach(string line in File.ReadAllLines(ini)) {
                    if(line.StartsWith("Button=")) s.Trigger=line.Substring(7).Trim();
                    int speed;
                    if(line.StartsWith("IntervalMs=") && int.TryParse(line.Substring(11),out speed)) {
                        s.IntervalMs=speed; s.PressMs=Math.Min(16,Math.Max(1,speed/2));
                    }
                }
                p.Rules.Add(s);
            } else using(XmlReader reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null})) {
                reader.MoveToContent();
                if(reader.LocalName=="Settings") {
                    Settings old=(Settings)new XmlSerializer(typeof(Settings)).Deserialize(reader);
                    p.AlwaysOnTop=old.AlwaysOnTop;
                    p.Rules.Add(old);
                } else p=(Profiles)new XmlSerializer(typeof(Profiles)).Deserialize(reader);
            }
            if(p.Version!=4 && p.Version!=5) throw new InvalidDataException(L.InvalidVersion);
            p.Validate();
            return p;
        }
        public void Save(string path) {
            Validate();
            // Old builds must not interpret a held mapping as an unlimited repeat.
            Version=Rules.Exists(s=>s.MapMode || KeyboardKeys.Supports(s.Output)) ? 5 : 4;
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(FileStream f=File.Open(temp,FileMode.CreateNew,FileAccess.Write))
                    new XmlSerializer(typeof(Profiles)).Serialize(f,this);
                if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        public static void ValidateRule(Settings s) {
            if(string.IsNullOrEmpty(s.InputDevice)) s.InputDevice=s.Trigger!=null && s.Trigger.StartsWith("VK:") ? "Keyboard" : "Mouse";
            uint vk;
            bool mouse=s.InputDevice=="Mouse" && (s.Trigger=="XButton1" || s.Trigger=="XButton2" || s.Trigger=="MButton" || s.Trigger=="RButton");
            bool keyboard=s.InputDevice=="Keyboard" && s.Trigger!=null && s.Trigger.StartsWith("VK:") && uint.TryParse(s.Trigger.Substring(3),out vk) && vk>0 && vk<255 && vk!=119 && vk!=123;
            int id=Gamepads.SourceIndex(s.InputDevice);
            bool pad=id>=0 && s.InputDevice=="XInput:"+id && Gamepads.ValidKey(s.Trigger);
            if(!mouse && !keyboard && !pad) throw new ArgumentException(L.InvalidTrigger);
            if(s.Output!="Left" && s.Output!="Right" && s.Output!="Middle" && !KeyboardKeys.Supports(s.Output) && !(pad && (s.Output=="Pad:Same" || Gamepads.ValidKey(s.Output)))) throw new ArgumentException(L.InvalidOutput);
            if(s.MapMode && s.ToggleMode) throw new ArgumentException(L.InvalidMode);
            if(s.SameKey) s.SuppressTrigger=true;
            if(s.IntervalMs<10 || s.IntervalMs>10000 || s.PressMs<1 || s.PressMs>=s.IntervalMs || s.PressMs>1000)
                throw new ArgumentException(L.InvalidTime);
            if(s.Limit<0 || s.Limit>10000000) throw new ArgumentException(L.InvalidCount);
        }
        public void Validate() {
            HashSet<string> pairs=new HashSet<string>();
            foreach(Settings s in Rules) {
                ValidateRule(s);
                if(s.Included && !pairs.Add(s.InputDevice+"/"+s.Trigger+"/"+s.Target))
                    throw new ArgumentException(L.DuplicateRule);
            }
        }
    }
}
