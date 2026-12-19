using System;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;

namespace Morning
{
    public partial class Editor
    {
        internal void AddApps(Group preferred)
        {
            var w=Dialog("添加应用",650,675);
            var search=Input("","搜索或输入应用名称");
            var results=V();
            var scrollList=Scroll(results);
            var filters=H();
            var summary=T("正在读取候选应用…",12,Sub);
            var selectedSummary=T("",12,Teal);
            var categories=new[]{"全部","已打开","后台运行","已安装","开始菜单","已有自启"};
            int filter=0;
            var options=plan.启动分组.Select((g,i)=>(i+1)+"  "+g.名称).ToList();
            options.Add("＋ 新建分组");
            var target=SelectOne(options,options[preferred==null?Math.Max(0,options.Count-2):plan.启动分组.IndexOf(preferred)],"添加到分组");
            var selected=new List<Suggestion>();
            var names=new HashSet<string>(plan.All().Select(a=>Choices.Key(a.名称)));
            var list=new List<Suggestion>();
            var input=new List<Suggestion>();
            var info=T("",12,Sub);
            bool loaded=false;
            var stop=new CancellationTokenSource();
            AppRequest last=null;
            var add=Btn("添加所选",()=>{
                if(selected.Count==0)return;
                Group dest;
                if(target.SelectedIndex>=0&&target.SelectedIndex<plan.启动分组.Count)dest=plan.启动分组[target.SelectedIndex];
                else{
                    int n=1;string label=plan.启动分组.Count==0?"常用应用":"新分组";
                    while(plan.启动分组.Any(g=>g.名称==label))label="新分组 "+(++n);
                    dest=new Group{名称=label,启动条件=plan.启动分组.Count==0?"优先启动":"上一组启动后"};
                    plan.启动分组.Add(dest);
                }
                foreach(var app in selected)
                {
                    if(plan.Has(app.Name))continue;
                    last=new AppRequest{名称=app.Name};dest.应用.Add(last);
                    if(!String.IsNullOrWhiteSpace(app.File))iconPaths[Choices.Key(app.Name)]=app.File;
                }
                w.DialogResult=true;
            },true);
            Action update=()=>{
                add.IsEnabled=selected.Count>0;
                selectedSummary.Text=selected.Count==0?"可跨分类多选":"已选 "+selected.Count+" 项 · "+String.Join("、",selected.Select(x=>x.Name));
                selectedSummary.ToolTip=selectedSummary.Text;
            };
            Action paint=null;
            paint=()=>{
                results.Children.Clear();
                string token=Choices.Key(search.Text);
                var filtered=input.Concat(list).Where(app=>(filter==0||app.Sources==0||
                    (app.Sources&(Source)(1<<(filter-1)))!=0) &&
                    (Choices.Key(app.Name).Contains(token)||
                    Choices.Key(System.IO.Path.GetFileName(app.File??"")).Contains(token)))
                    .GroupBy(s=>Choices.Key(s.Name)).Select(g=>g.First())
                    .OrderBy(x=>names.Contains(Choices.Key(x.Name))).ToList();
                summary.Text=(loaded?filtered.Count+" 个候选":"正在读取候选应用…")+"    ·    也可以输入新名称后按 Enter";
                foreach(var app in filtered)
                {
                    string key=Choices.Key(app.Name);bool known=names.Contains(key);
                    var cb=new CheckBox{IsChecked=known||selected.Any(x=>Choices.Key(x.Name)==key),IsEnabled=!known,
                        VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Stretch};
                    var line=Cols("* a",Gap(T(app.Name,13,known?Soft:Ink),7),T(known?"已在清单":app.Sources==0?"手动输入":app.Origin,12,Soft));
                    cb.Content=line;AutomationProperties.SetName(cb,app.Name);
                    cb.Click+=(s,e)=>{
                        selected.RemoveAll(v=>Choices.Key(v.Name)==key);
                        if(cb.IsChecked==true)selected.Add(app);
                        update();
                    };
                    var row=Box(Gap(cb,15,11,15,11),"White",0,0,Line);
                    row.BorderThickness=M(0,0,0,1);results.Children.Add(row);
                }
                if(loaded&&filtered.Count==0)results.Children.Add(Gap(Wrap("没有匹配项。可直接使用输入的名称，后续再识别。"),15,15,15));
                update();scrollList.ScrollToTop();
            };

            var typed=Btn("使用此名称",()=>{
                string name=search.Text.Trim(),key=Choices.Key(name);
                if(key==""){summary.Text="请先输入应用名称。";return;}
                if(names.Contains(key)){summary.Text="该应用已在清单中。";return;}
                var item=list.Concat(input).FirstOrDefault(a=>Choices.Key(a.Name)==key);
                if(item==null){item=new Suggestion{Name=name,File="",Rank=0};input.Insert(0,item);}
                if(!selected.Any(a=>Choices.Key(a.Name)==key))selected.Add(item);
                search.Text="";paint();search.Focus();
            });
            Action setFilters=null;
            setFilters=()=>{
                filters.Children.Clear();
                for(int i=0;i<categories.Length;i++){
                    int k=i;
                    var btn=Btn(categories[k],()=>{filter=k;setFilters();paint();},k==filter);
                    btn.Padding=M(11,5,11,5);btn.MinHeight=29;
                    filters.Children.Add(Gap(btn,0,0,6));
                }
            };
            setFilters();
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(125)};
            timer.Tick+=(s,e)=>{timer.Stop();paint();};
            search.TextChanged+=(s,e)=>{timer.Stop();timer.Start();};
            search.KeyDown+=(s,e)=>{
                if(e.Key==Key.Enter){typed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}
            };
            var head=V(T("添加应用",20,Ink,true),Gap(Cols("* a",search,Gap(typed,9)),0,15,0,12),
                filters,Gap(summary,0,11,0,10));
            var footer=V(Gap(info,0,5),Gap(selectedSummary,0,5,0,11),Cols("65 * a",T("添加到",13,Sub),
                target,H(Gap(Cancel(w),12,0,8),add)));
            w.Content=Gap(Fill(head,Box(scrollList,"White",0,8,Line),footer),20,19,20,19);
            update();
            w.Loaded+=(s,e)=>{
                search.Focus();
                var thread=new Thread(new ThreadStart(()=>{
                    var catalog=new Catalog();
                    try{catalog.Collect(stop.Token);}catch{}
                    if(stop.IsCancellationRequested||Dispatcher.HasShutdownStarted)return;
                    Dispatcher.BeginInvoke(new Action(()=>{
                        if(stop.IsCancellationRequested)return;
                        list=catalog.Items.ToList();loaded=true;
                        info.Text=catalog.Missing==""?"仅展示应用名称。选择项目不会打开应用。":"部分来源未读取 · "+catalog.Missing;
                        paint();
                    }));
                }));
                thread.IsBackground=true;thread.SetApartmentState(ApartmentState.STA);thread.Start();
            };
            w.Closed+=(s,e)=>{stop.Cancel();timer.Stop();};
            if(w.ShowDialog()==true)Redraw(last);
        }
    }
}
