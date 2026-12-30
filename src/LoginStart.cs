using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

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

        private string Link(string path,bool write)
        {
            object shell=null,link=null;
            try
            {
                var type=Type.GetTypeFromProgID("WScript.Shell",true);
                shell=Activator.CreateInstance(type);
                link=type.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path});
                var item=link.GetType();
                if(write)
                {
                    item.InvokeMember("TargetPath",BindingFlags.SetProperty,null,link,new object[]{executable});
                    item.InvokeMember("Arguments",BindingFlags.SetProperty,null,link,new object[]{"--week"});
                    item.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,link,new object[]{Path.GetDirectoryName(executable)});
                    item.InvokeMember("Description",BindingFlags.SetProperty,null,link,new object[]{"Week记 · 登录 Windows 后启动"});
                    item.InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);
                }
                return Convert.ToString(item.InvokeMember("TargetPath",BindingFlags.GetProperty,null,link,null));
            }
            finally
            {
                if(link!=null)Marshal.FinalReleaseComObject(link);
                if(shell!=null)Marshal.FinalReleaseComObject(shell);
            }
        }
    }
}