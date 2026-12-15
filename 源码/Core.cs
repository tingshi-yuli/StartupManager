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
    public Origin Original;
    public Entry Clone(){return (Entry)MemberwiseClone();}
 }
 public class Origin {
    public string Kind, Key, Fingerprint, Before, Disabled;
    [ScriptIgnore] public string Id { get { return Kind+"|"+Key; } }
 }
 public class Source {
    public string Kind="", Key="", File="", Args="", Dir="", Fingerprint="", State="", Info="", Type="";
    public bool On, User, Can;
    public string Id { get {return Kind+"|"+Key;} }
    public string Title {get{return Key=="QQNT"?"QQ":Key=="Weixin"?"微信":(Kind=="StartupFolder"||Kind=="Common")?Path.GetFileNameWithoutExtension(Key):Key;}}
    public Origin ToOrigin(){
        return new Origin{Kind=Kind,Key=Key,Fingerprint=Fingerprint,Before=State,
            Disabled=On?Inventory.DisabledBytes():State};
    }
 }
 public class Plan {
    public int Version=1, Limit=3, MaxWait=30;
    public bool LightLoad=false;
    public List<Entry> Items=new List<Entry>();
    public List<List<Entry>> Groups(){
        var g=new List<List<Entry>>();
        foreach(var e in Items){
            if(!e.Join || g.Count==0)g.Add(new List<Entry>());
            g[g.Count-1].Add(e);
        }
        return g;
    }
    public void Move(int a,int b){
        if(a<0||b<0||a>=Items.Count||b>=Items.Count||a==b)return;
        bool[] slots=Items.Select(x=>x.Join).ToArray();
        var e=Items[a]; Items.RemoveAt(a);Items.Insert(b,e);
        for(int i=0;i<Items.Count;i++)Items[i].Join=slots[i];
    }
    public void Remove(Entry e){
        int i=Items.IndexOf(e);
        if(i<0)return;
        if(!e.Join && i+1<Items.Count)Items[i+1].Join=false;
        Items.RemoveAt(i);
    }
    public void Check(){
        if(Version!=1||Items==null||Items.Count>300||Limit<1||Limit>12||MaxWait<0||MaxWait>300)throw new Exception("方案版本或运行参数无效。");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names=new HashSet<string>();
        foreach(var e in Items){
          if(String.IsNullOrWhiteSpace(e.Name)||e.Name.Length>80||e.Name.IndexOfAny(new char[]{'\n','\r','\t'})>=0)throw new Exception("请填写有效的应用名称。");
          if(!Inventory.LocalExe(e.File)||Inventory.Same(e.File,Store.Exe))throw new Exception(e.Name+" 需要指定本机应用的 .exe 路径。");
          if(e.Dir!="" && (e.Dir==null || !Path.IsPathRooted(e.Dir)))throw new Exception(e.Name+" 的工作目录无效。");
          if(!seen.Add(Path.GetFullPath(e.File))||!names.Add(e.Id))throw new Exception("队列中已有该应用，请直接编辑原条目。");
          if(e.Delay<0||e.Delay>3600||e.Timeout<1||e.Timeout>3600||e.Mode<0||e.Mode>2||e.Retry<0||e.Retry>3)throw new Exception(e.Name+" 的时间、重试次数或显示方式无效。");
          if(e.Wait!=""&&(String.IsNullOrWhiteSpace(e.Wait)||e.Wait.IndexOfAny(Path.GetInvalidFileNameChars())>=0||String.Equals(Inventory.ProcName(e.Wait),Path.GetFileNameWithoutExtension(e.File),StringComparison.OrdinalIgnoreCase)))throw new Exception(e.Name+" 的等待进程无效，不能等待自身。");
          if(e.Original!=null && ((e.Original.Kind!="Run" && e.Original.Kind!="StartupFolder")||String.IsNullOrEmpty(e.Original.Key)))throw new Exception("无效的原入口。");
        }
        foreach(var group in Groups()){
            foreach(var e in group.Where(x=>x.Enabled&&x.Wait!="")){
                var dep=Items.Find(x=>x.Enabled && String.Equals(Inventory.ProcName(e.Wait),Path.GetFileNameWithoutExtension(x.File),StringComparison.OrdinalIgnoreCase));
                if(dep!=null && Items.IndexOf(dep)>=Items.IndexOf(group[0]))throw new Exception(e.Name+" 的前置应用必须放在更早的组。");
            }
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
    public static bool Enabled(string s){if(String.IsNullOrEmpty(s))return true;int b=Convert.FromBase64String(s)[0];return b==2||b==6||b==0;}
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
        s.Can=s.User&&safe&&plain&&File.Exists(s.File);
        s.Info=s.Can?"":!s.User?"全局入口":Same(s.Key,"WindowZones.lnk")?"保留原脚本":!safe?"特殊入口":!plain?"系统状态":"文件缺失";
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
    public static List<Source> Extra(out string warning){
        var all=new List<Source>();var err=new List<string>();
        try{
            dynamic sc=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));sc.Connect();
            Tasks((object)sc.GetFolder("\\"),all,err,0);Marshal.FinalReleaseComObject(sc);
        }catch{err.Add("计划任务");}
        try{
            using(var root=Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData")){
                if(root!=null)foreach(string family in root.GetSubKeyNames())using(var pkg=root.OpenSubKey(family)){
                    if(pkg==null)continue;
                    foreach(string id in pkg.GetSubKeyNames())using(var task=pkg.OpenSubKey(id)){
                       if(task==null||!(task.GetValue("State") is int))continue;
                       int st=(int)task.GetValue("State");
                       all.Add(new Source{Kind="AppX",Key=family.Split('_')[0]+" · "+id,Type="应用包",Info="系统管理",On=st==2||st==4,File=family});
                    }
                }
            }
        }catch{err.Add("应用包");}
        warning=String.Join("、",err.Distinct());return all;
    }
    static void Tasks(object folder,List<Source> list,List<string> errors,int level){
        if(level>10)return;
        dynamic f=folder;
        try{
            foreach(dynamic task in f.GetTasks(1)){
                try{
                 dynamic d=task.Definition;bool onLogin=false,active=false;
                 foreach(dynamic t in d.Triggers)if((int)t.Type==9||(int)t.Type==8){onLogin=true;if((bool)t.Enabled)active=true;}
                 if(!onLogin)continue;
                 string path="";
                 if(d.Actions.Count>0&&(int)d.Actions.Item(1).Type==0)path=Environment.ExpandEnvironmentVariables((string)d.Actions.Item(1).Path??"");
                 list.Add(new Source{Key=task.Name,File=path,On=task.Enabled&&active,Kind="Task",Type="计划任务",Info="任务管理"});
                }catch{errors.Add("部分任务");}
            }
            foreach(dynamic child in f.GetFolders(0))if(!Same(child.Name,"Microsoft")) Tasks((object)child,list,errors,level+1);
        }catch{errors.Add("部分任务");}
    }
 }

 public class Change { public string Kind,Key,Old,Next; }
 public class Journal {public List<Change> Changes=new List<Change>(); public string Before,After; public bool Exists; }
 public class Host {
    public virtual string Read(string kind,string key){
        if(kind=="Manager"){
            using(var k=Registry.CurrentUser.OpenSubKey(Inventory.RunKey))return k==null?"":Convert.ToString(k.GetValue(Inventory.Manager,""));
        }
        return Inventory.State(Registry.CurrentUser,kind,key);
    }
    public virtual void Write(string kind,string key,string value){
        if(kind=="Manager"){
            using(var k=Registry.CurrentUser.CreateSubKey(Inventory.RunKey)){
              if(value=="")k.DeleteValue(Inventory.Manager,false);else k.SetValue(Inventory.Manager,value,RegistryValueKind.String);
            }
        }else{
            if(kind!="Run"&&kind!="StartupFolder")throw new Exception("无法识别来源");
            using(var k=Registry.CurrentUser.CreateSubKey(Inventory.Approved+kind)){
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
    public static Plan Load(){return File.Exists(Config)?Unpack(File.ReadAllText(Config)):new Plan();}
    public static List<string> Backups(){
        if(!Directory.Exists(Back))return new List<string>();
        return Directory.GetFiles(Back,"*.json").OrderByDescending(x=>x).ToList();
    }
    public static string Backup(Plan p){string path=Path.Combine(Back,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,5)+".json");Atomic(path,Pack(p));return path;}
    public static bool Hook(){return OS.Read("Manager",Inventory.Manager)==Cmd && Inventory.Enabled(OS.Read("Run",Inventory.Manager));}
    public static string OriginalStatus(Entry e,List<Source> src){
        if(e.Original==null)return "";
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
        p.Check();
        if(Json(Load())!=Json(old))throw new Exception("已应用的配置发生变化，请重新打开程序。");
        string curr=OS.Read("Manager",Inventory.Manager);
        if(curr!=""&&curr!=Cmd)throw new Exception("自启管理器已有其他安装路径，请先处理原入口。");
        var j=new Journal{Before=Pack(old),Exists=File.Exists(Config)};
        foreach(var e in old.Items.Where(x=>x.Original!=null)){
            var orig=e.Original;
            var keep=p.Items.FirstOrDefault(x=>x.Original!=null && x.Original.Id==orig.Id);
            if(keep!=null){keep.Original=Decode<Origin>(Json(orig));continue;}
            var found=src.Find(s=>s.Id==orig.Id);
            if(found!=null&&found.Fingerprint==orig.Fingerprint&&found.State==orig.Disabled)
                AddChange(j,orig.Kind,orig.Key,orig.Before);
        }
        foreach(var e in p.Items){
            if(e.Enabled&&(!File.Exists(e.File)||(!String.IsNullOrWhiteSpace(e.Dir)&&!Directory.Exists(e.Dir))))throw new Exception("请检查 "+e.Name+" 的程序路径与工作目录。");
            if(e.Original!=null){
                var o=e.Original;
                var live=src.Find(s=>s.Id==o.Id);
                if(live==null||!live.Can||live.Fingerprint!=o.Fingerprint||!Inventory.Same(live.File,e.File))
                    throw new Exception(e.Name+" 的原入口已变化或缺失。请先移出该项并保存，再从系统自启项添加。");
                if(live.State!=o.Before && live.State!=o.Disabled){
                    if(live.On!=Inventory.Enabled(o.Before))throw new Exception(e.Name+" 的原开关已被其他软件改动，请移出队列后重新添加。");
                    o.Before=live.State;
                }
                AddChange(j,o.Kind,o.Key,o.Disabled);
            }
            var dup=src.Find(s=>s.On && Inventory.Same(s.File,e.File)&&(e.Original==null||s.Id!=e.Original.Id));
            if(dup!=null && e.Enabled)throw new Exception(e.Name+" 存在其他已开启的自启入口（"+dup.Type+"）。请先处理重复入口，或从系统自启项加入队列。");
        }
        bool enabled=p.Items.Any(e=>e.Enabled);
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
        if(j.Exists!=File.Exists(Config)||Json(Load())!=Json(Unpack(j.Before)))throw new Exception("确认期间配置已改变。");
        foreach(var c in j.Changes)if(OS.Read(c.Kind,c.Key)!=c.Old)throw new Exception("确认期间启动入口已改变，请刷新。");
        Backup(Unpack(j.Before));
        Atomic(JournalPath,Seal(Json(j)));
        try{
            foreach(var c in j.Changes){
                OS.Write(c.Kind,c.Key,c.Next);
                if(OS.Read(c.Kind,c.Key)!=c.Next)throw new Exception("无法核对原启动入口的状态。");
            }
            Atomic(Config,j.After);
            if(Json(Load())!=Json(Unpack(j.After)))throw new Exception("写入验证失败。");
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
    public Func<Entry,bool> Exists=e=>Inventory.Running(e.File);
    public Func<Entry,bool> Launch=Start;
    public Func<bool> Busy=Pressure;
    public List<Source> Sources=new List<Source>();
    public bool Sim;
    static bool Start(Entry e){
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
            var jobs=group.Where(x=>x.Enabled).Select(item=>Task.Run(()=>One(item,n,slots,timer))).ToArray();
            Task.WaitAll(jobs);
         }
        }
    }
    void One(Entry e,int group,SemaphoreSlim slots,Stopwatch elapsed){
        Action<string> say=msg=>Report(e.Name,"第 "+group+" 组 · "+msg+"  (+"+elapsed.Elapsed.TotalSeconds.ToString("0.0")+"s)");
        try {
            if(!File.Exists(e.File)||(!String.IsNullOrWhiteSpace(e.Dir)&&!Directory.Exists(e.Dir))){say("文件或目录缺失");return;}
            if(Sources.Any(s=>s.On&&Inventory.Same(s.File,e.File))){say("原入口仍开启，跳过重复启动");return;}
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

