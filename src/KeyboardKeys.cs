// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace ClickRelay {
    // The same canonical IDs are used by the picker, profile and SendInput.
    // Global shortcuts, modifiers and lock keys are not assignable outputs.
    internal static class KeyboardKeys {
        static readonly Dictionary<string,ushort> supported=new Dictionary<string,ushort>(StringComparer.Ordinal);
        static readonly List<string> order=new List<string>();
        internal static IEnumerable<string> All { get { return order; } }
        static KeyboardKeys() {
            Add(32,13,9,8,27,37,38,39,40,36,35,33,34,45,46);
            for(int k=65;k<=90;k++) Add(k);
            for(int k=48;k<=57;k++) Add(k);
            for(int k=112;k<=135;k++) if(k!=119 && k!=123) Add(k);
            for(int k=96;k<=105;k++) Add(k);
            Add(106,107,109,110,111,186,187,188,189,190,191,192,219,220,221,222,226);
        }
        static void Add(params int[] codes) {
            foreach(int code in codes) {
                string id=Native.KeyboardKey((uint)code);
                supported.Add(id,(ushort)code);
                order.Add(id);
            }
        }
        internal static bool Supports(string id) { return id!=null && supported.ContainsKey(id); }
        internal static ushort Code(string id) { return supported[id]; }
        internal static bool Extended(ushort vk) {
            return (vk>=33 && vk<=40) || vk==45 || vk==46 || vk==111;
        }
        internal static string Label(string id) {
            int code=int.Parse(id.Substring(3));
            if(code>=48 && code<=57) return ((char)code).ToString();
            if(code>=96 && code<=105) return "Num"+(code-96);
            switch(code) {
                case 8: return L.Chinese?"退格":"Bksp";
                case 13: return L.Chinese?"回车":"Enter";
                case 27: return "Esc";
                case 32: return L.Space;
                case 33: return "PgUp";
                case 34: return "PgDn";
                case 37: return "←";
                case 38: return "↑";
                case 39: return "→";
                case 40: return "↓";
                case 45: return "Ins";
                case 46: return "Del";
                case 106: return "Num*";
                case 107: return "Num+";
                case 109: return "Num-";
                case 110: return "Num.";
                case 111: return "Num/";
                case 186: return ";";
                case 187: return "=";
                case 188: return ",";
                case 189: return "-";
                case 190: return ".";
                case 191: return "/";
                case 192: return "\u0060";
                case 219: return "[";
                case 220: return "\\";
                case 221: return "]";
                case 222: return "'";
                case 226: return "OEM102";
                default: return ((Keys)code).ToString();
            }
        }
    }
}
