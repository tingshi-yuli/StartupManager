using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Threading;

namespace Morning
{
    public partial class Editor : Desk
    {
        internal Checklist plan;
        string saved;
        TextBlock count, status, progress;
        Button undoButton;
        ScrollViewer scroll;
        readonly StackPanel body=V();
        readonly HashSet<AppRequest> expanded=new HashSet<AppRequest>();
        readonly Dictionary<string,string> iconPaths=new Dictionary<string,string>();
        readonly Dictionary<object,FrameworkElement> targets=new Dictionary<object,FrameworkElement>();
        readonly HashSet<TextBox> invalid=new HashSet<TextBox>();
        Action undo;
        object moving;
        readonly string dragKey="Checklist."+Guid.NewGuid().ToString("N");

        public Editor(Files store,Checklist initial)
        {
            files=store;
            plan=initial;
            saved=Format.Json(plan);
            Title="开机自启配置";
            Width=Math.Min(970,SystemParameters.WorkArea.Width-34);
            Height=Math.Min(Math.Min(1230,Math.Max(705,530+initial.All().Count()*42+initial.启动分组.Count*59)),SystemParameters.WorkArea.Height-36);
            MinWidth=730;MinHeight=525;
            count=T("",12,Sub);
            progress=T("",12,Teal,true);
            status=T("",12.5,Sub);
            var brand=H(new Image{Source=Icon,Width=40,Height=40},
                Gap(V(T("开机自启配置",22,Ink,true),Gap(count,0,3)),12));
            var top=Cols("* a",brand,H(progress,Gap(Btn("添加应用",()=>AddApps(null),true,"\uE710"),19)));
            var header=Box(Gap(top,25,17,25,17),"White",0,0,Line);
            header.BorderThickness=M(0,0,0,1);
            scroll=Scroll(Gap(body,24,16,21,20));
            var history=Btn("历史清单",History,false,"\uE81C");
            undoButton=Small("\uE7A7","撤销上次移除",Undo);
            undoButton.Visibility=Visibility.Collapsed;
            var bar=Cols("a * a",H(history,Gap(undoButton,8)),Gap(status,16,0,10),
                H(Btn("预览清单",Preview,false,"\uE8A1"),Gap(Btn("保存配置",Save,true,"\uE74E"),10)));
            var footer=Box(Gap(bar,24,15,24,15),"White",0,0,Line);
            footer.BorderThickness=M(0,1,0,0);
            Content=Fill(header,scroll,footer);
            Redraw();
            if(!File.Exists(files.Source))SetStatus("首次保存将生成 JSON 与 Markdown");
            else SetStatus("仅编辑需求，不改动 Windows 设置");
            PreviewKeyDown+=(s,e)=>{
                if(Keyboard.Modifiers==ModifierKeys.Control){
                    if(e.Key==Key.S){Save();e.Handled=true;}
                    else if(e.Key==Key.P){Preview();e.Handled=true;}
                    else if(e.Key==Key.N){AddApps(null);e.Handled=true;}
                }else if(e.Key==Key.F5){Reload();e.Handled=true;}
            };
            Closing+=(s,e)=>{
                if(!Dirty)return;
                var choice=MessageBox.Show(this,"清单有未保存的调整，要保存后退出吗？","开机自启配置",
                    MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
                if(choice==MessageBoxResult.Cancel)e.Cancel=true;
                if(choice==MessageBoxResult.Yes){Save();e.Cancel=Dirty;}
            };
        }

        bool Dirty { get { return invalid.Count>0 || Format.Json(plan)!=saved; } }
        internal void SetStatus(string text,string details=null)
        {
            status.Text=text;status.ToolTip=details??text;
        }
        void Changed()
        {
            count.Text=plan.启动分组.Count+" 个分组   ·   "+plan.All().Count()+" 个应用";
            progress.Text=Dirty?"未保存":File.Exists(files.Source)?"已保存":"新清单";
            progress.Foreground=C(Dirty?"#98631A":Teal);
            SetStatus(Dirty?"更改仅在编辑器中":"仅编辑需求，不改动 Windows 设置");
        }

        void Save()
        {
            try{
                Check();
                files.Save(plan);
                saved=Format.Json(plan);
                foreach(var item in plan.All()){
                    string hint;
                    if(iconPaths.TryGetValue(Choices.Key(item.名称),out hint))IconStore.Remember(files,item.名称,hint);
                }
                if(iconPaths.Count>0){iconPaths.Clear();Redraw();}
                Changed();SetStatus("JSON 和 Markdown 已同步 · "+DateTime.Now.ToString("HH:mm:ss"));
            }catch(Exception problem){SetStatus("保存未完成",problem.Message);Warn(problem.Message);}
        }
        void Check(){
            if(invalid.Count>0)throw new InvalidDataException("请检查标红的秒数，填写 0 至 86400 的整数。");
            plan.Validate();
        }
        void Reload(){
            if(Dirty&&!Ask("重新加载将丢弃尚未保存的编辑，是否继续？"))return;
            try{
                var loaded=files.Load();plan=loaded;saved=Format.Json(plan);ClearUndo();expanded.Clear();
                Redraw();files.SyncMarkdown();SetStatus("已重新读取 JSON");
            }catch(Exception ex){Warn(ex.Message);}
        }
        void Redraw(object reveal=null)
        {
            double offset=scroll.VerticalOffset;
            targets.Clear();invalid.Clear();body.Children.Clear();
            for(int i=0;i<plan.启动分组.Count;i++)
                body.Children.Add(Gap(GroupCard(plan.启动分组[i],i),0,0,0,13));
            if(plan.启动分组.Count==0)
                body.Children.Add(Gap(Wrap("清单内还没有分组。添加应用时也可以创建第一组。"),5,7,0,12));
            var add=Btn("添加分组",NewGroup,false,"\uE710");add.Background=C("#F9FBFD");add.MinHeight=37;
            body.Children.Add(add);
            body.Children.Add(Requirements());
            Changed();
            scroll.ScrollToVerticalOffset(offset);
            FrameworkElement target;
            if(reveal!=null&&targets.TryGetValue(reveal,out target))
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>target.BringIntoView()));
        }

