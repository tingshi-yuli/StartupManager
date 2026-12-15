using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace Morning {
 public partial class MainDesk {
    int target; HashSet<Source> selected=new HashSet<Source>();
    Button addChecked;TextBlock counter;
    List<Source> All(){return sources.Concat(extras).ToList();}
    Entry FromSource(Source s){
       if(s.Package!="")return new Entry{Name=s.Title,Package=s.Package,File=s.File};
       var existing=applied.Items.FirstOrDefault(e=>e.Original!=null&&e.Original.Id==s.Id);
       if(existing!=null)return existing.Clone();
       return new Entry{Name=s.Title,File=s.File,Args=s.Args,Dir=Directory.Exists(s.Dir)?s.Dir:"",Original=s.Real?s.ToOrigin():null,Enabled=true};
    }
    void Seed(){
        plan.Batches.Clear();var first=plan.Add("网络与桌面工具");var chat=plan.Add("常用应用",2);var rest=plan.Add("其他登录应用",5);
        string issue;extras=Inventory.Extra(out issue,false);extraWarning=issue;
        var available=All().Where(x=>x.Can&&x.On&&!Inventory.Global(x.Kind)).ToList();
        foreach(var s in available.OrderBy(x=>Inventory.Same(Path.GetFileName(x.File),"clash-verge.exe")?0:Inventory.Same(Path.GetFileName(x.File),"windhawk.exe")?1:2)){
            if(plan.Items.Any(other=>Inventory.Same(other.File,s.File)))continue;
            var n=Path.GetFileName(s.File).ToLowerInvariant();
            if(s.Kind=="Task"&&n!="clash-verge.exe")continue;
            if(All().Any(x=>x.Real&&x.On&&x.Id!=s.Id&&Inventory.Same(x.File,s.File)))continue;
            var e=FromSource(s);e.BatchId=new[]{"clash-verge.exe","windhawk.exe","listary.exe"}.Contains(n)?first.Id:(n=="qq.exe"||n=="weixin.exe"||n=="token monitor.exe")?chat.Id:rest.Id;
            if(n=="windhawk.exe")e.Name="Windhawk";
            if((n=="qq.exe"&&e.Args=="/background")||(n=="weixin.exe"&&e.Args=="-autorun"))e.Args="";
            plan.Items.Add(e);
        }
        var monitor=Inventory.OpenApps().FirstOrDefault(x=>Inventory.Same(Path.GetFileName(x.File),"Token Monitor.exe"));
        if(monitor==null)try{
          string shortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Token Monitor.lnk");
          if(File.Exists(shortcut)){
            dynamic sh=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            string f=sh.CreateShortcut(shortcut).TargetPath;
            if(File.Exists(f))monitor=new Source{Key="Token Monitor",File=f,Kind="Program"};
          }
        }catch{}
        if(monitor!=null&&!plan.Items.Any(x=>Inventory.Same(x.File,monitor.File))){var add=FromSource(monitor);add.BatchId=chat.Id;plan.Items.Add(add);}
        plan.WorkspaceFile=DefaultWorkspace();plan.RestoreWorkspace=File.Exists(plan.WorkspaceFile);
        plan.Normalize();
    }
    static string DefaultWorkspace(){return Path.GetFullPath(Path.Combine(Store.Root,"..","工作区","工作区管理.exe"));}
    void StoreDraft(bool export){
        try{
           string path=Store.DraftFile;
           if(export){
            var dlg=new Microsoft.Win32.SaveFileDialog{Filter="启动方案 (*.json)|*.json",FileName="启动方案-"+DateTime.Now.ToString("yyyyMMdd")+".json"};
            if(dlg.ShowDialog(this)!=true)return;path=dlg.FileName;
           }
           Store.Export(plan,path);
           if(!export)firstView=Store.Json(plan);
           State(export?"已导出 JSON，未改系统":"草稿已保存，下次打开继续编辑。系统未更改。");
        }catch(Exception ex){Warn(ex.Message);}
    }
    void ImportDraft(){
        var dlg=new Microsoft.Win32.OpenFileDialog{Filter="启动草稿 (*.json)|*.json"};
        if(dlg.ShowDialog(this)!=true)return;
        try{var copy=Store.Import(dlg.FileName);plan=copy;target=0;Go(0);State("已载入 JSON，请先核对路径和参数。未改系统。");}catch(Exception ex){Warn(ex.Message);}
    }
    void EditBatch(Batch b){
        var w=new Window{Width=444,Height=340,Owner=this,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Title="分组设置",FontFamily=FontFamily,FontSize=13,Background=C(Paper),WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var name=Input(b.Name);var delay=Input(b.Seconds.ToString());var ok=Btn("保存到队列",()=>{
          int sec;if(!Int32.TryParse(delay.Text,out sec)||sec<0||sec>3600||name.Text.Trim()==""||name.Text.Length>32){MessageBox.Show(w,"填写 1–32 字的组名和 0–3600 秒的延迟。");return;}
          b.Name=name.Text.Trim();b.Seconds=sec;w.DialogResult=true;
        },true);
        var bar=H(Btn("取消",()=>w.DialogResult=false),Gap(ok,9));bar.HorizontalAlignment=HorizontalAlignment.Right;
        w.Content=Gap(Fill(V(T("分组设置",19,Ink,true),Field("组名",name),Field("整组等待（秒）",delay)),Gap(Wrap("上一组结束后再等待这段时间。组内应用同时开始计时。",12),0,10),bar),20,18,20,18);
        if(w.ShowDialog()==true){if(!plan.Batches.Contains(b))plan.Batches.Add(b);Go(0);}
    }
    void AttachDrop(FrameworkElement tile,Batch b,Entry before=null){
        tile.AllowDrop=true;
        tile.DragOver+=(s,e)=>{if(e.Data.GetDataPresent("Morning.Item")){e.Effects=DragDropEffects.Move;tile.Opacity=.69;e.Handled=true;
           double y=e.GetPosition(queueList).Y;if(y<36)queueList.ScrollToVerticalOffset(queueList.VerticalOffset-13);if(y>queueList.ActualHeight-36)queueList.ScrollToVerticalOffset(queueList.VerticalOffset+13);}};
        tile.DragLeave+=(s,e)=>tile.Opacity=1;
        tile.Drop+=(s,e)=>{tile.Opacity=1;if(e.Data.GetDataPresent("Morning.Item")){
            var item=plan.Items.FirstOrDefault(x=>x.Id==(string)e.Data.GetData("Morning.Item"));
            if(item!=null){plan.Place(item,b,before);Go(0);}e.Handled=true;
        }};
    }
    void Pick(int idx){target=idx;query="";mode="全部来源";Go(1);}
    FrameworkElement QueuePage(){
        plan.Normalize();
        var h=Head("启动队列",plan.Items.Count(x=>x.Enabled)+" 项启用   /   "+plan.Batches.Count+" 组   /   同组并行，按组依次执行",
           Gap(Btn("模拟",Simulate,false,"\uE768"),0,0,8),Gap(Btn("新建组",()=>EditBatch(new Batch{Name="分组 "+(plan.Batches.Count+1)})),0,0,8),Btn("添加应用",()=>Pick(plan.Batches.Count-1),true,"\uE710"));
        var content=V();
        for(int i=0;i<plan.Batches.Count;i++){
            int index=i;Batch b=plan.Batches[i];var members=plan.Items.Where(x=>x.BatchId==b.Id).ToList();
            var up=Small("\uE74A","整组上移",()=>{plan.Move(index,index-1);Go(0);});up.IsEnabled=i>0;
            var dn=Small("\uE74B","整组下移",()=>{plan.Move(index,index+1);Go(0);});dn.IsEnabled=i<plan.Batches.Count-1;
            var drop=Small("\uE74D","删除空分组",()=>{if(members.Count==0&&plan.Batches.Count>1){plan.Batches.Remove(b);Go(0);}});drop.IsEnabled=members.Count==0&&plan.Batches.Count>1;
            var caption=Cols("a * a",Gap(Pill((i+1).ToString("00")),0,0,10),T(b.Name+"  ·  "+members.Count,14,Ink,true),
               H(Gap(Btn(b.Seconds==0?"立即开始":"等待 "+b.Seconds+" 秒",()=>EditBatch(b),false,"\uE823"),0,0,7),up,dn,Small("\uE70F","组名与延迟",()=>EditBatch(b)),drop,Small("\uE710","添加到本组",()=>Pick(index))));
            var list=V(Box(Gap(caption,13,8,10,8),"#E7F4F2",0,8));
            if(members.Count==0)list.Children.Add(Gap(T("拖动应用到这里，或点击右侧 ＋ 批量选择",12,Soft),18,17,0,17));
            foreach(var e in members){
                int idx=plan.Items.IndexOf(e);
                string hint=e.Observe!=""?"原生依赖 · 最长等 "+e.Timeout+" 秒":e.Original==null?"手动添加":e.Original.Kind=="Task"?"登录任务":Inventory.Category(e.Original.Kind)=="Run"?"注册表":"启动文件夹";
                if(e.Original!=null&&Inventory.Global(e.Original.Kind))hint+=" · 全机";
                var details=V(T(e.Name,13.5,Ink,true),Gap(T(hint,11.5,Sub),0,2));details.ToolTip=e.File;
                var moveUp=Small("\uE74A","移到上一组",()=>{plan.Shift(e,-1);Go(0);});moveUp.IsEnabled=i>0;
                var moveDn=Small("\uE74B","移到下一组",()=>{plan.Shift(e,1);Go(0);});moveDn.IsEnabled=i<plan.Batches.Count-1;
                var edit=Small("\uE70F","编辑",()=>EditOne(e,false));edit.IsEnabled=e.Observe=="";
                var act=H(moveUp,moveDn,edit,Small("\uE711","移出队列，应用后恢复原入口",()=>{plan.Remove(e);Go(0);}));
                var row=Cols("28 38 * 94 85 58 122",Glyph("\uE700",13,Soft),Logo(e.File??"",25),details,
                   T(e.Observe!=""?"仅等待":e.Delay>0?"额外 "+e.Delay+" 秒":"跟随整组",12.5,Sub),
                   T(e.Observe!=""?"原生管理":Mode(e.Mode),12.5,Sub),Switch(e.Enabled,"队列开关 · "+e.Name,on=>{e.Enabled=on;Go(0);}),act);
                var tile=Box(Gap(row,15,8,9,8),"White",0,0,Line);tile.BorderThickness=M(0,1,0,0);
                tile.MouseLeftButtonDown+=(s,a)=>{if(a.ClickCount==2&&e.Observe==""){EditOne(e,false);a.Handled=true;return;}down=a.GetPosition(tile);dragging=e;};
                tile.MouseMove+=(s,a)=>{if(a.LeftButton!=MouseButtonState.Pressed){dragging=null;return;}
                   if(dragging==e&&Math.Abs(a.GetPosition(tile).Y-down.Y)>=4){dragging=null;DragDrop.DoDragDrop(tile,new DataObject("Morning.Item",e.Id),DragDropEffects.Move);}};
                tile.PreviewMouseLeftButtonUp+=(s,a)=>dragging=null;
                AttachDrop(tile,b,e);list.Children.Add(tile);
            }
            var group=Box(list,"White",0,9,Line);AttachDrop(group,b);content.Children.Add(Gap(group,0,0,3,12));
        }
        queueList=Scroll(content);
        var link=Switch(plan.RestoreWorkspace,"队列结束后恢复工作区",on=>{plan.RestoreWorkspace=on;if(plan.WorkspaceFile=="")plan.WorkspaceFile=DefaultWorkspace();State();});
        var tip=Gap(Cols("* a",H(link,Gap(T("完成后按屏幕归位",12.5,Sub),9)),H(Btn("导入 JSON",ImportDraft),Gap(Btn("导出 JSON",()=>StoreDraft(true)),8))),0,10,0,0);
        var pane=Fill(h,queueList,tip);pane.AllowDrop=true;pane.Drop+=(s,x)=>{if(x.Data.GetDataPresent(DataFormats.FileDrop))foreach(string f in (string[])x.Data.GetData(DataFormats.FileDrop))AddFile(f);};
        return pane;
    }
    void EditOne(Entry e,bool fresh){
        if(fresh)e.BatchId=plan.Batches.Last().Id;
        var dialog=new Edit(this,e,fresh,plan.Batches,x=>{
            var copy=Store.Decode<Plan>(Store.Json(plan));if(fresh)copy.Items.Add(x);else copy.Items[plan.Items.IndexOf(e)]=x;copy.Check();
        });
        if(dialog.ShowDialog()!=true)return;
        if(dialog.DeleteItem)plan.Remove(e);else if(fresh)plan.Items.Add(dialog.Item);else plan.Items[plan.Items.IndexOf(e)]=dialog.Item;
        Go(0);
    }
    void AddSelected(){
        var chosen=selected.ToList();int added=0;
        foreach(var source in chosen){
          var s=source;
          if(s.Kind=="Program")s=All().FirstOrDefault(x=>x.Real&&x.On&&Inventory.Same(x.File,source.File))??All().FirstOrDefault(x=>x.Real&&x.Can&&Inventory.Same(x.File,source.File))??source;
          if(s.Can){
             if(plan.Items.Any(x=>x.Observe==""&&(s.Package!=""?x.Package==s.Package:Inventory.Same(x.File,s.File))))continue;
             var e=FromSource(s);e.BatchId=plan.Batches[target].Id;plan.Items.Add(e);added++;
          }else if(Inventory.CanWait(s)&&!plan.Items.Any(x=>x.Observe==s.Id)){
             plan.Items.Add(new Entry{Name=s.Title.Length>97?s.Title.Substring(0,97):s.Title,Observe=s.Id,Package=s.Package,File=Inventory.LocalExe(s.File)?s.File:"",BatchId=plan.Batches[target].Id,Timeout=12});added++;
          }
        }
        selected.Clear();Go(0);State("已加入 "+added+" 项，已在队列的应用自动去重。尚未应用。");
    }
    void LoadExtra(){
        if(scanning||loaded)return;scanning=true;
        Task.Run(()=>{
            string err;var found=Inventory.Extra(out err);
            Dispatcher.BeginInvoke(new Action(()=>{extras=found;extraWarning=err;loaded=true;scanning=false;if(tab==1)DrawSources();State();}));
        });
    }
    StackPanel srcRows;
    FrameworkElement SourcePage(){
        var h=Head("应用与自启项","批量选择应用，再加入一个组。原生服务和驱动只作为等待条件。",
          Gap(Btn("从文件添加",()=>AddFile(null)),0,0,8),Btn("刷新",()=>{selected.Clear();RefreshAll();},false,"\uE72C"));
        var search=Input(query);search.ToolTip="搜索应用、入口或路径";
        var select=new ComboBox{ItemsSource=new[]{"全部来源","可调度","已启用","已停用","已开应用","开始菜单","商店应用","关联进程","用户注册表","系统注册表","启动文件夹","软件计划任务","Windows 任务","应用包","自动服务","驱动","RunOnce","策略启动"},SelectedItem=mode};
        target=Math.Max(0,Math.Min(target,plan.Batches.Count-1));
        var dest=new ComboBox{ItemsSource=plan.Batches.Select((b,i)=>(i+1)+"  "+b.Name).ToList(),SelectedIndex=target};
        dest.SelectionChanged+=(s,a)=>{if(dest.SelectedIndex>=0)target=dest.SelectedIndex;};
        addChecked=Btn("加入所选",AddSelected,true);
        srcRows=V();counter=T("",12,Sub);
        search.TextChanged+=(s,a)=>{query=search.Text;DrawSources();};select.SelectionChanged+=(s,a)=>{mode=select.SelectedItem.ToString();DrawSources();};
        var bar=Cols("55 * 165 172 104",T("搜索",13,Sub),search,Gap(select,10),Gap(dest,10),Gap(addChecked,8));
        DrawSources();LoadExtra();
        return Fill(V(h,bar,Gap(counter,0,10,0,9)),Box(Scroll(srcRows),"White",0,9,Line),Gap(Cols("* a",T("全机开关需管理员权限，依赖项不改动原生入口。",12,Sub),H(Btn("Windows 启动设置",()=>Process.Start(new ProcessStartInfo("ms-settings:startupapps"){UseShellExecute=true})),Gap(Btn("任务计划",()=>Process.Start("taskschd.msc")),7),Gap(Btn("服务",()=>Process.Start("services.msc")),7))),0,8));
    }
    void DrawSources(){
        srcRows.Children.Clear();var all=All();
        var list=all.Where(x=>(x.Key+" "+x.Title+" "+x.File).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0&&
           (mode=="全部来源"||mode==x.Type||(mode=="启动文件夹"&&x.Type.Contains("启动文件夹"))||mode=="可调度"&&x.Can||mode=="已启用"&&x.On||mode=="已停用"&&!x.On&&x.Kind!="Program"))
           .OrderByDescending(x=>x.Can&&x.Kind!="Program").ThenByDescending(x=>x.On&&x.Can).ThenByDescending(x=>x.Kind=="Program").ThenBy(x=>x.Type).ThenBy(x=>x.Title).ToList();
        Action count=()=>{
           counter.Text=list.Count+" 条结果   ·   自启入口 "+all.Count(x=>x.Kind!="Program"&&x.Kind!="Child")+"   ·   候选 "+all.Count(x=>x.Kind=="Program")+"   ·   关联 "+all.Count(x=>x.Kind=="Child")+"   ·   已选 "+selected.Count+(!loaded?"   正在读取…":warning+extraWarning==""?"":"   读取受限 "+warning+" "+extraWarning);
           addChecked.IsEnabled=selected.Count>0;
        };count();
        foreach(var src in list){
            var s=src;
            if(src.Kind=="Program")s=all.FirstOrDefault(x=>x.Real&&x.On&&Inventory.Same(x.File,src.File))??src;
            var existing=plan.Items.FirstOrDefault(x=>s.Can?x.Observe==""&&(s.Package!=""?x.Package==s.Package:Inventory.Same(x.File,s.File)):x.Observe==s.Id);
            string action=s.Can?(Inventory.Global(s.Kind)?"全机调度":"选择应用"):Inventory.CanWait(s)?"等待就绪":"系统管理";
            var box=new CheckBox{IsChecked=selected.Contains(src),VerticalAlignment=VerticalAlignment.Center,IsEnabled=existing==null&&(s.Can||Inventory.CanWait(s))};
            box.Click+=(o,e)=>{if(box.IsChecked==true)selected.Add(src);else selected.Remove(src);count();};
            var label=existing!=null?"队列中":action;var b=Btn(label,()=>{
               if(existing!=null){if(existing.Observe=="")EditOne(existing,false);else Go(0);return;}
               if(!box.IsEnabled){Process.Start(new ProcessStartInfo("ms-settings:startupapps"){UseShellExecute=true});return;}
               if(box.IsChecked==true)selected.Remove(src);else selected.Add(src);box.IsChecked=selected.Contains(src);count();
            });
            b.ToolTip=s.Can?"选择后点击上方“加入所选”":s.Info+" · "+(Inventory.CanWait(s)?"加入等待条件，不修改系统开关":"打开系统启动设置");
            var title=T(src.Title,13,Ink,true);title.ToolTip=src.Key;
            string detail=src.Kind=="Service"||src.Kind=="Driver"||src.Kind=="Child"?src.Info+" · "+src.Key:src.File;
            var path=T(detail,11.5,Soft);path.ToolTip=detail;
            bool managed=applied.Items.Any(x=>x.Original!=null&&x.Original.Id==src.Id);
            var line=Cols("29 * 114 84 107",box,V(title,Gap(path,0,3)),T(src.Type,12,Sub),Pill(src.Kind=="Program"?"候选":managed&&src.On?"重复入口":managed?"已接管":src.On?"已启用":"已停用",src.On&&!managed),b);
            var row=Box(Gap(line,14,8,14,8),"White",0,0,Line);row.BorderThickness=M(0,0,0,1);srcRows.Children.Add(row);
        }
        if(list.Count==0)srcRows.Children.Add(EmptySource());
    }
    FrameworkElement EmptySource(){return Gap(T("暂无匹配的入口，可切换来源或刷新。",13,Sub),24,24,24,24);}
 }
}
