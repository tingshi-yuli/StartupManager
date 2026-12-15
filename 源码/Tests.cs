using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
namespace Morning {
 public class MemoryHost:Host {
    public Dictionary<string,string> Keys=new Dictionary<string,string>();
    public bool ThrowNext;
    public override string Read(string k,string n){string v;return Keys.TryGetValue(k+"|"+n,out v)?v:"";}
    public override void Write(string k,string n,string value){
        if(ThrowNext&&k=="Manager"){ThrowNext=false;throw new Exception("模拟写入失败");}
        if(value=="")Keys.Remove(k+"|"+n);else Keys[k+"|"+n]=value;
    }
 }
 public class Tests {
    static void Assert(bool value,string name){if(!value)throw new Exception("FAIL  "+name);Console.WriteLine("PASS  "+name);}
    static string scratch;
    static void Render(Window w,string name,int width,int height){
        var e=(FrameworkElement)w.Content;
        e.Width=width;e.Height=height;
        e.Measure(new Size(width,height));e.Arrange(new Rect(0,0,width,height));e.UpdateLayout();
        var img=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        var dv=new DrawingVisual();using(var dc=dv.RenderOpen()){
            dc.DrawRectangle(w.Background,null,new Rect(0,0,width,height));
            dc.DrawRectangle(new VisualBrush(e){AutoLayoutContent=false,Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top},null,new Rect(0,0,width,height));
        }
        img.Render(dv);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
        using(var fs=File.Create(Path.Combine(scratch,name+".png")))enc.Save(fs);
        Console.WriteLine("Rendered "+name);
    }
    static IEnumerable<T> Find<T>(DependencyObject el) where T:DependencyObject{
       if(el is T)yield return (T)el;
       for(int i=0;i<VisualTreeHelper.GetChildrenCount(el);i++)foreach(var x in Find<T>(VisualTreeHelper.GetChild(el,i)))yield return x;
    }
    static void CheckEngine(){
        string[] paths={"notepad.exe","cmd.exe","winver.exe","where.exe"};
        var plan=new Plan{Limit=2};
        foreach(var file in paths)plan.Items.Add(new Entry{Name=file,File=Path.Combine(Environment.SystemDirectory,file)});
        plan.Items[2].Join=true;
        var cache=Store.Pack(plan);Assert(Store.Json(Store.Unpack(cache))==Store.Json(plan)&&!cache.Contains("notepad"),"protected plan round trip");
        plan.Move(0,2);Assert(plan.Groups().Count==3&&plan.Groups()[2][0].Name==paths[0],"reorder entire groups");
        plan.Move(2,0);
        var temp=plan.Items[0];plan.Shift(temp,1);Assert(plan.Groups()[1].Contains(temp),"item crosses group");plan.Place(temp,plan.Batches[0]);
        Store.Export(plan,Store.DraftFile);Assert(Store.Json(Store.Import(Store.DraftFile))==Store.Json(plan)&&!Store.Hook(),"draft can be edited without applying");File.Delete(Store.DraftFile);
        var calls=new List<string>();var logs=new List<string>();var events=new List<string>();
        var runner=new Runner{Exists=x=>false,Report=(a,b)=>{lock(logs)logs.Add(b);},Launch=x=>{lock(calls)calls.Add(x.Name);return true;}};
        int entered=0;var together=new ManualResetEventSlim(false);
        runner.Launch=x=>{
            lock(events)events.Add("start "+x.Name);
            if(x.Name==paths[1]||x.Name==paths[2]){
                if(Interlocked.Increment(ref entered)==2)together.Set();
                if(!together.Wait(4000))throw new Exception("no parallel");
            }
            lock(events)events.Add("done "+x.Name);
            return true;
        };
        runner.Run(plan);
        Assert(events.Count==8&&events[1]=="done "+paths[0]&&events[6]=="start "+paths[3]&&together.IsSet,"two parallel jobs within ordered groups");
        plan.Items[1].Enabled=false;plan.Items[0].Delay=1;
        runner.Exists=x=>x.Name==paths[2];runner.Launch=x=>{lock(calls)calls.Add(x.Name);if(x.Name==paths[0])throw new Exception();return true;};
        var timer=Stopwatch.StartNew();runner.Run(plan);
        Assert(timer.ElapsedMilliseconds>=980&&calls.SequenceEqual(new[]{paths[0],paths[3]})&&logs.Any(m=>m.Contains("失败")),"delay, disabled, skip running, failure isolation");
        calls.Clear();runner.Sim=true;runner.Run(plan);Assert(calls.Count==0,"dry run cannot launch");
        runner.Sim=false;plan.Items[0].Delay=0;plan.Items[0].Wait="MissingQueueFixture42";plan.Items[0].Timeout=1;
        runner.Run(plan);Assert(calls.Count==1&&calls[0]==paths[3]&&logs.Any(x=>x.Contains("超时")),"wait timeout continues other group");
        plan.Items[0].Wait="where.exe";bool refused=false;try{plan.Check();}catch{refused=true;}Assert(refused,"reject forward dependency");
        var item=new Entry{File=Path.Combine(Environment.SystemDirectory,"notepad.exe"),Name="fixture"};
        var src=new Source{Kind="Run",Key="Fixture",Can=true,On=true,File=item.File,Fingerprint="test",State=Convert.ToBase64String(new byte[]{2,0,0,0,0,0,0,0,0,0,0,0})};
        item.Original=src.ToOrigin();
        var host=(MemoryHost)Store.OS;
        var staged=Store.Prepare(new Plan(),new Plan(),new List<Source>());
        Store.Atomic(Store.Config,Store.Pack(new Plan()));bool busy=false;try{Store.Commit(staged);}catch{busy=true;}
        Assert(busy,"detect config change after preview");File.Delete(Store.Config);host.Write("Run","Fixture",src.State);
        var target=new Plan{Items=new List<Entry>{item}};
        var source=new List<Source>{src};var journal=Store.Prepare(new Plan(),target,source);
        host.ThrowNext=true;bool rolled=false;
        try{Store.Commit(journal);}catch{rolled=true;}
        Assert(rolled&&host.Read("Run","Fixture")==src.State&&!Store.Hook()&&!File.Exists(Store.Config)&&!File.Exists(Store.JournalPath),"rollback on simulated second write failure");
        Store.Commit(journal);
        Assert(Store.Hook()&&!Inventory.Enabled(host.Read("Run","Fixture"))&&Store.Load().Items.Count==1,"apply transaction using in-memory registry");
        src.On=false;src.State=host.Read("Run","Fixture");
        Store.Commit(Store.Prepare(Store.Load(),new Plan(),source));
        Assert(!Store.Hook()&&Inventory.Enabled(host.Read("Run","Fixture"))&&Store.Load().Items.Count==0,"original switch restored after removing entry");
        Assert(Store.Backups().Count>=2,"recoverable backups");
        string exe=Path.Combine(scratch,"QueueFixture.exe");
        File.Copy(Store.Exe,exe,true);
        string marker=Path.Combine(scratch,"started.ok");
        var launch=new Entry{File=exe,Args="--fixture",Dir=scratch,Name="test",Mode=2};
        var automated=new Plan{Items=new List<Entry>{launch}};
        var sequence=new List<string>();var fake=new Runner{Restore=x=>sequence.Add("workspace"),Launch=e=>{sequence.Add("app");return true;},Exists=e=>false,Report=(a,b)=>{}};
        automated.RestoreWorkspace=true;automated.WorkspaceFile=Path.Combine(scratch,"工作区管理.exe");automated.WorkspaceWait=0;
        fake.Run(automated);Assert(sequence.SequenceEqual(new[]{"app","workspace"}),"workspace only after queue");automated.RestoreWorkspace=false;
        Store.Commit(Store.Prepare(Store.Load(),automated,new List<Source>()));
        Assert(Store.Hook()&&Program.Main(new[]{"--login"})==0,"login entry point with isolated plan and in-memory hook");
        for(int n=0;n<50&&!File.Exists(marker);n++)Thread.Sleep(100);
        Assert(File.Exists(marker)&&File.ReadAllText(marker)=="OK","real isolated child executable started with working directory");
        var lines=String.Join("\n",Directory.GetFiles(Store.Logs,"*.log").Select(File.ReadAllText));
        Assert(lines.Contains("已发起启动")&&lines.Contains("已结束")&&!lines.Contains("--fixture")&&!lines.Contains(scratch),"log completion without command line or path");
        Store.Commit(Store.Prepare(Store.Load(),new Plan(),new List<Source>()));
        Assert(!Store.Hook()&&Program.Main(new[]{"--login"})!=0,"inactive hook stops login runner");
    }
    [STAThread] public static int Main(string[] args){
        if(args.Length==1&&args[0]=="--fixture"){
            if(Path.GetFileName(Environment.CurrentDirectory).StartsWith("QueueLab-"))File.WriteAllText("started.ok","OK");
            return 0;
        }
        try{
           scratch=Path.Combine(Path.GetTempPath(),"QueueLab-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(scratch);Console.WriteLine(scratch);
           Store.Root=scratch;Store.OS=new MemoryHost();
           string guide=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Store.Exe)),"使用说明.md");
           if(File.Exists(guide))File.Copy(guide,Path.Combine(scratch,"使用说明.md"));
           var app=Program.NewApp();
           var ui=new MainDesk();
           Console.WriteLine("sources "+ui.sources.Count+" eligible "+ui.sources.Count(s=>s.Can)+" suggested "+ui.plan.Items.Count);
           Console.WriteLine("first group "+String.Join(" ",ui.plan.Groups()[0].Select(x=>x.Name)));
           Console.WriteLine("initial eligible tasks "+ui.extras.Count(s=>s.Kind=="Task"&&s.Can));
           ui.plan.RestoreWorkspace=false;
           try{var x=Store.Prepare(ui.applied,ui.plan,ui.sources.Concat(ui.extras).ToList());Console.WriteLine("Proposed entry count "+x.Changes.Count);}catch(Exception ex){throw new Exception("Preview failed "+ex.Message);}
           Render(ui,"queue",1130,710);
           ui.Go(1);Render(ui,"inventory",1100,682);
           for(int i=2;i<=5;i++){ui.Go(i);Render(ui,"tab"+i,998,607);}
           ui.Go(0);Render(ui,"compact",934,525);
           if(ui.plan.Items.Count>1&&ui.plan.Batches[0].Id==ui.plan.Items[0].BatchId){
              var item=ui.plan.Items[0];ui.plan.Shift(item,1);ui.Go(0);Assert(ui.plan.Groups()[1].Contains(item),"editor updates queue order");
              Render(ui,"reordered",1100,650);
              var sw=Find<CheckBox>((DependencyObject)ui.Content).First();
              bool on=ui.plan.Items[0].Enabled;
              sw.IsChecked=!on;sw.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
              Assert(ui.plan.Items[0].Enabled!=on,"switch edits draft");
              var edit=new Edit(null,ui.plan.Items[0],false,ui.plan.Batches,x=>{});
              Render(edit,"edit",604,750);
           }
           Assert(!File.Exists(Store.Config),"opening and editing without apply does not change configuration");
           CheckEngine();
           string issues;var ext=Inventory.Extra(out issues);
           Console.WriteLine(String.Join(", ",ext.GroupBy(s=>s.Type).Select(g=>g.Key+"="+g.Count())));
           Console.WriteLine("Additional entries "+ext.Count+" Tasks "+ext.Count(s=>s.Kind=="Task")+" WeChatFileMigration="+ext.Any(s=>s.Key.EndsWith("WeChat File Migration"))+" Problems="+issues);
           Console.WriteLine("ALL PASS");return 0;
        }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
    }
 }
}

