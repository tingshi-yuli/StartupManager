using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Morning
{
    [Flags]
    public enum Source
    {
        Open=1, Background=2, Installed=4, Menu=8, Startup=16
    }

    // Volatile hints for the picker. Paths never enter the checklist.
    public sealed class Suggestion
    {
        public string Name, File;
        public Source Sources;
        public int Rank;
        public string Origin
        {
            get
            {
                if ((Sources & Source.Open)!=0) return "已打开";
                if ((Sources & Source.Background)!=0) return "后台运行";
                if ((Sources & Source.Startup)!=0) return "已有自启";
                return (Sources & Source.Menu)!=0 ? "开始菜单" : "已安装";
            }
        }
    }

    public static class IconStore
    {
        public static bool Local(string file)
        {
            try
            {
                return !String.IsNullOrEmpty(file) && file.Length>3 && file[1]==':' && file[2]=='\\'
                    && file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    && new DriveInfo(file.Substring(0,3)).DriveType==DriveType.Fixed && File.Exists(file);
            }
            catch { return false; }
        }

        public static string Location(Files data,string name)
        {
            return Path.Combine(data.Icons,Format.Digest(Choices.Key(name)).Substring(0,24)+".png");
        }

        public static void Remember(Files data, string name, string file)
        {
            if (!Local(file)) return;
            try
            {
                using (var icon=System.Drawing.Icon.ExtractAssociatedIcon(file))
                {
                    if (icon==null) return;
                    Directory.CreateDirectory(data.Icons);
                    using (var bmp=icon.ToBitmap()) bmp.Save(Location(data,name),System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch { /* Icons are optional. */ }
        }

        public static ImageSource Load(Files data,string name)
        {
            try
            {
                string path=Location(data,name);
                if(!File.Exists(path))return null;
                var img=new BitmapImage();
                using (var stream=File.OpenRead(path))
                {
                    img.BeginInit();img.StreamSource=stream;
                    img.CacheOption=BitmapCacheOption.OnLoad;img.DecodePixelWidth=32;img.EndInit();
                }
                img.Freeze();return img;
            }
            catch { return null; }
        }
    }

    public sealed class Catalog
    {
        readonly List<Suggestion> items=new List<Suggestion>();
        readonly List<string> missed=new List<string>();
        public IEnumerable<Suggestion> Items {get {return items.OrderBy(a=>a.Rank).ThenBy(a=>a.Name);}}
        public string Missing {get{return String.Join("、",missed.Distinct());}}
        static readonly string[] skip={
            "update","updater","unins","crashpad","uninstall","helper","redist","squirrel",
            "runtimebroker","msedgewebview2","shellexperiencehost","dllhost","conhost",
            "backgroundtaskhost","svchost","searchhost","卸载","安装程序","reporter","systemsettings"
        };

        public void Add(string name,string file,Source source)
        {
            if (String.IsNullOrWhiteSpace(name)) return;
            name=name.Trim();
            if (name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
            if (name.Length==0||name.Length>120||name.Any(Char.IsControl)||name.Contains("://"))return;
            string key=Choices.Key(name);
            if (key.Length==0 || skip.Any(x=>key.StartsWith(x)||key.EndsWith(x)))return;
            string path=IconStore.Local(file)?file:"";
            if (String.Equals(path,typeof(Catalog).Assembly.Location,StringComparison.OrdinalIgnoreCase))return;
            int rank=source==Source.Open?0:source==Source.Background?1:source==Source.Startup?2:source==Source.Menu?3:4;
            var current=items.FirstOrDefault(x=>Choices.Key(x.Name)==key||
                (path!=""&&String.Equals(x.File,path,StringComparison.OrdinalIgnoreCase)));
            if (current==null)items.Add(new Suggestion{Name=name,File=path,Sources=source,Rank=rank});
            else
            {
                if (source==Source.Menu || (rank<current.Rank && (current.Sources&Source.Menu)==0))current.Name=name;
                if (current.File=="")current.File=path;
                current.Rank=Math.Min(rank,current.Rank);
                current.Sources|=source;
            }
        }

        void Processes(CancellationToken cancel)
        {
            int session=Process.GetCurrentProcess().SessionId;
            var seen=new Dictionary<string,Source>(StringComparer.OrdinalIgnoreCase);
            foreach(var p in Process.GetProcesses())using(p)try
            {
                if(cancel.IsCancellationRequested||p.SessionId!=session)continue;
                string f=p.MainModule.FileName;
                if(!IconStore.Local(f))continue;
                bool open=p.MainWindowHandle!=IntPtr.Zero;
                if(!open && (f.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase)
                    ||p.ProcessName.EndsWith("service",StringComparison.OrdinalIgnoreCase)))continue;
                Source prior;if(seen.TryGetValue(f,out prior)&&(!open||prior==Source.Open))continue;
                seen[f]=open?Source.Open:Source.Background;
                string name=p.ProcessName;
                try
                {
                    var product=FileVersionInfo.GetVersionInfo(f).ProductName;
                    if (!String.IsNullOrWhiteSpace(product)&&product.Length<70&&
                        product.IndexOf("Windows",StringComparison.OrdinalIgnoreCase)<0)name=product;
                }catch{}
                Add(name,f,seen[f]);
            }catch{}
        }

        void Menu(CancellationToken cancel)
        {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try
            {
                foreach(var id in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms})
                {
                    string root=Environment.GetFolderPath(id);
                    if(!Directory.Exists(root))continue;
                    var dirs=new Stack<string>();dirs.Push(root);
                    while(dirs.Count!=0 && !cancel.IsCancellationRequested)
                    {
                        var folder=dirs.Pop();
                        bool login=String.Equals(folder,Environment.GetFolderPath(Environment.SpecialFolder.Startup),StringComparison.OrdinalIgnoreCase)
                             || String.Equals(folder,Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),StringComparison.OrdinalIgnoreCase);
                        try{
                            foreach(var d in new DirectoryInfo(folder).GetDirectories())
                                if((d.Attributes&FileAttributes.ReparsePoint)==0)dirs.Push(d.FullName);
                            foreach(var f in Directory.GetFiles(folder,"*.lnk"))
                            {
                                if(cancel.IsCancellationRequested)return;
                                try {
                                    dynamic link=shell.CreateShortcut(f);
                                    string target=link.TargetPath;
                                    Marshal.FinalReleaseComObject(link);
                                    string label=Path.GetFileNameWithoutExtension(f);
                                    if(!IconStore.Local(target))continue;
                                    string bin=Path.GetFileNameWithoutExtension(target).ToLowerInvariant();
                                    if(new[]{"cmd","rundll32","msiexec","wscript","powershell","explorer","pwsh"}.Contains(bin)||bin.StartsWith("unins"))continue;
                                    Add(label,target,Source.Menu);
                                    if(login)Add(label,target,Source.Startup);
                                }catch{}
                            }
                        }catch{}
                    }
                }
            }finally{Marshal.FinalReleaseComObject(shell);}
        }

        void Installed(CancellationToken cancel)
        {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            try{
                dynamic folder=shell.NameSpace("shell:AppsFolder");
                foreach(dynamic entry in folder.Items())
                {
                    if(cancel.IsCancellationRequested)return;
                    try {Add((string)entry.Name,(string)entry.Path,Source.Installed);}catch{}
                }
            }finally{Marshal.FinalReleaseComObject(shell);}
        }

        void LoginApps(CancellationToken cancel)
        {
            using(var query=new ManagementObjectSearcher("SELECT Name,Command FROM Win32_StartupCommand"))
            {
                query.Options.Timeout=TimeSpan.FromSeconds(4);
                using(var results=query.Get())foreach(ManagementObject row in results)
                {
                    if(cancel.IsCancellationRequested)return;
                    var cmd=Environment.ExpandEnvironmentVariables(Convert.ToString(row["Command"])).TrimStart().TrimStart('"');
                    int end=cmd.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
                    if(end<0)continue;
                    string path=cmd.Substring(0,end+4);
                    if(IconStore.Local(path))Add(Convert.ToString(row["Name"]),path,Source.Startup);
                }
            }
        }

        // Inspect only logon triggers and executable names. No task registration or edits.
        void LoginTasks(CancellationToken cancel)
        {
            dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            try{
                service.Connect();
                ReadFolder(service.GetFolder("\\"),cancel,0);
            }finally{Marshal.FinalReleaseComObject(service);}
        }
        void ReadFolder(object folder,CancellationToken cancel,int depth)
        {
            if(depth>10||cancel.IsCancellationRequested)return;
            dynamic f=folder;
            foreach(dynamic t in f.GetTasks(0))try{
                if(cancel.IsCancellationRequested)return;
                dynamic def=t.Definition;
                bool logon=false;
                foreach(dynamic trig in def.Triggers)if((int)trig.Type==9)logon=true;
                if(!logon||def.Actions.Count!=1||(int)def.Actions.Item(1).Type!=0)continue;
                string file=Environment.ExpandEnvironmentVariables((string)def.Actions.Item(1).Path??"").Trim('"');
                if(IconStore.Local(file)&&!file.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase))
                    Add(Path.GetFileNameWithoutExtension(file),file,Source.Startup);
            }catch{}
            foreach(dynamic sub in f.GetFolders(0))try{
                if(!String.Equals((string)sub.Name,"Microsoft",StringComparison.OrdinalIgnoreCase))
                    ReadFolder((object)sub,cancel,depth+1);
            }catch{}
        }

        public void Collect(CancellationToken cancel)
        {
            var stages=new Dictionary<string,Action<CancellationToken>>{
                {"运行中",Processes},{"开始菜单",Menu},{"已安装",Installed},
                {"登录应用",LoginApps},{"登录任务",LoginTasks}
            };
            foreach(var item in stages)
            {
                if(cancel.IsCancellationRequested)return;
                try{item.Value(cancel);}catch{missed.Add(item.Key);}
            }
        }
    }
}
