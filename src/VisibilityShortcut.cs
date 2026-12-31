using System;
using System.Globalization;

namespace ChineseWeeklyPlanner
{
    // Store the same low modifier bits and high virtual key as WM_HOTKEY.
    internal struct VisibilityShortcut
    {
        internal readonly int Code;
        internal uint Modifiers { get { return (uint)(Code & 0xF); } }
        internal uint Key { get { return (uint)(Code >> 16); } }
        internal bool Enabled { get { return Code != 0; } }
        private VisibilityShortcut(int code) { Code=code; }

        internal static VisibilityShortcut Preset(int index)
        {
            if(index==3)return new VisibilityShortcut();
            return new VisibilityShortcut((0x44 << 16) | (index==1 ? 3 : index==2 ? 6 : 2));
        }

        internal int Variant
        {
            get
            {
                for(int i=0;i<4;i++)if(Preset(i).Code==Code)return i;
                return 4;
            }
        }

        internal static bool TryCreate(int mods,int key,out VisibilityShortcut shortcut)
        {
            shortcut=new VisibilityShortcut();
            bool function=key>=0x70 && key<=0x7A; // F12 is reserved by Windows.
            bool normal=(key>=0x41 && key<=0x5A) || (key>=0x30 && key<=0x39);
            if((mods & ~7)!=0 || (!function && (!normal || (mods & 3)==0)))return false;
            if((mods==1 && key==0x73) || (mods==2 && (key==0x4B || key==0x53)))return false;
            shortcut=new VisibilityShortcut((key << 16) | mods);
            return true;
        }

        internal static VisibilityShortcut Read(int variant,string custom,bool enabled)
        {
            if(!enabled)return Preset(3);
            if(variant>=0 && variant<=2)return Preset(variant);
            int code;
            VisibilityShortcut parsed;
            if(variant==4 && Int32.TryParse(custom,NumberStyles.None,CultureInfo.InvariantCulture,out code)
                && TryCreate(code & 0xFFFF,code >> 16,out parsed))return parsed;
            return Preset(0);
        }

        internal string Label
        {
            get
            {
                if(!Enabled)return "已关闭";
                return ((Modifiers & 2)!=0?"Ctrl+":"")+((Modifiers & 1)!=0?"Alt+":"")+
                    ((Modifiers & 4)!=0?"Shift+":"")+
                    (Key>=0x70 ? "F"+(Key-0x6F).ToString(CultureInfo.InvariantCulture) : ((char)Key).ToString());
            }
        }
    }
}