        TextBox Seconds(int value,string label,Action<int> update)
        {
            var t=Input(value.ToString(),label,5);t.Width=55;t.MinHeight=28;
            t.HorizontalContentAlignment=HorizontalAlignment.Center;t.Padding=M(4,2,4,2);
            t.TextChanged+=(s,e)=>{
                int n;if(Int32.TryParse(t.Text,out n)&&n>=0&&n<=86400){
                    invalid.Remove(t);t.BorderBrush=C("#CBD9E1");value=n;update(n);
                }else{invalid.Add(t);t.BorderBrush=C(Red);}
                Changed();
            };
            t.LostKeyboardFocus+=(s,e)=>{
                if(invalid.Remove(t)){t.Text=value.ToString();SetStatus("秒数无效，已还原。");}
            };
            return t;
        }

        FrameworkElement Requirements()
        {
            var ws=plan.工作区联动;
            var seconds=Seconds(ws.额外等待秒数,"工作区额外等待秒数",v=>ws.额外等待秒数=v);
            var clock=H(Gap(T("额外等待",12,Sub),0,0,9),seconds,Gap(T("秒",12,Sub),6));
            clock.IsEnabled=ws.启用;
            var toggle=Switch(ws.启用,"工作区联动",on=>{ws.启用=on;clock.IsEnabled=on;Changed();});
            var link=Cols("a * a",Gap(toggle,0,0,13),
                V(T("工作区联动",14,Ink,true),Gap(T(ws.执行时机+"，只整理已打开的窗口。",12,Sub),0,4)),clock);
            var goals=Lines(plan.总体目标,"总体目标");var notes=Lines(plan.其他要求,"其他要求");
            goals.TextChanged+=(s,e)=>{plan.总体目标=goals.Text;Changed();};
            notes.TextChanged+=(s,e)=>{plan.其他要求=notes.Text;Changed();};
            var panel=V(link,Gap(T("总体目标",13,Ink,true),0,17,0,6),goals,
                Gap(T("其他要求",13,Ink,true),0,14,0,6),notes,
                Gap(Wrap("未列出或移除的应用保持原状。保存只更新需求清单，实际调整由你另行授权。",12),0,10));
            return Gap(Box(panel,"White",17,10,Line),0,16);
        }

