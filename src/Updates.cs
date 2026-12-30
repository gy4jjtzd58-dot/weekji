using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace ChineseWeeklyPlanner
{
    internal sealed class ReleaseInfo
    {
        internal Version Version;
        internal string Digest, Notes;
        internal static ReleaseInfo Parse(string source)
        {
            string[] fields=source.Replace("\r","").Trim().Split(new[]{'\n'},3);
            Version value;
            if(fields.Length!=3 || !Regex.IsMatch(fields[0],@"^\d{1,5}\.\d{1,5}\.\d{1,5}$") ||
                !Version.TryParse(fields[0],out value) || !Regex.IsMatch(fields[1],"^[a-fA-F0-9]{64}$") ||
                fields[2].Length>1600) throw new InvalidDataException("版本信息不完整");
            return new ReleaseInfo { Version=value, Digest=fields[1].ToUpperInvariant(), Notes=fields[2] };
        }
    }

    internal static class Updates
    {
        // The document may name a version, never an arbitrary download URL or command.
        private const string Base="https://raw.githubusercontent.com/gy4jjtzd58-dot/weekji/main/downloads/";
        private static readonly Version Current=new Version(Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
        private static string prefs;
        private static System.Windows.Forms.ToolStripMenuItem tray;
        private static Func<Action,bool> shutdown;
        private static WeakReference settings;
        private static Window dialog;
        private static ReleaseInfo latest;
        private static bool busy, automatic=true, readyToInstall;
        private static TextBlock summary,details;
        private static Button primary;
        private static string stamp {get{return DateTime.Today.ToString("yyyyMMdd",CultureInfo.InvariantCulture);}}

        internal static void Initialize(string root,System.Windows.Forms.ToolStripMenuItem item,Func<Action,bool> finish)
        {
            tray=item; shutdown=finish;
            // Remove only completed installers left by earlier runs. Never touch a rollback copy.
            Task.Run(delegate{
                try{
                    foreach(string dir in Directory.GetDirectories(AppDomain.CurrentDomain.BaseDirectory,".weekji-*")){
                        var d=new DirectoryInfo(dir);
                        if(Regex.IsMatch(d.Name,@"^\.weekji-[a-f0-9]{32}$") &&
                            (d.Attributes & FileAttributes.ReparsePoint)==0 && d.LastWriteTimeUtc<DateTime.UtcNow.AddHours(-2)
                            && !File.Exists(Path.Combine(dir,"previous.bak")))Clean(dir);
                    }
                }catch(IOException){}catch(UnauthorizedAccessException){}
            });
            prefs=Path.Combine(root,"update-check.txt");
            string state="";
            try {state=Program.ReadText(prefs);}catch(IOException){}catch(UnauthorizedAccessException){}
            automatic=state!="off";
            try{
                var cached=ReleaseInfo.Parse(state.Substring(state.IndexOf('\n')+1));
                if(cached.Version>Current)latest=cached;
            } catch(InvalidDataException){}
            RefreshBadge();
            if(automatic && !state.StartsWith(stamp+"\n",StringComparison.Ordinal))
                Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{Check(false);}));
        }

        private static void Remember()
        {
            if(prefs==null)return;
            try{
                string cache=latest==null?"":latest.Version+"\n"+latest.Digest+"\n"+latest.Notes;
                Program.WriteAtomic(prefs,automatic?stamp+"\n"+cache:"off");
            }catch(Exception){if(dialog!=null)details.Text="未能保存检查偏好，请检查 Data 文件夹的写入权限。";}
        }

        internal static void Bind(Button b,Window owner)
        {
            settings=new WeakReference(b);
            b.Click+=delegate{Open(owner);};
            RefreshBadge();
        }

        private static void RefreshBadge()
        {
            if(tray!=null && !tray.IsDisposed)tray.Text=latest==null?"检查更新":"发现新版本";
            var b=settings==null?null:settings.Target as Button;
            if(b==null)return;
            if(latest==null){ b.Content="检查更新";return; }
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            line.Children.Add(new TextBlock{Text="检查更新"});
            line.Children.Add(new System.Windows.Shapes.Ellipse{Fill=Brushes.Salmon,Width=6,Height=6,Margin=new Thickness(5,0,0,0)});
            b.Content=line;
        }

        internal static void Open(Window owner)
        {
            if(dialog!=null){dialog.Activate();return;}
            var win=dialog=new Window{Title="Week记 · 检查更新",ShowInTaskbar=false,
                WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,
                Width=424,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize};
            if(owner!=null)win.Owner=owner;
            var box=new StackPanel{Margin=new Thickness(22)};
            Glass.Shell(win,box);
            box.Children.Add(Glass.Heading(win,"检查更新","\uE895"));
            box.Children.Add(new TextBlock{Text="Week记    /    当前版本  "+Current,Foreground=Glass.Soft,FontSize=12});
            summary=new TextBlock{Text="正在检查新版本…",FontSize=17,Foreground=Glass.Text,Margin=new Thickness(0,10,0,8),TextWrapping=TextWrapping.Wrap};
            details=new TextBlock{Text="正在连接 GitHub",FontSize=13,Foreground=Glass.Soft,TextWrapping=TextWrapping.Wrap,LineHeight=22};
            box.Children.Add(summary);
            var view=new ScrollViewer{Content=details,MaxHeight=170,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            DesktopStyle.Scroll(view);box.Children.Add(view);
            var enable=new CheckBox{Content="每天首次启动时检查更新",IsChecked=automatic,Foreground=Glass.Text,
                Template=GlassWeekWindow.SwitchSkin(),Margin=new Thickness(0,22,0,15)};
            enable.Click+=delegate{automatic=enable.IsChecked==true;Remember();};
            box.Children.Add(enable);
            var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var dismiss=Glass.Button("关闭",false);dismiss.Click+=delegate{win.Close();};
            row.Children.Add(dismiss);
            primary=Glass.Button("检查中…",true); primary.MinWidth=108;primary.Margin=new Thickness(9,0,0,0);primary.IsEnabled=false;
            primary.Click+=delegate{if(readyToInstall && latest!=null)Install(latest);else Check(true);};
            row.Children.Add(primary); box.Children.Add(row);
            win.Closed+=delegate{dialog=null;};
            win.PreviewKeyDown+=delegate(object s,System.Windows.Input.KeyEventArgs e){if(e.Key==System.Windows.Input.Key.Escape)win.Close();};
            win.Show();
            if(!busy)Check(true);
        }

        private static void Display(string title,string body,string action)
        {
            if(dialog==null)return;
            summary.Text=title;details.Text=body;primary.Content=action;primary.IsEnabled=!busy;
        }

        private static byte[] Download(string file,int limit)
        {
            // Older .NET Framework installations may otherwise negotiate only TLS 1.0.
            if((int)ServicePointManager.SecurityProtocol!=0)ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var req=(HttpWebRequest)WebRequest.Create(Base+file);
            req.UserAgent="WeekJi/"+Current;
            req.AllowAutoRedirect=false;
            req.Timeout=12000;req.ReadWriteTimeout=15000;
            req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var response=(HttpWebResponse)req.GetResponse())
            using(var stream=response.GetResponseStream())
            using(var bytes=new MemoryStream())
            {
                if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit)throw new InvalidDataException();
                byte[] buffer=new byte[32768];
                int read;
                while((read=stream.Read(buffer,0,buffer.Length))>0){
                    if(bytes.Length+read>limit)throw new InvalidDataException();
                    bytes.Write(buffer,0,read);
                }
                return bytes.ToArray();
            }
        }

        private static async void Check(bool manual)
        {
            if(busy)return;
            busy=true;
            Display("正在检查新版本…","正在连接 GitHub","检查中…");
            readyToInstall=false;
            if(!manual)Remember();
            try
            {
                var info=await Task.Run(()=>ReleaseInfo.Parse(Encoding.UTF8.GetString(Download("stable.txt",8192)).TrimStart('\uFEFF')));
                latest=info.Version>Current?info:null;
                readyToInstall=latest!=null;
                Remember();
                busy=false;
                if(latest==null)Display("已是最新版本","暂时没有可用的新版本。","再次检查");
                else Display("发现新版本  "+latest.Version,latest.Notes+"\n\n更新后会自动重启。日程和随心记保存在本机。","立即更新");
            }
            catch(Exception error){
                busy=false;
                var web=error as WebException;
                var response=web==null?null:web.Response as HttpWebResponse;
                bool missing=response!=null && response.StatusCode==HttpStatusCode.NotFound;
                if(response!=null)response.Dispose();
                Display(missing?"暂无可用的更新清单":"暂时无法检查更新",
                    missing?"发布更新清单后即可在这里获取新版本。":"请检查网络及 GitHub 连接，离线使用不受影响。","重试");
            }
            finally{busy=false;RefreshBadge();}
        }

        internal static string Hash(byte[] content)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(content)).Replace("-","");
        }

        internal static void Extract(byte[] package,ReleaseInfo info,string output)
        {
            if(Hash(package)!=info.Digest)throw new InvalidDataException("更新包校验失败");
            using(var zip=new ZipArchive(new MemoryStream(package),ZipArchiveMode.Read))
            {
                var entry=zip.GetEntry("WeekJi/App/WeekJi.exe");
                if(entry==null || entry.Length<1024 || entry.Length>16777216)throw new InvalidDataException("程序文件无效");
                using(var src=entry.Open())
                using(var target=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    var buffer=new byte[32768];int n;
                    while((n=src.Read(buffer,0,buffer.Length))>0){
                        if(target.Length+n>entry.Length)throw new InvalidDataException();
                        target.Write(buffer,0,n);
                    }
                    if(target.Length!=entry.Length)throw new InvalidDataException();
                    target.Flush(true);
                }
            }
            if(AssemblyName.GetAssemblyName(output).Version.ToString(3)!=info.Version.ToString())
                throw new InvalidDataException("程序版本不匹配");
        }

        private static async void Install(ReleaseInfo info)
        {
            if(busy || info.Version<=Current)return;
            busy=true;
            Window requesting=dialog;
            string app=AppDomain.CurrentDomain.BaseDirectory;
            string stage=Path.Combine(app,".weekji-"+Guid.NewGuid().ToString("N"));
            bool handed=false;
            Display("正在下载并校验…","关闭此窗口即可取消本次安装。","下载中…");
            try{
                var digest=await Task.Run(delegate{
                    var package=Download("WeekJi-Offline-"+info.Version+"-Windows.zip",33554432);
                    Directory.CreateDirectory(stage);
                    var next=Path.Combine(stage,"WeekJi.exe");
                    Extract(package,info,next);
                    var helper=Path.Combine(stage,"Installer.exe");
                    File.Copy(Assembly.GetExecutingAssembly().Location,helper);
                    return Hash(File.ReadAllBytes(next));
                });
                if(dialog!=requesting || requesting==null)return;
                if(Path.GetFileName(Assembly.GetExecutingAssembly().Location)!="WeekJi.exe")throw new IOException();
                if(!shutdown(delegate{
                    var psi=new ProcessStartInfo(Path.Combine(stage,"Installer.exe"),"--apply-weekji "+Process.GetCurrentProcess().Id+" "+digest);
                    psi.WorkingDirectory=stage;psi.UseShellExecute=false;
                    using(Process.Start(psi)){}
                    handed=true;
                }))throw new IOException();
            }
            catch(Exception){
                busy=false;
                Display("未能完成更新","请检查网络和程序目录的写入权限，保存并关闭其他编辑窗口后重试。当前版本仍可使用。","重试更新");
            }
            finally{
                busy=false;
                if(!handed){
                    Clean(stage);
                    if(dialog!=null && dialog!=requesting)Check(true);
                }
            }
        }

        private static void Clean(string stage)
        {
            try{
                File.Delete(Path.Combine(stage,"Installer.exe"));
                File.Delete(Path.Combine(stage,"WeekJi.exe"));
                Directory.Delete(stage,false);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }

        // Run from a private sibling of the staged file. The destination is fixed.
        internal static int Apply(string[] args)
        {
            int pid;
            var folder=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            if(args.Length!=3 || !Int32.TryParse(args[1],out pid) || !Regex.IsMatch(folder.Name,@"^\.weekji-[a-f0-9]{32}$")
                || Path.GetFileName(Assembly.GetExecutingAssembly().Location)!="Installer.exe")return 2;
            var current=Path.Combine(folder.Parent.FullName,"WeekJi.exe");
            var incoming=Path.Combine(folder.FullName,"WeekJi.exe");
            var backup=Path.Combine(folder.FullName,"previous.bak");
            try{
                try{
                    using(var old=Process.GetProcessById(pid)){
                        if(!old.WaitForExit(45000))return 3;
                    }
                }catch(ArgumentException){}
                if(Hash(File.ReadAllBytes(current))!=Hash(File.ReadAllBytes(Assembly.GetExecutingAssembly().Location)))return 4;
                if(Hash(File.ReadAllBytes(incoming))!=args[2] || AssemblyName.GetAssemblyName(incoming).Version<=AssemblyName.GetAssemblyName(current).Version)
                    throw new InvalidDataException();
                bool verified=false;
                string signal=@"Local\WeekJi-Ready-"+Guid.NewGuid().ToString("N");
                using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,signal))
                Swap(current,incoming,backup,delegate{
                    var start=new ProcessStartInfo(current,"--week"){UseShellExecute=false,WorkingDirectory=folder.Parent.FullName};
                    start.EnvironmentVariables["WEEKJI_READY"]=signal;
                    using(var p=Process.Start(start))
                    {
                        for(int i=0;i<200;i++){
                            if(p.WaitForExit(125))return false;
                            if(ready.WaitOne(0)){
                                if(p.WaitForExit(800))return false;
                                verified=true;
                                return true;
                            }
                        }
                        // A slow or unresponsive process still owns its executable. Keep the backup.
                        return true;
                    }
                });
                if(verified){
                    try{File.Delete(backup);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                return 0;
            }catch(Exception){
                if(File.Exists(current)){
                    try{Process.Start(new ProcessStartInfo(current,"--week"){UseShellExecute=false,WorkingDirectory=folder.Parent.FullName});}
                    catch(Exception){}
                }
                System.Windows.MessageBox.Show(File.Exists(backup)?"启动失败。旧版保存在 "+backup:"更新未完成，已保留旧版本。","Week记");
                return 1;
            }
        }

        internal static void Ready()
        {
            string name=Environment.GetEnvironmentVariable("WEEKJI_READY");
            if(name==null || !Regex.IsMatch(name,@"^Local\\WeekJi-Ready-[a-f0-9]{32}$"))return;
            Environment.SetEnvironmentVariable("WEEKJI_READY",null);
            try{using(var signal=EventWaitHandle.OpenExisting(name))signal.Set();}
            catch(WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}
        }

        internal static void Swap(string current,string incoming,string backup,Func<bool> start)
        {
            File.Replace(incoming,current,backup);
            try{if(!start())throw new IOException("新版本未能启动");}
            catch{File.Replace(backup,current,null);throw;}
        }
    }
}