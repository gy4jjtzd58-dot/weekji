using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace ChineseWeeklyPlanner
{
    // Use a normal, visible per-user Startup shortcut. The portable app can be
    // moved, and the user's off choice must survive an App folder replacement.
    internal sealed class LoginStart
    {
        private readonly string shortcut, preference, executable;
        private static LoginStart current;
        internal static bool Enabled { get { return current!=null && current.IsEnabled; } }
        internal bool IsEnabled { get; private set; }
        internal static string Error { get; private set; }

        internal LoginStart(string startup,string state,string target)
        {
            if(String.IsNullOrEmpty(startup) || String.IsNullOrEmpty(state))throw new IOException("未找到用户启动目录");
            shortcut=Path.Combine(startup,"week记.lnk");
            preference=Path.Combine(state,"startup.ini");
            executable=Path.GetFullPath(target);
        }

        internal static void Initialize(string dataRoot)
        {
            try
            {
                string exe=Assembly.GetExecutingAssembly().Location;
                if(!String.Equals(Path.GetFileName(exe),"WeekJi.exe",StringComparison.OrdinalIgnoreCase))return;
                current=new LoginStart(Environment.GetFolderPath(Environment.SpecialFolder.Startup),dataRoot,exe);
                current.FirstLaunch(!exe.StartsWith(Path.GetTempPath().TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase));
            }
            catch(Exception ex){Error=ex.GetBaseException().Message;}
        }

        internal static void Save(bool enabled)
        {
            if(current==null)throw new IOException("无法读取当前用户的启动目录。");
            current.Set(enabled);
            Error=null;
        }

        internal void FirstLaunch(bool allowCreate)
        {
            string pref=Program.ReadText(preference).Trim();
            if(pref=="off" && !File.Exists(shortcut))return;
            string target=ReadTarget();
            IsEnabled=String.Equals(target,executable,StringComparison.OrdinalIgnoreCase);
            if(IsEnabled)return;
            if(pref=="off" || (target==null && pref=="on"))return;
            // Do not silently replace another installed copy, or an unrelated shortcut.
            if(target!=null && (!Owned(target) || File.Exists(target)))return;
            if(allowCreate)Set(true);
        }

        private bool Owned(string target)
        {
            return String.Equals(Path.GetFileName(target),"WeekJi.exe",StringComparison.OrdinalIgnoreCase);
        }

        internal void Set(bool enabled)
        {
            string target=ReadTarget();
            if(target!=null && !Owned(target))throw new IOException("启动目录已有其他程序的同名快捷方式，未更改。");
            if(enabled)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(shortcut));
                Link(shortcut,true);
                if(!String.Equals(ReadTarget(),executable,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("未能创建开机启动快捷方式。");
            }
            else if(String.Equals(target,executable,StringComparison.OrdinalIgnoreCase))File.Delete(shortcut);
            IsEnabled=enabled;
            Program.WriteAtomic(preference,enabled?"on":"off");
        }

        private string ReadTarget(){return File.Exists(shortcut)?Link(shortcut,false):null;}

        // WScript.Shell can lose Chinese paths on non-Chinese Windows systems.
        // Use the Unicode shell link API and persist the .lnk through IPersistFile.
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int capacity,IntPtr findData,uint flags);
            void GetIDList(out IntPtr idList);
            void SetIDList(IntPtr idList);
            void GetDescription(IntPtr text,int count);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory(IntPtr text,int count);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
            void GetArguments(IntPtr text,int count);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
            void GetHotkey(out short hotkey);
            void SetHotkey(short hotkey);
            void GetShowCmd(out int command);
            void SetShowCmd(int command);
            void GetIconLocation(IntPtr path,int count,out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path,int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,uint reserved);
            void Resolve(IntPtr window,uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        private string Link(string path,bool write)
        {
            var link=(IShellLinkW)new ShellLink();
            try
            {
                var file=(IPersistFile)link;
                if(write)
                {
                    link.SetPath(executable);
                    link.SetArguments("--week");
                    link.SetWorkingDirectory(Path.GetDirectoryName(executable));
                    link.SetDescription("Week记 · 登录 Windows 后启动");
                    file.Save(path,true);
                    return executable;
                }
                file.Load(path,0);
                var target=new StringBuilder(32768);
                link.GetPath(target,target.Capacity,IntPtr.Zero,4); // SLGP_RAWPATH
                return target.ToString();
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }
    }
}