        FrameworkElement GroupCard(Group g,int index)
        {
            var label=Inline(g.名称,"分组名称 "+(index+1),60);
            label.FontSize=14.5;label.FontWeight=FontWeights.SemiBold;
            label.TextChanged+=(s,e)=>{g.名称=label.Text;Changed();};
            var condition=SelectOne(Choices.Conditions,g.启动条件,"启动条件 "+g.名称,166);
            condition.Background=Brushes.White;condition.BorderBrush=C("#D8E5E4");
            var sec=Seconds(g.延迟秒数,"整组延迟秒数",n=>g.延迟秒数=n);
            var duration=Gap(H(sec,Gap(T("秒",12,Sub),5)),6);
            duration.Visibility=g.启动条件==Choices.Delay?Visibility.Visible:Visibility.Collapsed;
            condition.SelectionChanged+=(s,e)=>{
                string value=condition.SelectedItem as string;if(value==null)return;
                g.启动条件=value;
                if(value!=Choices.Delay){g.延迟秒数=0;sec.Text="0";duration.Visibility=Visibility.Collapsed;}
                else duration.Visibility=Visibility.Visible;
                Changed();
            };
            var menu=Small("\uE712","分组操作 · "+g.名称,()=>{});
            menu.Click+=(s,e)=>{
                var list=new ContextMenu();
                AddMenu(list,"在本组添加应用",()=>AddApps(g));
                AddMenu(list,"重命名",()=>{label.Focus();label.SelectAll();});
                AddMenu(list,g.允许并行?"改为组内依次启动":"改为组内并行启动",()=>{g.允许并行=!g.允许并行;Redraw(g);});
                AddMenu(list,"分组上移",()=>{plan.MoveGroup(g,index-1);Redraw(g);},index>0);
                AddMenu(list,"分组下移",()=>{plan.MoveGroup(g,index+2);Redraw(g);},index<plan.启动分组.Count-1);
                list.Items.Add(new Separator());AddMenu(list,"删除分组",()=>DeleteGroup(g));OpenMenu(menu,list);
            };
            var number=Box(T((index+1).ToString("00"),12,Teal,true),"#D3EEE7",0,6);
            number.Padding=M(7,4,7,4);number.VerticalAlignment=VerticalAlignment.Center;
            var order=T(g.允许并行?"组内并行":"依次启动",12,Sub);
            var header=Cols("28 a * a a",
                Grip(g,"拖动分组 "+g.名称),number,Gap(label,8,0,7),
                Gap(order,0,0,13),H(condition,duration,Gap(menu,7)));
            var headBox=Box(Gap(header,13,8,12,8),"#EAF5F3",0,9);
            var rows=V(headBox);
            if(g.应用.Count==0){
                var empty=Btn("拖入应用，或点击从列表添加",()=>AddApps(g));
                empty.Foreground=C(Soft);empty.BorderBrush=Brushes.Transparent;
                rows.Children.Add(Gap(empty,5,6,5,6));
            }
            for(int i=0;i<g.应用.Count;i++)rows.Children.Add(AppRow(g,g.应用[i],i));
            var card=Box(rows,"White",0,10,"#DCE5EB");targets[g]=card;
            DropZone(card,g,index,null);
            return card;
        }

