using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace Morning {
 public class Entry {
    public string Id=Guid.NewGuid().ToString("N"), Name="", File="", Args="", Dir="", Wait="";
    public bool Enabled=true, Join=false, Admin=false, Skip=true, Network=false, Continue=false;
    public int Delay, Mode, Retry, Timeout=30;
    public string BatchId="",Observe="",Package="";
    public Origin Original;
    public List<Origin> Linked=new List<Origin>();
    public Entry Clone(){return (Entry)MemberwiseClone();}
 }
 public class Origin {
    public string Kind, Key, Fingerprint, Before, Disabled;
    [ScriptIgnore] public string Id { get { return Kind+"|"+Key; } }
 }
 public class Source {
    public string Kind="", Key="", File="", Args="", Dir="", Fingerprint="", State="", Info="", Type="";
    public bool On, User, Can;
    public string Label="",Package="";
    public bool Real {get{return Kind!="Program"&&Kind!="Child"&&Kind!="Service"&&Kind!="Driver"&&Kind!="Other"&&Kind!="AppX";}}
    public string Id { get {return Kind+"|"+Key;} }
    public string Title {get{return Label!=""?Label:Kind=="Task"?Path.GetFileName(Key):Key=="QQNT"?"QQ":Key=="Weixin"?"微信":(Kind=="StartupFolder"||Kind=="Common")?Path.GetFileNameWithoutExtension(Key):Key;}}
    public Origin ToOrigin(){
        return new Origin{Kind=Kind,Key=Key,Fingerprint=Fingerprint,Before=State,
            Disabled=Kind=="Task"?"off":On?Inventory.DisabledBytes():State};
    }
 }
 public class Batch {
    public string Id=Guid.NewGuid().ToString("N"), Name="新分组";
    public int Seconds;
 }
 public class Plan {
    [ScriptIgnore] public string DiskRevision="";
    public int Version=2, Limit=4, MaxWait=30, WorkspaceWait=3;
    public string WorkspaceFile="";
    public bool LightLoad=false,RestoreWorkspace=false;
    public List<Entry> Items=new List<Entry>();
    public List<Batch> Batches=new List<Batch>();
    public Batch Add(string name,int seconds=0){
        var b=new Batch{Name=name,Seconds=seconds};Batches.Add(b);return b;
    }
    public void Normalize(){
       if(Items==null||Batches==null)throw new Exception("缺少队列或分组。");
       if(Version==1||Batches.Count==0){
         Batch b=null;
         foreach(var e in Items){if(!e.Join||b==null){b=Add("第 "+(Batches.Count+1)+" 组");b.Id="legacy-"+Batches.Count;}e.BatchId=b.Id;e.Join=false;}
         if(Batches.Count==0)Batches.Add(new Batch{Id="default",Name="常用应用"});
         if(Version==1)Version=2;
       }
       foreach(var e in Items)if(String.IsNullOrEmpty(e.BatchId))e.BatchId=Batches[0].Id;
       Items=Items.OrderBy(e=>Batches.FindIndex(b=>b.Id==e.BatchId)).ToList();
    }
    public List<List<Entry>> Groups(){
        Normalize();return Batches.Select(b=>Items.Where(e=>e.BatchId==b.Id).ToList()).ToList();
    }
    public void Place(Entry item,Batch dest,Entry before=null){
        if(item==before||!Batches.Contains(dest))return;
        Items.Remove(item);item.BatchId=dest.Id;
        int i=before==null?-1:Items.IndexOf(before);
        if(i<0)Items.Add(item);else Items.Insert(i,item);
        Normalize();
    }
    public void Shift(Entry item,int delta){
        int n=Batches.FindIndex(b=>b.Id==item.BatchId)+delta;
        if(n>=0&&n<Batches.Count)Place(item,Batches[n]);
    }
    public void Move(int a,int b){
        if(a<0||b<0||a>=Batches.Count||b>=Batches.Count||a==b)return;
        var group=Batches[a];Batches.RemoveAt(a);Batches.Insert(b,group);Normalize();
    }
    public void Remove(Entry e){Items.Remove(e);}
    public void Check(){
        Normalize();
        if(Version!=2||Items.Count>700||Limit<1||Limit>12||MaxWait<0||MaxWait>300||WorkspaceWait<0||WorkspaceWait>180)throw new Exception("方案版本或运行参数无效。");
        if(Batches.Count>100||Batches.Any(b=>String.IsNullOrWhiteSpace(b.Id)||String.IsNullOrWhiteSpace(b.Name)||b.Seconds<0||b.Seconds>3600)||Batches.Select(b=>b.Id).Distinct().Count()!=Batches.Count)throw new Exception("分组标识重复或延迟超出 0–3600 秒。");
        if(RestoreWorkspace&&(!Inventory.LocalExe(WorkspaceFile)||!Inventory.Same(Path.GetFileName(WorkspaceFile),"工作区管理.exe")))throw new Exception("请在运行设置里指定工作区管理程序。");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var names=new HashSet<string>();
        foreach(var e in Items){
          if(!Batches.Any(b=>e.BatchId==b.Id)||String.IsNullOrWhiteSpace(e.Id)||!names.Add(e.Id))throw new Exception("条目分组或标识无效。");
          if(String.IsNullOrWhiteSpace(e.Name)||e.Name.Length>100||e.Name.IndexOfAny(new char[]{'\n','\r','\t'})>=0)throw new Exception("请填写有效的应用名称。");
          if(e.Delay<0||e.Delay>3600||e.Timeout<1||e.Timeout>3600||e.Mode<0||e.Mode>2||e.Retry<0||e.Retry>3)throw new Exception(e.Name+" 的时间、重试次数或显示方式无效。");
          if(e.Linked==null||e.Linked.Any(x=>x==null||!Inventory.Controllable(x.Kind))||(e.Original==null&&e.Linked.Count>0))throw new Exception("关联入口无效");
          if(e.Observe!=""){
              if(e.Original!=null||!seen.Add("check:"+e.Observe))throw new Exception("重复或无效的依赖项。");continue;
          }
          if(e.Package!=""){if(!Catalog.Valid(e.Package)||e.Original!=null||!seen.Add("pkg:"+e.Package))throw new Exception("无效或重复的商店应用。");continue;}
          if(!Inventory.LocalExe(e.File)||Inventory.Same(e.File,Store.Exe))throw new Exception(e.Name+" 需要指定本机应用的 .exe 路径。");
          if(e.Dir!="" && (e.Dir==null || !Path.IsPathRooted(e.Dir)))throw new Exception(e.Name+" 的工作目录无效。");
          if(!seen.Add(Path.GetFullPath(e.File)))throw new Exception("队列中已有 "+e.Name+"，请编辑原条目。");
          if(e.Wait!=""&&(String.IsNullOrWhiteSpace(e.Wait)||e.Wait.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Inventory.Same(Inventory.ProcName(e.Wait),Path.GetFileNameWithoutExtension(e.File))))throw new Exception(e.Name+" 的等待进程无效，不能等待自身。");
          if(e.Original!=null&&(!Inventory.Controllable(e.Original.Kind)||String.IsNullOrEmpty(e.Original.Key)))throw new Exception("无效的原入口。");
        }
        foreach(var e in Items.Where(x=>x.Enabled&&x.Wait!=""&&x.Observe=="")){
            var dep=Items.Find(x=>x.Enabled&&x.Observe==""&&Inventory.Same(Inventory.ProcName(e.Wait),Path.GetFileNameWithoutExtension(x.File)));
            if(dep!=null&&Batches.FindIndex(b=>b.Id==dep.BatchId)>=Batches.FindIndex(b=>b.Id==e.BatchId))throw new Exception(e.Name+" 的前置应用必须放在更早的组。");
        }
    }
 }
 public static class Inventory {
    public const string Manager="LaunchQueue.Desktop", RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run", Approved=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    public static bool Same(string a,string b){ return !String.IsNullOrWhiteSpace(a)&&!String.IsNullOrWhiteSpace(b)&&String.Equals(a.Trim(),b.Trim(),StringComparison.OrdinalIgnoreCase); }
    public static bool LocalExe(string f){return !String.IsNullOrEmpty(f)&&f.Length>4&&Char.IsLetter(f[0])&&f[1]==':'&&f[2]=='\\'&&f.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&f.IndexOfAny(Path.GetInvalidPathChars())<0;}
    public static string ProcName(string name){return name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?name.Substring(0,name.Length-4):name;}
    public static bool Running(string path){
        string name=Path.GetFileNameWithoutExtension(path);
        var processes=Process.GetProcessesByName(name);
        try{using(var current=Process.GetCurrentProcess()){
          foreach(var p in processes){
            try{ if(p.SessionId==current.SessionId && Same(p.MainModule.FileName,path))return true; }catch{}
          }
          return false;
        }}finally{foreach(var p in processes)p.Dispose();}
    }
    public static string DisabledBytes(){
        var buf=new byte[12];buf[0]=3;
        Buffer.BlockCopy(BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()),0,buf,4,8);
        return Convert.ToBase64String(buf);
    }
    public static string State(RegistryKey hive,string kind,string name){
        using(var k=hive.OpenSubKey(Approved+kind)){
            var v=k==null?null:k.GetValue(name) as byte[];
            return v==null?"":Convert.ToBase64String(v);
        }
    }
    public static bool Enabled(string s){if(s=="off")return false;if(s=="on"||String.IsNullOrEmpty(s))return true;int b=Convert.FromBase64String(s)[0];return b==2||b==6||b==0;}
    static void Parse(Source s,string raw){
        string cmd=Environment.ExpandEnvironmentVariables(raw).Trim();
        int end=cmd.StartsWith("\"")?cmd.IndexOf('"',1):cmd.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
        if(end<0){s.File=cmd;return;}
        end+=cmd.StartsWith("\"")?1:4;
        s.File=cmd.Substring(0,end).Trim('"');s.Args=cmd.Substring(end).Trim();
    }
    static void Finish(Source s,RegistryKey hive,string category){
        s.State=State(hive,category,s.Key);s.On=Enabled(s.State);
        bool plain=s.State==""|| (Convert.FromBase64String(s.State).Length==12&&(Convert.FromBase64String(s.State)[0]==2||Convert.FromBase64String(s.State)[0]==3));
        bool safe=LocalExe(s.File)&&!Same(s.File,Store.Exe)&&!Same(s.Key,Manager)&&!Same(s.Key,"WindowZones.lnk");
        string bin=Path.GetFileName(s.File).ToLowerInvariant();
        if(new[]{"wscript.exe","cscript.exe","rundll32.exe","cmd.exe","powershell.exe","pwsh.exe","mshta.exe","explorer.exe","conhost.exe","regsvr32.exe","reg.exe","securityhealthsystray.exe","schtasks.exe","dllhost.exe","msiexec.exe","taskhostw.exe"}.Contains(bin))safe=false;
        s.Can=safe&&plain&&!Protected(s.File)&&File.Exists(s.File);
        s.Info=s.Can?(s.User?"":"需管理员"):!s.User?"全局入口":Same(s.Key,"WindowZones.lnk")?"保留原脚本":!safe?"特殊入口":!plain?"系统状态":"文件缺失";
    }
    public static List<Source> Read(out string warning){
        var all=new List<Source>();var errors=new List<string>();
        for(int i=0;i<3;i++){
            bool user=i==0;
            var hive=user?Registry.CurrentUser:Registry.LocalMachine;
            try{using(var k=hive.OpenSubKey(i==2?@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run":RunKey)){
                if(k==null)continue;
                foreach(string n in k.GetValueNames()){
                  if(n==""||Same(n,Manager))continue;
                  try{
                    string cmd=k.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                    if(String.IsNullOrEmpty(cmd))continue;
                    var s=new Source{Kind=user?"Run":"Machine"+i,Key=n,User=user,Type=user?"用户注册表":"系统注册表",Fingerprint=Store.Hash(cmd)};
                    Parse(s,cmd); Finish(s,hive,i==2?"Run32":"Run");all.Add(s);
                  }catch{errors.Add("个别注册表项");}
                }
            }}catch{errors.Add("注册表");}
        }
        for(int i=0;i<2;i++){
            bool user=i==0;
            string d=Environment.GetFolderPath(user?Environment.SpecialFolder.Startup:Environment.SpecialFolder.CommonStartup);
            try{
             dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
             foreach(string file in Directory.GetFiles(d)){
                if(Same(Path.GetFileName(file),"desktop.ini"))continue;
                try{
                 var s=new Source{Kind=user?"StartupFolder":"Common",Key=Path.GetFileName(file),User=user,Type=user?"启动文件夹":"公共启动文件夹",File=file};
                 if(Same(Path.GetExtension(file),".lnk")){
                   dynamic l=shell.CreateShortcut(file);
                   s.File=l.TargetPath??"";s.Args=l.Arguments??"";s.Dir=l.WorkingDirectory??"";
                   s.Fingerprint=Store.Hash(s.File+"\n"+s.Args+"\n"+s.Dir);
                   Marshal.FinalReleaseComObject(l);
                 }else{s.Fingerprint=Store.Hash(file);}
                 Finish(s,user?Registry.CurrentUser:Registry.LocalMachine,"StartupFolder");
                 if(!Same(Path.GetExtension(file),".lnk")){s.Can=false;s.Info="文件入口";}
                 all.Add(s);
                }catch{errors.Add("个别快捷方式");}
             }
             Marshal.FinalReleaseComObject(shell);
            }catch{errors.Add("启动文件夹");}
        }
        warning=String.Join("、",errors.Distinct());return all;
    }
    public static bool Global(string kind){return kind=="Machine1"||kind=="Machine2"||kind=="Common";}
    public static bool Controllable(string k){return Global(k)||k=="Run"||k=="Task"||k=="StartupFolder";}
    public static string Category(string k){return k=="Machine2"?"Run32":k=="Machine1"?"Run":k=="Common"?"StartupFolder":k;}
    public static bool Elevated(){return new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);}
    public static bool Protected(string f){
        if(!LocalExe(f)||Same(f,Store.Exe))return true;
        string n=Path.GetFileName(f).ToLowerInvariant();
        return f.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase)||
          new[]{"wscript.exe","cscript.exe","rundll32.exe","cmd.exe","powershell.exe","pwsh.exe","mshta.exe","explorer.exe","securityhealthsystray.exe","reg.exe","schtasks.exe","msiexec.exe","sysdiag.exe","hptray.exe","hipstray.exe","hipsdaemon.exe","wsctrl.exe","autohotkey64_uia.exe"}.Contains(n);
    }
    static bool Own(string user){
        var me=System.Security.Principal.WindowsIdentity.GetCurrent();
        return Same(user,me.Name)||Same(user,me.User.Value)||Same(user,Environment.UserName);
    }
    static Source TaskSource(object raw){
        dynamic task=raw;dynamic d=task.Definition;bool login=false,active=false,boot=false,own=true;
        foreach(dynamic t in d.Triggers){
            int type=t.Type;if(type!=9&&type!=8)continue;
            if(type==8)boot=true;else{login=true;string who=t.UserId;if(!String.IsNullOrEmpty(who)&&!Own(who))own=false;}
            if((bool)t.Enabled)active=true;
        }
        if(!login&&!boot)return null;
        string key=task.Path,file="",args="",dir="";
        bool os=key.StartsWith(@"\Microsoft\",StringComparison.OrdinalIgnoreCase);
        if(d.Actions.Count>0&&(int)d.Actions.Item(1).Type==0){
          dynamic action=d.Actions.Item(1);file=Environment.ExpandEnvironmentVariables((string)action.Path??"").Trim('"');
          args=(string)action.Arguments??"";dir=Environment.ExpandEnvironmentVariables((string)action.WorkingDirectory??"").Trim('"');
        }
        bool on=task.Enabled&&active;
        var s=new Source{Key=key,Kind="Task",File=file,Args=args,Dir=dir,On=on,State=on?"on":"off",Type=os?"Windows 任务":"软件计划任务",Info=boot?"系统启动":"登录触发"};
        if(!os&&!boot&&active&&own&&d.Triggers.Count==1&&d.Actions.Count==1&&(int)d.Principal.LogonType==3&&
           (int)d.Principal.RunLevel==0&&Own((string)d.Principal.UserId)&&!Protected(file)&&File.Exists(file)&&!Same(key,@"\WeChat File Migration")){
            s.Can=true;s.User=true;s.Fingerprint=Store.Hash(key+"\n"+file+"\n"+args+"\n"+dir+"\n"+(string)d.Principal.UserId);
        }
        return s;
    }
    public static string TaskState(string path,string value=null){
        dynamic server=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));server.Connect();
        dynamic task=server.GetFolder(@"\").GetTask(path);
        Source s=TaskSource((object)task);
        if(s==null||!s.Can||s.Key!=path)throw new Exception("计划任务不再满足单用户登录条件，未修改。");
        if(value!=null){if(value!="on"&&value!="off")throw new Exception("无效任务开关");task.Enabled=value=="on";}
        return (bool)task.Enabled?"on":"off";
    }
    public static List<Source> Extra(out string warning,bool full=true){
        var all=new List<Source>();var err=new List<string>();
        try{
            dynamic sc=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));sc.Connect();
            Tasks((object)sc.GetFolder("\\"),all,err,0,full);Marshal.FinalReleaseComObject(sc);
        }catch{err.Add("计划任务");}
        if(full){
            Services(all,err);
            Other(all,err);
            Programs(all,err);
        }
        try{
            using(var root=Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData")){
                if(root!=null)foreach(string family in root.GetSubKeyNames())using(var pkg=root.OpenSubKey(family)){
                    if(pkg==null)continue;
                    foreach(string id in pkg.GetSubKeyNames())using(var task=pkg.OpenSubKey(id)){
                       if(task==null||!(task.GetValue("State") is int))continue;
                       int st=(int)task.GetValue("State");
                       all.Add(new Source{Kind="AppX",Key=family.Split('_')[0]+" · "+id,Type="应用包",Info="系统启动设置",On=st==2||st==4,File=family});
                    }
                }
            }
         }catch{err.Add("应用包");}
        if(full){Catalog.AddApps(all,err);Catalog.Related(all,err);}
        warning=String.Join("、",err.Distinct());return all;
    }
    static void Tasks(object folder,List<Source> list,List<string> errors,int level,bool full){
        if(level>24)return;
        dynamic f=folder;
        try{
            foreach(dynamic task in f.GetTasks(1))try{
                var s=TaskSource((object)task);if(s!=null)list.Add(s);
            }catch{errors.Add("部分任务");}
            foreach(dynamic child in f.GetFolders(0))if(full||!Same(child.Name,"Microsoft")) Tasks((object)child,list,errors,level+1,full);
        }catch{errors.Add("部分任务");}
    }
    static void Services(List<Source> all,List<string> err){
       try{
        using(var db=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services")){
          foreach(var name in db.GetSubKeyNames())try{using(var k=db.OpenSubKey(name)){
              if(k==null)continue;
              int start=Convert.ToInt32(k.GetValue("Start",9));int type=Convert.ToInt32(k.GetValue("Type",0));
              if(start<0||start>2||type==0)continue;
              bool driver=(type&11)!=0;
              var title=Convert.ToString(k.GetValue("DisplayName",""));
              string mode=start==0?"引导":start==1?"系统":Convert.ToInt32(k.GetValue("DelayedAutoStart",0))==1?"延迟自动":"自动";
              if(title.StartsWith("@")||title==name)title="";
              var s=new Source{Kind=driver?"Driver":"Service",Type=driver?"驱动":"自动服务",Key=name,Label=title,Info=mode,On=true,File=Convert.ToString(k.GetValue("ImagePath",""))};
              all.Add(s);
          }}catch{err.Add("部分服务");}
        }
       }catch{err.Add("服务及驱动");}
    }
    static void Other(List<Source> all,List<string> err){
       foreach(var hk in new[]{Registry.CurrentUser,Registry.LocalMachine})foreach(var path in new[]{RunKey+"Once",@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run",@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce"})try{
         using(var k=hk.OpenSubKey(path)){if(k==null)continue;foreach(string key in k.GetValueNames()){
            var s=new Source{Kind="Other",Type=path.EndsWith("Once")?"RunOnce":"策略启动",Key=key,Info=hk.Name,On=true};
            Parse(s,Convert.ToString(k.GetValue(key,"")));all.Add(s);
         }}
       }catch{err.Add("策略或单次入口");}
    }
    public static List<Source> OpenApps(){
       var list=new List<Source>();int self=Process.GetCurrentProcess().Id;
       foreach(var p in Process.GetProcesses())using(p)try{
          if(p.Id==self||p.MainWindowHandle==IntPtr.Zero)continue;
          string f=p.MainModule.FileName;
          if(Protected(f)||list.Any(x=>Same(x.File,f)))continue;
          list.Add(new Source{Kind="Program",Key=p.ProcessName,Type="已开应用",Can=true,File=f,Dir=Path.GetDirectoryName(f)});
       }catch{}
       return list;
    }
    static void Programs(List<Source> all,List<string> err){
       all.AddRange(OpenApps());
       try{
         dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
         var known=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
         foreach(var special in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}){
          string root=Environment.GetFolderPath(special);if(!Directory.Exists(root))continue;
          var dirs=new Stack<string>();dirs.Push(root);
          while(dirs.Count>0)try{
            var dir=dirs.Pop();foreach(var d in new DirectoryInfo(dir).GetDirectories())if((d.Attributes&FileAttributes.ReparsePoint)==0&&!Same(d.Name,"Startup"))dirs.Push(d.FullName);
            foreach(var link in Directory.GetFiles(dir,"*.lnk"))try{
              dynamic l=shell.CreateShortcut(link);string f=l.TargetPath??"",a=l.Arguments??"",cwd=l.WorkingDirectory??"";Marshal.FinalReleaseComObject(l);
              string name=Path.GetFileNameWithoutExtension(link);
              if(Protected(f)||!File.Exists(f)||!known.Add(f+"|"+a)||name.Contains("卸载")||name.ToLowerInvariant().Contains("uninstall")||Path.GetFileName(f).StartsWith("unins",StringComparison.OrdinalIgnoreCase))continue;
              all.Add(new Source{Kind="Program",Key=name,Type="开始菜单",File=f,Args=a,Dir=Directory.Exists(cwd)?cwd:"",Can=true});
            }catch{}
          }catch{err.Add("部分开始菜单");}
         }
         Marshal.FinalReleaseComObject(shell);
       }catch{err.Add("开始菜单");}
    }
    public static bool CanWait(Source s){return s.Package!=""||s.Kind=="Service"||s.Kind=="Driver"||s.Kind=="Task"||LocalExe(s.File);}
    public static bool Ready(Entry item){
        try{
            if(item.Package!="")return Catalog.PackageRunning(item.Package.Split('!')[0]);
            if(item.Observe.StartsWith("Service|")||item.Observe.StartsWith("Driver|")){
                using(var svc=new System.ServiceProcess.ServiceController(item.Observe.Substring(item.Observe.IndexOf('|')+1)))return svc.Status==System.ServiceProcess.ServiceControllerStatus.Running;
            }
            if(item.Observe.StartsWith("Task|")){
                dynamic sc=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));sc.Connect();
                dynamic t=sc.GetFolder(@"\").GetTask(item.Observe.Substring(5));
                return (int)t.State==4||((DateTime)t.LastRunTime>Process.GetCurrentProcess().StartTime.AddMinutes(-3)&&(int)t.LastTaskResult==0);
            }
            return LocalExe(item.File)&&Running(item.File);
        }catch{return false;}
    }
 }
 public class Change { public string Kind,Key,Old,Next; }
 public class Journal {public List<Change> Changes=new List<Change>(); public string Before,After,Revision; public bool Exists; }
 public class Host {
    public virtual string Read(string kind,string key){
        if(kind=="Manager"){
            using(var k=Registry.CurrentUser.OpenSubKey(Inventory.RunKey))return k==null?"":Convert.ToString(k.GetValue(Inventory.Manager,""));
        }
        if(kind=="Task")return Inventory.TaskState(key);
        return Inventory.State(Inventory.Global(kind)?Registry.LocalMachine:Registry.CurrentUser,Inventory.Category(kind),key);
    }
    public virtual void Write(string kind,string key,string value){
        if(kind=="Manager"){
            using(var k=Registry.CurrentUser.CreateSubKey(Inventory.RunKey)){
              if(value=="")k.DeleteValue(Inventory.Manager,false);else k.SetValue(Inventory.Manager,value,RegistryValueKind.String);
            }
        }else{
            if(kind=="Task"){Inventory.TaskState(key,value);return;}
            if(!Inventory.Controllable(kind))throw new Exception("无法识别来源");
            using(var k=(Inventory.Global(kind)?Registry.LocalMachine:Registry.CurrentUser).CreateSubKey(Inventory.Approved+Inventory.Category(kind))){
               if(value=="")k.DeleteValue(key,false);else k.SetValue(key,Convert.FromBase64String(value),RegistryValueKind.Binary);
            }
        }
    }
 }
 public static class Store {
    public static string Exe=System.Reflection.Assembly.GetExecutingAssembly().Location, Root=Path.GetDirectoryName(Exe);
    public static string Config {get{return Path.Combine(Root,"配置","应用配置.json");}}
    public static string Back {get{return Path.Combine(Root,"备份");}}
    public static string Logs {get{return Path.Combine(Root,"日志");}}
    public static string JournalPath {get{return Path.Combine(Root,"配置","待恢复.dat");}}
    public static string Cmd {get{return "\""+Exe+"\" --login";}}
    public static Host OS=new Host();
    public static string Json(object data){return new JavaScriptSerializer().Serialize(data);}
    public static T Decode<T>(string data){return new JavaScriptSerializer().Deserialize<T>(data);}
    public static string Hash(string s){using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));}
    static string Seal(string s){return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s),null,DataProtectionScope.CurrentUser));}
    static string Open(string s){return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s),null,DataProtectionScope.CurrentUser));}
    public static void Atomic(string file,string data){
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(tmp,data,new UTF8Encoding(false));
            if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public static string Pack(Plan p){p.Check();return Json(new Dictionary<string,string>{{"format","1"},{"plan",Seal(Json(p))}});}
    public static Plan Unpack(string text){
       var p=Decode<Plan>(Open(Decode<Dictionary<string,string>>(text)["plan"]));p.Check();return p;
    }
    public static Plan Load(){
        string raw=File.Exists(Config)?File.ReadAllText(Config):null;
        var p=raw!=null?Unpack(raw):new Plan();
        p.DiskRevision=raw==null?"":Hash(raw);p.Normalize();return p;
    }
    public static string DiskStamp(){return File.Exists(Config)?Hash(File.ReadAllText(Config)):"";}
    public static string DraftFile {get{return Path.Combine(Root,"配置","启动草稿.json");}}
    public static void Export(Plan p,string file){p.Check();if(!Path.GetExtension(file).Equals(".json",StringComparison.OrdinalIgnoreCase)||Inventory.Same(Path.GetFullPath(file),Config))throw new Exception("请另选 JSON 草稿文件。");Atomic(file,Pretty(Json(p)));}
    public static string Pretty(string json){
        int level=0;bool quoted=false,slash=false;var s=new StringBuilder();
        foreach(char c in json){
            if(quoted){s.Append(c);if(slash)slash=false;else if(c=='\\')slash=true;else if(c=='"')quoted=false;continue;}
            if(c=='"')quoted=true;
            if(c=='}'||c==']')s.AppendLine().Append(' ',2*--level);
            s.Append(c);if(c==':')s.Append(' ');if(c=='['||c=='{')level++;
            if(c=='['||c=='{'||c==',')s.AppendLine().Append(' ',level*2);
        }
        return s.ToString();
    }
    public static Plan Import(string file){
        if(new FileInfo(file).Length>2000000)throw new Exception("草稿文件过大。");
        var p=Decode<Plan>(File.ReadAllText(file));p.Check();return p;
    }
    public static List<string> Backups(){
        if(!Directory.Exists(Back))return new List<string>();
        return Directory.GetFiles(Back,"*.json").OrderByDescending(x=>x).ToList();
    }
    public static string Backup(Plan p){string path=Path.Combine(Back,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,5)+".json");Atomic(path,Pack(p));return path;}
    public static bool Hook(){return OS.Read("Manager",Inventory.Manager)==Cmd && Inventory.Enabled(OS.Read("Run",Inventory.Manager));}
    public static string OriginalStatus(Entry e,List<Source> src){
        if(e.Original==null)return "";
        if(e.Linked.Any(o=>!src.Any(s=>s.Id==o.Id&&!s.On&&s.Fingerprint==o.Fingerprint)))return "重复入口已变化";
        var live=src.Find(s=>s.Id==e.Original.Id);
        if(live==null)return "原入口已消失";
        if(live.Fingerprint!=e.Original.Fingerprint||!Inventory.Same(live.File,e.File))return "原入口已更改";
        return live.On?"原入口已开启":"";
    }
    public static void AddChange(Journal j,string kind,string key,string to){
        string old=OS.Read(kind,key);
        if(old!=to)j.Changes.Add(new Change{Kind=kind,Key=key,Old=old,Next=to});
    }
    public static Journal Prepare(Plan old,Plan p,List<Source> src){
        old.Check();p.Check();
        if(p.RestoreWorkspace&&!File.Exists(p.WorkspaceFile))throw new Exception("请在运行设置选取工作区管理程序。");
        if(DiskStamp()!=old.DiskRevision)throw new Exception("已应用的配置发生变化，请重新打开程序。");
        string curr=OS.Read("Manager",Inventory.Manager);
        if(curr!=""&&curr!=Cmd)throw new Exception("自启管理器已有其他安装路径，请先处理原入口。");
        if(p.RestoreWorkspace&&p.Items.Any(e=>e.Enabled&&Inventory.Same(e.File,p.WorkspaceFile)))throw new Exception("工作区管理已通过队尾联动。请将单独的工作区管理条目移出队列，以免重复运行。");
        var j=new Journal{Before=File.Exists(Config)?File.ReadAllText(Config):Pack(old),Exists=File.Exists(Config),Revision=old.DiskRevision};
        var previous=old.Items.Where(x=>x.Original!=null).SelectMany(x=>new[]{x.Original}.Concat(x.Linked)).ToList();
        foreach(var e in p.Items){
           e.Linked=new List<Origin>();
           if(e.Original==null)continue;
           foreach(var s in src.Where(x=>x.Real&&Inventory.Same(x.File,e.File)&&x.Id!=e.Original.Id&&x.Can)){
             var was=previous.FirstOrDefault(o=>o.Id==s.Id&&o.Fingerprint==s.Fingerprint);
             if(was!=null)e.Linked.Add(was);else if(s.On&&Inventory.Same(s.Args.Trim()+"#",(src.Find(y=>y.Id==e.Original.Id)??s).Args.Trim()+"#"))e.Linked.Add(s.ToOrigin());
           }
        }
        foreach(var orig in previous){
            if(p.Items.Any(x=>x.Linked.Any(o=>o.Id==orig.Id)))continue;
            var keep=p.Items.FirstOrDefault(x=>x.Original!=null && x.Original.Id==orig.Id);
            if(keep!=null){keep.Original=Decode<Origin>(Json(orig));continue;}
            var found=src.Find(s=>s.Id==orig.Id);
            if(found==null&&orig.Kind=="Task")throw new Exception("未能重新读取任务，请刷新或用管理员权限核实。");
            if(found!=null&&found.Fingerprint==orig.Fingerprint&&found.State==orig.Disabled)
                AddChange(j,orig.Kind,orig.Key,orig.Before);
        }
        foreach(var e in p.Items){
            if(e.Observe!="")continue;
            if(e.Package!=""){
                if(e.Enabled&&(!src.Any(s=>s.Package==e.Package)||Catalog.DisabledBySystem(src,e.Package)))throw new Exception(e.Name+" 已由 Windows 启动或应用身份已失效。请先检查“启动应用”。");
                continue;
            }
            if(e.Enabled&&(!File.Exists(e.File)||(!String.IsNullOrWhiteSpace(e.Dir)&&!Directory.Exists(e.Dir))))throw new Exception("请检查 "+e.Name+" 的程序路径与工作目录。");
            if(e.Original!=null){
                var o=e.Original;
                var live=src.Find(s=>s.Id==o.Id);
                if(live==null||!live.Can||live.Fingerprint!=o.Fingerprint||!Inventory.Same(live.File,e.File))
                    throw new Exception(e.Name+" 的原入口已变化或缺失。请先移出该项并保存，再从系统自启项添加。");
                if(!old.Items.Any(x=>x.Original!=null&&x.Original.Id==o.Id)){e.Original=live.ToOrigin();o=e.Original;}
                if(live.State!=o.Before && live.State!=o.Disabled){
                    if(live.On!=Inventory.Enabled(o.Before))throw new Exception(e.Name+" 的原开关已被其他软件改动，请移出队列后重新添加。");
                    o.Before=live.State;
                }
                AddChange(j,o.Kind,o.Key,o.Disabled);
            }
            foreach(var o in e.Linked)AddChange(j,o.Kind,o.Key,o.Disabled);
            var dup=src.Find(s=>s.Real&&s.On&&Inventory.Same(s.File,e.File)&&(e.Original==null||s.Id!=e.Original.Id)&&!e.Linked.Any(o=>o.Id==s.Id));
            if(dup!=null)throw new Exception(e.Name+" 存在其他已开启的自启入口（"+dup.Type+"）。请先处理重复入口，或从系统自启项加入队列。");
        }
        bool enabled=p.RestoreWorkspace||p.Items.Any(e=>e.Enabled);
        if(enabled && !Inventory.Enabled(OS.Read("Run",Inventory.Manager)))throw new Exception("Windows 已禁用自启管理器，请从系统的“启动应用”页面启用。");
        AddChange(j,"Manager",Inventory.Manager,enabled?Cmd:"");
        j.After=Pack(p);return j;
    }
    public static void Recover(){
        if(!File.Exists(JournalPath))return;
        var j=Decode<Journal>(Open(File.ReadAllText(JournalPath)));
        foreach(var c in j.Changes.AsEnumerable().Reverse()){
            var val=OS.Read(c.Kind,c.Key);
            if(val==c.Next)OS.Write(c.Kind,c.Key,c.Old);
            else if(val!=c.Old)throw new Exception("回滚时发现入口又被修改，已保留恢复记录。");
        }
        if(j.Exists)Atomic(Config,j.Before);else if(File.Exists(Config))File.Delete(Config);
        File.Delete(JournalPath);
    }
    public static void Commit(Journal j){
        if(File.Exists(JournalPath))throw new Exception("存在未完成的变更，请重新打开应用。");
        if(j.Exists!=File.Exists(Config)||DiskStamp()!=j.Revision)throw new Exception("确认期间配置已改变。");
        foreach(var c in j.Changes)if(OS.Read(c.Kind,c.Key)!=c.Old)throw new Exception("确认期间启动入口已改变，请刷新。");
        Backup(Unpack(j.Before));
        Atomic(JournalPath,Seal(Json(j)));
        try{
            foreach(var c in j.Changes){
                OS.Write(c.Kind,c.Key,c.Next);
                if(OS.Read(c.Kind,c.Key)!=c.Next)throw new Exception("无法核对原启动入口的状态。");
            }
            Atomic(Config,j.After);
            if(Load().DiskRevision!=Hash(j.After))throw new Exception("写入验证失败。");
            File.Delete(JournalPath);
        }catch{Recover();throw;}
    }
    static readonly object sync=new object();
    public static void Log(string name,string msg){
        try{lock(sync){
            Directory.CreateDirectory(Logs);
            File.AppendAllText(Path.Combine(Logs,DateTime.Now.ToString("yyyy-MM-dd")+".log"),DateTime.Now.ToString("HH:mm:ss.fff")+"\t"+name+"\t"+msg+Environment.NewLine,Encoding.UTF8);
        }}catch{}
    }
 }
 public class Runner {
    public Action<string,string> Report=Store.Log;
    public Func<Entry,bool> Exists=e=>e.Package!=""?Catalog.PackageRunning(e.Package.Split('!')[0]):Inventory.Running(e.File);
    public Func<Entry,bool> Launch=Start;
    public Func<bool> Busy=Pressure;
    public List<Source> Sources=new List<Source>();
    public bool Sim;
    public Action<Plan> Restore=Trigger;
    static void Trigger(Plan p){
        if(!Inventory.Same(Path.GetFileName(p.WorkspaceFile),"工作区管理.exe")||!File.Exists(p.WorkspaceFile))throw new FileNotFoundException();
        using(Process.Start(new ProcessStartInfo(p.WorkspaceFile,"--restore"){WorkingDirectory=Path.GetDirectoryName(p.WorkspaceFile),UseShellExecute=true})){}
    }
    static bool Start(Entry e){
        if(e.Package!="")return Catalog.Launch(e.Package);
        var info=new ProcessStartInfo(e.File,e.Args){
            WorkingDirectory=String.IsNullOrWhiteSpace(e.Dir)?Path.GetDirectoryName(e.File):e.Dir,
            UseShellExecute=true,WindowStyle=e.Mode==1?ProcessWindowStyle.Minimized:e.Mode==2?ProcessWindowStyle.Hidden:ProcessWindowStyle.Normal};
        if(e.Admin)info.Verb="runas";
        using(var proc=Process.Start(info))return proc!=null;
    }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out]byte[] data);
    static bool Pressure(){
        var bytes=new byte[64];bytes[0]=64;
        if(GlobalMemoryStatusEx(bytes)&&BitConverter.ToUInt32(bytes,4)>90)return true;
        long a,b,c,d,e,f;if(!GetSystemTimes(out a,out b,out c))return false;
        Thread.Sleep(350);if(!GetSystemTimes(out d,out e,out f))return false;
        long span=e-b+f-c;return span>0&&(d-a)*100/span<15;
    }
    public void Run(Plan plan){
        plan.Check();var timer=Stopwatch.StartNew();int i=0;
        using(var slots=new SemaphoreSlim(plan.Limit)){
         foreach(var group in plan.Groups()){
            i++;if(!group.Any(x=>x.Enabled))continue;
            if(!Sim&&plan.LightLoad&&i>1){
                var hold=Stopwatch.StartNew();
                while(hold.Elapsed.TotalSeconds<plan.MaxWait&&Busy())Thread.Sleep(800);
            }
            int n=i;
            int delay=plan.Batches[i-1].Seconds;
            if(!Sim&&delay>0)Thread.Sleep(delay*1000);
            var jobs=group.Where(x=>x.Enabled).Select(item=>Task.Run(()=>One(item,n,slots,timer))).ToArray();
            Task.WaitAll(jobs);
         }
        }
        if(!Sim&&plan.RestoreWorkspace){try{Thread.Sleep(plan.WorkspaceWait*1000);Restore(plan);Report("桌面方案","队列结束，已请求仅归位已打开窗口");}catch{Report("桌面方案","未能唤起工作区管理");}}
    }
    void One(Entry e,int group,SemaphoreSlim slots,Stopwatch elapsed){
        Action<string> say=msg=>Report(e.Name,"第 "+group+" 组 · "+msg+"  (+"+elapsed.Elapsed.TotalSeconds.ToString("0.0")+"s)");
        try {
            if(e.Observe!=""){if(Sim){say("检查依赖");return;}var sw=Stopwatch.StartNew();while(!Inventory.Ready(e)){if(sw.Elapsed.TotalSeconds>=e.Timeout){say("依赖等待超时，继续下一项");return;}Thread.Sleep(800);}say("依赖已满足");return;}
            if(e.Package!=""&&Catalog.DisabledBySystem(Sources,e.Package)){say("原生入口已开启，跳过");return;}
            if(e.Package==""&&(!File.Exists(e.File)||(!String.IsNullOrWhiteSpace(e.Dir)&&!Directory.Exists(e.Dir)))){say("文件或目录缺失");return;}
            if(Sources.Any(s=>s.Real&&s.On&&Inventory.Same(s.File,e.File))){say("原入口仍开启，跳过重复启动");return;}
            if(e.Original!=null&&Store.OriginalStatus(e,Sources)!=""){say("原入口发生变化，已跳过");return;}
            if(Sim){say(e.Skip&&Exists(e)?"已在运行，将跳过":"检查通过");return;}
            if(e.Delay>0)Thread.Sleep(e.Delay*1000);
            if(e.Skip&&Exists(e)){say("已在运行");return;}
            var t=Stopwatch.StartNew();
            while((e.Network&&!NetworkInterface.GetIsNetworkAvailable())||(e.Wait!=""&&!HasProcess(Inventory.ProcName(e.Wait)))){
                if(t.Elapsed.TotalSeconds>=e.Timeout){say(e.Continue?"等待超时，继续启动":"等待超时，已跳过");if(!e.Continue)return;break;}
                Thread.Sleep(400);
            }
            slots.Wait();
            try{
                for(int attempt=0;attempt<=e.Retry;attempt++){
                    if(e.Skip&&Exists(e)){say("已在运行");return;}
                    try{if(Launch(e)){say("已发起启动");return;}say("未返回进程，请核实");return;}
                    catch(System.ComponentModel.Win32Exception ex){
                        if(ex.NativeErrorCode==1223){say("用户已取消");return;}
                        if(attempt==e.Retry){say("启动失败 · Windows "+ex.NativeErrorCode);return;}
                    }catch{if(attempt==e.Retry){say("启动失败");return;}}
                    Thread.Sleep(1200);
                }
            }finally{slots.Release();}
        }catch{say("检查失败");}
    }
    static bool HasProcess(string name){
        int session=Process.GetCurrentProcess().SessionId;
        var a=Process.GetProcessesByName(name);
        try{return a.Any(p=>p.SessionId==session);}finally{foreach(var p in a)p.Dispose();}
    }
 }
}
