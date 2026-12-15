using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Runtime.InteropServices;
using System.Management;

namespace Morning {
 public static class Catalog {
    const string prefix=@"shell:AppsFolder\";
    public static bool Valid(string id){
        return !String.IsNullOrWhiteSpace(id)&&System.Text.RegularExpressions.Regex.IsMatch(id,@"^[a-zA-Z0-9_.-]+_[a-zA-Z0-9]+![a-zA-Z0-9_.-]+$");
    }
    public static bool DisabledBySystem(List<Source> items,string id){
        return items.Any(s=>s.Kind=="AppX"&&s.On&&id.StartsWith(s.File+"!",StringComparison.OrdinalIgnoreCase));
    }
    public static void AddApps(List<Source> list,List<string> err){
        try{
          dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
          dynamic folder=shell.NameSpace("shell:AppsFolder");
          foreach(dynamic raw in folder.Items()){
             string id=raw.Path;if(!Valid(id))continue;
             string family=id.Split('!')[0],name=raw.Name;
             var same=list.Where(s=>s.Kind=="AppX"&&s.File==family).ToList();
             var eligible=!DisabledBySystem(list,id);
             foreach(var app in same){
                 if(app.Package!="")continue;
                 app.Label=name;app.Package=id;app.Can=eligible;app.Info=eligible?"按应用身份启动":"由 Windows 启动";
             }
             list.Add(new Source{Kind="Program",Key=id,Package=id,Label=name,Type="商店应用",Can=eligible,File=family,Info=eligible?"按应用身份启动":"原生入口已启用"});
          }
        }catch{err.Add("商店应用");}
    }
    [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint mask,bool inherit,int pid);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern int GetPackageFamilyName(IntPtr h,ref int length,StringBuilder name);
    public static bool PackageRunning(string family){
        int session=Process.GetCurrentProcess().SessionId;
        foreach(var proc in Process.GetProcesses())using(proc)try{
           if(proc.SessionId!=session)continue;
           IntPtr h=OpenProcess(4096,false,proc.Id);if(h==IntPtr.Zero)continue;
           try{var name=new StringBuilder(300);int n=name.Capacity;if(GetPackageFamilyName(h,ref n,name)==0&&Inventory.Same(family,name.ToString()))return true;}finally{CloseHandle(h);}
        }catch{}
        return false;
    }
    public static bool Launch(string id){
        if(!Valid(id))throw new Exception("应用身份无效");
        using(Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),prefix+id){UseShellExecute=true})){}
        return true;
    }
    public static List<string> LoginEvents(){
        var rows=new List<string>();
        try{
            var query=new EventLogQuery("Microsoft-Windows-Shell-Core/Operational",PathType.LogName,"*[System[(EventID=9707 or EventID=62408)]]"){ReverseDirection=true};
            using(var reader=new EventLogReader(query)){
                DateTime? recent=null;
                for(int i=0;i<150;i++)using(var e=reader.ReadEvent()){
                    if(e==null||!e.TimeCreated.HasValue)break;
                    DateTime date=e.TimeCreated.Value;
                    if(recent==null)recent=date;
                    if((recent.Value-date).TotalMinutes>12)break;
                    string cmd=Convert.ToString(e.Properties.First().Value);
                    var m=System.Text.RegularExpressions.Regex.Match(cmd,@"(?i)([^\\/:*?""<>|]+\.exe)\b");
                    if(m.Success)rows.Add(date.ToString("MM-dd HH:mm:ss")+"\t"+m.Groups[1].Value.Trim()+"\tShell-Core 发起");
                }
            }
        }catch{}
        rows.Reverse();return rows;
    }
    public static void Related(List<Source> items,List<string> err){
        try{
            var parents=new Dictionary<uint,string>();
            var known=new HashSet<string>(items.Where(x=>x.Real&&x.On&&Inventory.LocalExe(x.File)).Select(x=>x.File),StringComparer.OrdinalIgnoreCase);
            using(var q=new ManagementObjectSearcher("SELECT ProcessId,Name FROM Win32_Service WHERE StartMode='Auto' AND State='Running'"))
            using(var rows=q.Get())foreach(ManagementObject s in rows){uint id=(uint)s["ProcessId"];if(id!=0&&!parents.ContainsKey(id))parents.Add(id,(string)s["Name"]);}
            using(var q=new ManagementObjectSearcher("SELECT ProcessId,ParentProcessId,Name,ExecutablePath FROM Win32_Process"))
            using(var rows=q.Get()){
                var list=rows.Cast<ManagementObject>().Select(o=>new{Id=(uint)o["ProcessId"],Parent=(uint)o["ParentProcessId"],File=(string)o["ExecutablePath"],Name=(string)o["Name"]}).ToList();
                foreach(var a in list)if(known.Contains(a.File))parents[a.Id]=a.Name;
                foreach(var group in list.Where(x=>Inventory.LocalExe(x.File)&&!Inventory.Protected(x.File)&&!known.Contains(x.File)&&parents.ContainsKey(x.Parent)).GroupBy(x=>x.File)){
                    var first=group.First();if(first.Name==parents[first.Parent]||Inventory.Same(first.File,Store.Exe))continue;
                    items.Add(new Source{Kind="Child",Key=first.Name,Type="关联进程",On=true,Info="父进程 / 服务 · "+parents[first.Parent],File=first.File});
                }
            }
        }catch{err.Add("进程关联");}
    }
 }
}