        FrameworkElement AppRow(Group g,AppRequest app,int index)
        {
            var name=Inline(app.名称,"应用名称 · "+app.名称,120);name.FontSize=13.5;
            name.TextChanged+=(s,e)=>{app.名称=name.Text;Changed();};
            var state=SelectOne(Choices.States,app.自启状态,"自启状态 · "+app.名称,111);
            var behavior=SelectOne(Choices.Modes,app.启动方式,"启动方式 · "+app.名称,157);
            behavior.Background=Brushes.White;behavior.BorderBrush=C("#E1E8ED");
            Action color=()=>{
                int n=state.SelectedIndex;
                state.Background=C(n==0?"#E2F5EF":n==1?"#FDEDE9":"#EDF1F6");
                state.Foreground=C(n==0?Teal:n==1?Red:Sub);
                behavior.IsEnabled=n==0;
            };
            color();
            state.SelectionChanged+=(s,e)=>{if(state.SelectedIndex<0)return;app.自启状态=(string)state.SelectedItem;color();Changed();};
            behavior.SelectionChanged+=(s,e)=>{if(behavior.SelectedIndex>=0){app.启动方式=(string)behavior.SelectedItem;Changed();}};
            var note=Lines(app.备注,"特殊要求 · "+app.名称,4000);note.MinHeight=46;
            var detail=Gap(Cols("68 *",T("特殊要求",12,Sub),note),45,0,18,10);
            detail.Visibility=expanded.Contains(app)?Visibility.Visible:Visibility.Collapsed;
            var annotate=Small("\uE70B","备注 · "+app.名称,()=>{
                if(!expanded.Add(app)){expanded.Remove(app);detail.Visibility=Visibility.Collapsed;}
                else{detail.Visibility=Visibility.Visible;note.Focus();note.CaretIndex=note.Text.Length;note.BringIntoView();}
            });
            Action noteStatus=()=>{
                annotate.Background=String.IsNullOrWhiteSpace(app.备注)?Brushes.Transparent:C("#E3F4F1");
                annotate.ToolTip=String.IsNullOrWhiteSpace(app.备注)?"添加备注":app.备注;
            };
            noteStatus();note.TextChanged+=(s,e)=>{app.备注=note.Text;noteStatus();Changed();};
            var more=Small("\uE712","应用操作 · "+app.名称,()=>{});
            more.Click+=(s,e)=>{
                var list=new ContextMenu();
                AddMenu(list,"上移",()=>MoveBy(g,app,-1),index>0||g!=plan.启动分组.First());
                AddMenu(list,"下移",()=>MoveBy(g,app,1),index<g.应用.Count-1||g!=plan.启动分组.Last());
                foreach(var dest in plan.启动分组.Where(x=>x!=g))
                    AddMenu(list,"移至 "+dest.名称,()=>{plan.MoveApp(app,dest,dest.应用.Count);Redraw(app);});
                list.Items.Add(new Separator());AddMenu(list,"移出清单",()=>RemoveApp(g,app));
                OpenMenu(more,list);
            };
            var cells=Cols("31 34 * 134 175 68",Grip(app,"拖动 "+app.名称),IconFor(app.名称),
                Gap(name,0,0,10),state,behavior,H(annotate,Gap(more,5)));
            var row=Box(V(Gap(cells,13,6,12,6),detail),"White",0,0,"#EEF1F4");row.BorderThickness=M(0,1,0,0);
            targets[app]=row;DropZone(row,g,index,app);return row;
        }

        void MoveBy(Group g,AppRequest item,int direction)
        {
            int pos=g.应用.IndexOf(item)+direction;
            if(pos<0||pos>=g.应用.Count){
                int idx=plan.启动分组.IndexOf(g)+direction;
                if(idx<0||idx>=plan.启动分组.Count)return;
                var other=plan.启动分组[idx];
                plan.MoveApp(item,other,direction<0?other.应用.Count:0);
            }else plan.MoveApp(item,g,pos+(direction>0?1:0));
            Redraw(item);
        }
        static void OpenMenu(FrameworkElement trigger,ContextMenu menu){
            menu.PlacementTarget=trigger;
            menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen=true;
        }
        static void AddMenu(ContextMenu menu,string title,Action action,bool enabled=true){
            var m=new MenuItem{Header=title,IsEnabled=enabled};m.Click+=(s,e)=>action();menu.Items.Add(m);
        }
        FrameworkElement Grip(object value,string title){
            var grip=Tip(Box(Glyph("\uE700",13,"#7E93A3"),"Transparent",2,3),title);
            grip.Height=27;grip.Cursor=Cursors.SizeAll;
            Point down=new Point();
            grip.MouseLeftButtonDown+=(s,e)=>{down=e.GetPosition(this);grip.CaptureMouse();e.Handled=true;};
            grip.MouseLeftButtonUp+=(s,e)=>grip.ReleaseMouseCapture();
            grip.MouseMove+=(s,e)=>{
                if(!grip.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed||
                   (e.GetPosition(this)-down).Length<5)return;
                grip.ReleaseMouseCapture();moving=value;
                try{DragDrop.DoDragDrop(grip,new DataObject(dragKey,"move"),DragDropEffects.Move);}
                finally{moving=null;}
            };
            return grip;
        }

        void DropZone(Border box,Group group,int slot,AppRequest item){
            var original=box.BorderBrush;var thickness=box.BorderThickness;
            Func<DragEventArgs,bool> accept=e=>moving!=null&&e.Data.GetDataPresent(dragKey)&&
                (item==null||moving is AppRequest) &&
                (item!=null || !(moving is AppRequest) || !group.应用.Any(app=>targets.ContainsKey(app)&&targets[app].IsMouseOver));
            Action restore=()=>{box.BorderBrush=original;box.BorderThickness=thickness;};
            box.AllowDrop=true;
            box.AddHandler(DragDrop.DragOverEvent,new DragEventHandler((s,e)=>{
                if(!accept(e))return;
                bool after=e.GetPosition(box).Y>=box.ActualHeight/2;
                box.BorderBrush=C("#168F80");box.BorderThickness=after?M(0,0,0,2):M(0,2);
                double y=e.GetPosition(scroll).Y;
                if(y<43)scroll.ScrollToVerticalOffset(scroll.VerticalOffset-15);
                else if(y>scroll.ActualHeight-43)scroll.ScrollToVerticalOffset(scroll.VerticalOffset+15);
                e.Effects=DragDropEffects.Move;e.Handled=true;
            }),true);
            box.AddHandler(DragDrop.DragLeaveEvent,new DragEventHandler((s,e)=>restore()),true);
            box.AddHandler(DragDrop.DropEvent,new DragEventHandler((s,e)=>{
                restore();if(!accept(e))return;
                int offset=e.GetPosition(box).Y>=box.ActualHeight/2?1:0;
                if(moving is Group)plan.MoveGroup((Group)moving,slot+offset);
                else plan.MoveApp((AppRequest)moving,group,item==null?group.应用.Count:slot+offset);
                var value=moving;moving=null;
                Redraw(value);e.Handled=true;e.Effects=DragDropEffects.Move;
            }),true);
        }

        void ClearUndo(){undo=null;undoButton.Visibility=Visibility.Collapsed;}
        void Undo(){
            var action=undo;if(action==null)return;
            ClearUndo();action();Redraw();
        }
        void RemoveApp(Group group,AppRequest app){
            int i=group.应用.IndexOf(app);group.应用.RemoveAt(i);
            undo=()=>{
                if(plan.Has(app.名称))return;
                if(!plan.启动分组.Contains(group))plan.启动分组.Add(group);
                group.应用.Insert(Math.Min(i,group.应用.Count),app);
            };
            undoButton.Visibility=Visibility.Visible;Redraw(group);
            SetStatus("已移出清单，不会关闭此应用的自启");
        }
        void DeleteGroup(Group from){
            Group target=null;
            if(from.应用.Count>0){
                var rest=plan.启动分组.Where(x=>x!=from).ToList();
                var names=rest.Select(g=>"移至 "+g.名称).ToList();names.Add("仅从清单中移除这些应用");
                var choose=SelectOne(names,names[0],"处理组内应用");
                var w=Dialog("删除分组",480,320);
                w.Content=Gap(Fill(V(T("删除「"+from.名称+"」",18,Ink,true),
                    Gap(Wrap("组内有 "+from.应用.Count+" 个应用。移出清单不会更改它们在 Windows 中的启动行为。"),0,12,0,14),choose),
                    new Border(),Actions(w,Btn("删除分组",()=>w.DialogResult=true,true))),22,22,22,20);
                if(w.ShowDialog()!=true)return;
                if(choose.SelectedIndex<rest.Count)target=rest[choose.SelectedIndex];
            }
            int i=plan.启动分组.IndexOf(from);
            plan.RemoveGroup(from,target);
            undo=()=>{
                if(target!=null){
                    foreach(var app in from.应用.ToList())if(!target.应用.Remove(app))from.应用.Remove(app);
                }else from.应用.RemoveAll(x=>plan.Has(x.名称));
                plan.启动分组.Insert(Math.Min(i,plan.启动分组.Count),from);
            };
            undoButton.Visibility=Visibility.Visible;Redraw();
        }
        void NewGroup(){
            string label="新分组";int n=1;
            while(plan.启动分组.Any(g=>g.名称==label))label="新分组 "+(++n);
            var group=new Group{名称=label,启动条件=plan.启动分组.Count==0?"优先启动":"上一组启动后"};
            plan.启动分组.Add(group);Redraw(group);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                if(!targets.ContainsKey(group))return;
                var name=Descendants<TextBox>(targets[group]).FirstOrDefault();
                if(name!=null){name.Focus();name.SelectAll();}
            }));
        }
        internal static IEnumerable<T> Descendants<T>(DependencyObject el) where T:DependencyObject{
            if(el is T)yield return (T)el;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(el);i++)
                foreach(var x in Descendants<T>(VisualTreeHelper.GetChild(el,i)))yield return x;
        }

        FrameworkElement Actions(Window w,Button primary,string close="取消"){
            var bar=Gap(H(Cancel(w,close),Gap(primary,9)),0,15);
            bar.HorizontalAlignment=HorizontalAlignment.Right;return bar;
        }

        void Preview(){
            try{Check();ShowText(Format.Markdown(plan),null);}
            catch(Exception e){Warn(e.Message);}
        }
        bool ShowText(string text,string version){
            var w=Dialog(version==null?"预览清单":"历史清单预览",770,695);
            var area=Lines(text,"Markdown 清单",Int32.MaxValue);area.MaxHeight=Double.PositiveInfinity;
            area.MinHeight=0;area.IsReadOnly=true;area.TextWrapping=TextWrapping.Wrap;
            area.FontFamily=new FontFamily("Cascadia Mono, Microsoft YaHei UI");
            var copy=Btn("复制清单",()=>{try{Clipboard.SetText(text);w.Title="已复制清单";}catch{area.SelectAll();area.Focus();}},true,"\uE8C8");
            var tools=H(copy);
            if(version!=null)tools.Children.Add(Gap(Btn("载入此版本",()=>w.DialogResult=true),9));
            var close=Cancel(w,"关闭");tools.Children.Add(Gap(close,9));tools.HorizontalAlignment=HorizontalAlignment.Right;
            w.Content=Gap(Fill(Gap(T(version??"当前清单 · Markdown",17,Ink,true),0,0,0,12),area,Gap(tools,0,14)),20,18,20,18);
            return w.ShowDialog()==true;
        }
        void History(){
            var w=Dialog("历史清单",590,502);
            var list=V();
            foreach(string f in files.Snapshots()){
                var file=f;
                var when=File.GetLastWriteTime(file).ToString("yyyy-MM-dd   HH:mm:ss");
                var open=Btn("查看",()=>{
                  try{
                    var snap=files.ReadHistory(file);
                    if(!ShowText(Format.Markdown(snap),when))return;
                    if(Dirty&&!Ask("载入将替换未保存的编辑。是否继续？"))return;
                    plan=snap;ClearUndo();expanded.Clear();Redraw();
                    SetStatus("已载入历史版本，保存后才会替换当前清单");w.DialogResult=true;
                  }catch(Exception ex){Warn(ex.Message);}
                });
                list.Children.Add(Gap(Cols("* a",T(when,14,Ink,true),open),15,8,15,8));
            }
            if(list.Children.Count==0)list.Children.Add(Gap(Wrap("暂无历史版本。更改并保存清单时，会自动归档上一版。"),16,18,16));
            var done=Cancel(w,"关闭");done.HorizontalAlignment=HorizontalAlignment.Right;
            w.Content=Gap(Fill(Gap(T("历史清单",19,Ink,true),0,0,0,14),Box(Scroll(list),"White",0,8,Line),Gap(done,0,12)),19,18,19,18);
            w.ShowDialog();
        }
    }
}
