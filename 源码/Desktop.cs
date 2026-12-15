using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
[assembly:System.Reflection.AssemblyTitle("开机自启管理")]
[assembly:System.Reflection.AssemblyProduct("开机自启管理")]
[assembly:System.Reflection.AssemblyFileVersion("1.0.0.0")]
[assembly:System.Reflection.AssemblyVersion("1.0.0.0")]

namespace Morning {
 public class Desk:Window {
    internal const string Ink="#172B43", Sub="#5B6F86", Soft="#728398", Teal="#06776F", Line="#E2E9F0", Paper="#F4F7FA", Red="#BB463F";
    static Dictionary<string,Brush> palette=new Dictionary<string,Brush>();
    protected static Brush C(string s){
        if(!palette.ContainsKey(s)){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));b.Freeze();palette[s]=b;}
        return palette[s];
    }
    protected static Thickness M(double l,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
    protected static StackPanel H(params UIElement[] a){var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};foreach(var x in a)p.Children.Add(x);return p;}
    protected static StackPanel V(params UIElement[] a){var p=new StackPanel();foreach(var x in a)p.Children.Add(x);return p;}
    protected static T Gap<T>(T x,double l,double t=0,double r=0,double b=0) where T:FrameworkElement{x.Margin=M(l,t,r,b);return x;}
    protected static TextBlock T(string s,double z=13,string color=Ink,bool bold=false){
        return new TextBlock{Text=s,FontSize=z,Foreground=C(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    protected static TextBlock Wrap(string s,double z=13,string color=Sub){
        var t=T(s,z,color);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=z*1.68;return t;
    }
    protected static TextBlock Glyph(string glyph,double size=15,string color=Ink){
        var t=T(glyph,size,color);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return t;
    }
    protected static Border Box(UIElement u,string bg="White",double pad=0,double radius=9,string edge=null){
        return new Border{Child=u,Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius),Background=C(bg),BorderBrush=C(edge??bg),BorderThickness=new Thickness(edge==null?0:1)};
    }
    protected static Border Pill(string s,bool on=true){
        var b=Box(T(s,11.5,on?Teal:Sub,true),on?"#DDF5EF":"#ECF0F6",0,5);b.Padding=M(9,4,9,4);b.HorizontalAlignment=HorizontalAlignment.Left;b.VerticalAlignment=VerticalAlignment.Center;return b;
    }
    protected static Grid Cols(string widths,params UIElement[] nodes){
        var g=new Grid();
        foreach(var w in widths.Split(' '))g.ColumnDefinitions.Add(new ColumnDefinition{Width=w=="*"?new GridLength(1,GridUnitType.Star):w=="a"?GridLength.Auto:new GridLength(Double.Parse(w,System.Globalization.CultureInfo.InvariantCulture))});
        int i=0;foreach(var x in nodes){Grid.SetColumn(x,i++);g.Children.Add(x);}return g;
    }
    protected static Grid Fill(UIElement top,UIElement mid,UIElement bottom=null){
        var g=new Grid();g.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});g.RowDefinitions.Add(new RowDefinition());g.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        g.Children.Add(top);Grid.SetRow(mid,1);g.Children.Add(mid);if(bottom!=null){Grid.SetRow(bottom,2);g.Children.Add(bottom);}return g;
    }
    protected static ScrollViewer Scroll(UIElement u){
        return new ScrollViewer{Content=u,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,PanningMode=PanningMode.VerticalOnly};
    }
    protected static Button Btn(string label,Action fn,bool main=false,string icon=null){
        var b=new Button{HorizontalContentAlignment=HorizontalAlignment.Center};
        if(main){b.Background=C(Teal);b.Foreground=Brushes.White;b.BorderBrush=C(Teal);}
        b.Content=icon==null?(object)label:H(Gap(Glyph(icon,14,main?"White":Sub),0,0,8),T(label,13,main?"White":Ink,main));
        AutomationProperties.SetName(b,label);b.Click+=(s,e)=>fn();return b;
    }
    protected static Button Small(string symbol,string hint,Action fn){
        var b=Btn(hint,fn);b.Content=Glyph(symbol,14,Sub);b.Width=30;b.MinHeight=29;b.Padding=new Thickness(3);b.BorderBrush=Brushes.Transparent;b.Background=Brushes.Transparent;b.ToolTip=hint;return b;
    }
    protected static CheckBox Switch(bool on,string name,Action<bool> fn){
        var c=new CheckBox{IsChecked=on,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Style=(Style)Application.Current.FindResource("Switch"),ToolTip=name};
        AutomationProperties.SetName(c,name);c.Click+=(s,e)=>fn(c.IsChecked==true);return c;
    }
    static Dictionary<string,ImageSource> icons=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
    protected static FrameworkElement Logo(string file,double w=30){
        if(!icons.ContainsKey(file)){
          ImageSource i=null;
          try{if(Inventory.LocalExe(file)&&File.Exists(file)){
             using(var ic=System.Drawing.Icon.ExtractAssociatedIcon(file)){
              if(ic!=null){i=Imaging.CreateBitmapSourceFromHIcon(ic.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());i.Freeze();}
             }
          }}catch{}
          icons[file]=i;
        }
        if(icons[file]!=null)return new Image{Source=icons[file],Width=w,Height=w,VerticalAlignment=VerticalAlignment.Center};
        var g=Glyph("\uECAA",w*.6,Sub);g.HorizontalAlignment=HorizontalAlignment.Center;
        var box=Box(g,"#EBF1F7",0,6);box.Width=box.Height=w;box.VerticalAlignment=VerticalAlignment.Center;return box;
    }
    protected void Warn(string text){MessageBox.Show(this,text,"开机自启管理",MessageBoxButton.OK,MessageBoxImage.Information);}
    protected bool Ask(string text,string title="确认更改"){return MessageBox.Show(this,text,title,MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;}
    protected Desk(){
        Background=C(Paper);Foreground=C(Ink);FontSize=13;FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        try{using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(Store.Exe)){Icon=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}}catch{}
    }
    protected static void Reveal(string dir){
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe","\""+dir+"\""){UseShellExecute=true});
    }
    protected static int Num(TextBox t,string name,int min,int max){
        int n;if(!Int32.TryParse(t.Text,out n)||n<min||n>max)throw new Exception(name+" 应为 "+min+" 到 "+max+" 之间的整数。");return n;
    }
    protected static TextBox Input(string text){return new TextBox{Text=text??""};}
    protected static FrameworkElement Field(string name,FrameworkElement control){return V(Gap(T(name,12.5,Sub,true),0,12,0,6),control);}
    protected static FrameworkElement CheckLine(string title,string info,bool on,Action<bool> modify){
        var g=Cols("* a",V(T(title,13,Ink,true),Gap(Wrap(info,12),0,3)),Switch(on,title,modify));g.Margin=M(0,13,0,7);return g;
    }
    protected static string Mode(int i){return new[]{"正常显示","最小化","隐藏"}[i];}
 }
 public class Edit:Desk {
    public Entry Item;
    public bool DeleteItem;
    public Edit(Window owner,Entry source,bool fresh,bool first,Action<Entry> validate){
        Owner=owner;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        Item=source.Clone();var e=Item;
        Title=fresh?"添加应用":"编辑应用  ·  "+e.Name;Width=622;Height=Math.Min(805,SystemParameters.WorkArea.Height-36);MinWidth=520;MinHeight=450;
        var name=Input(e.Name);var file=Input(e.File);var args=Input(e.Args);var dir=Input(e.Dir);
        var delay=Input(e.Delay.ToString());var wait=Input(e.Wait);var timeout=Input(e.Timeout.ToString());var retry=Input(e.Retry.ToString());
        var mode=new ComboBox{ItemsSource=new[]{"正常显示","最小化","隐藏"},SelectedIndex=e.Mode};
        var group=new ComboBox{ItemsSource=new[]{"独立开始一组","与上一项并行"},SelectedIndex=e.Join&&!first?1:0,IsEnabled=!first};
        var fail=new ComboBox{ItemsSource=new[]{"超时跳过此项","超时仍然启动"},SelectedIndex=e.Continue?1:0};
        var browse=Btn("浏览",()=>{
            var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Windows 应用程序|*.exe"};
            if(dlg.ShowDialog(this)==true){file.Text=dlg.FileName;dir.Text=Path.GetDirectoryName(dlg.FileName);if(name.Text=="")name.Text=Path.GetFileNameWithoutExtension(dlg.FileName);}
        });
        if(e.Original!=null){file.IsReadOnly=true;browse.IsEnabled=false;}
        var row1=Cols("* 160 142",Field("启动分组",group),Gap(Field("组内延迟（秒）",delay),12),Gap(Field("窗口方式",mode),12));
        var row2=Cols("* 110 138 82",Field("等待进程（可选）",wait),Gap(Field("超时（秒）",timeout),10),Gap(Field("超时处理",fail),10),Gap(Field("重试次数",retry),10));
        var form=V(Field("显示名称",name),Field("应用程序路径",Cols("* a",file,Gap(browse,8))),
           Field("启动参数",args),Field("工作目录（留空使用程序目录）",dir),row1,row2,
           Gap(Wrap("等待进程填写进程名，如 Listary.exe。延迟范围 0–3600 秒，失败可重试 0–3 次。显示方式取决于应用自身支持。",12),0,8),
           CheckLine("登录时启动","关闭后保留此条目的配置。",e.Enabled,b=>e.Enabled=b),
           CheckLine("已运行时跳过","根据当前会话内的可执行文件路径判断。",e.Skip,b=>e.Skip=b),
           CheckLine("等待网络连接","等待本机出现可用网络连接，受超时设置限制。",e.Network,b=>e.Network=b),
           CheckLine("以管理员身份启动","启动时可能出现 Windows 用户账户控制提示。",e.Admin,b=>e.Admin=b));
        if(e.Original!=null)form.Children.Insert(0,Wrap("来自原自启项 "+e.Original.Key+"。应用更改后保留原命令并暂停原入口，移出并应用后恢复。",12,Teal));
        var save=Btn("确定",()=>{
           try{
             e.Name=name.Text.Trim();e.File=file.Text.Trim().Trim('"');e.Dir=dir.Text.Trim().Trim('"');e.Args=args.Text.Trim();
             e.Join=group.SelectedIndex==1;e.Mode=mode.SelectedIndex;e.Delay=Num(delay,"延迟",0,3600);
             e.Timeout=Num(timeout,"超时",1,3600);e.Retry=Num(retry,"重试次数",0,3);e.Wait=wait.Text.Trim();e.Continue=fail.SelectedIndex==1;
             if(!File.Exists(e.File)||(!String.IsNullOrEmpty(e.Dir)&&!Directory.Exists(e.Dir)))throw new Exception("请检查应用和工作目录是否存在。");
             validate(e);DialogResult=true;
           }catch(Exception ex){Warn(ex.Message);}
        },true);
        var cancel=Btn("取消",()=>DialogResult=false);cancel.IsCancel=true;
        var remove=Btn("移出队列",()=>{DeleteItem=true;DialogResult=true;});remove.Foreground=C(Red);remove.Visibility=fresh?Visibility.Hidden:Visibility.Visible;
        Content=Fill(Gap(Cols("* a",T(fresh?"添加应用":"编辑启动项",20,Ink,true),Pill("仅修改草稿")),24,18,24,5),
           Scroll(Gap(form,24,2,24,20)),Box(Gap(Cols("a * a",remove,new Border(),H(cancel,Gap(save,10))),22,14,22,14),"White",0,0,Line));
    }
 }

 public class MainDesk:Desk {
    internal Plan plan,applied;
    internal List<Source> sources=new List<Source>(), extras=new List<Source>();
    string warning="",extraWarning="",query="",mode="全部来源";
    bool loaded,scanning;
    internal int tab;
    Grid root;
    Border page;
    StackPanel rail;
    TextBlock notice;
    Button apply,discard;
    Forms.NotifyIcon tray;
    Point down;
    Entry dragging;
    ScrollViewer queueList;
    string firstView;
    Button help;
    string[] panels={"启动队列","系统自启项","启动记录","备份与恢复","运行设置"};
    string[] symbols={"\uE8FD","\uE770","\uE81C","\uE777","\uE713"};
    const string Rail="#15263B";
    public MainDesk(bool sample=true){
        Title="开机自启管理";Width=Math.Min(1150,SystemParameters.WorkArea.Width-38);Height=Math.Min(756,SystemParameters.WorkArea.Height-42);
        MinWidth=950;MinHeight=565;
        Store.Recover();applied=Store.Load();plan=Store.Decode<Plan>(Store.Json(applied));RefreshCore();
        if(sample&&!File.Exists(Store.Config))Seed();
        firstView=Store.Json(plan);
        rail=V();page=new Border{Padding=M(28,26,28,18)};
        var mark=new Image{Source=Icon,Width=40,Height=40};
        var brand=Gap(H(mark,Gap(V(T("自启管理",18,"White",true),Gap(T("Windows  ·  本机",11,"#95B1C8"),0,3)),12)),19,25,4,30);
        var local=V(T("管理状态",11.5,"#96ACC3"),Gap(ColStatus(),0,7,0,12));
        help=Nav("使用说明","\uE897",5);
        var left=Box(Fill(V(brand,Gap(T("控 制 台",11,"#839EB8",true),25,0,0,12),rail),new Border(),
           Gap(V(Gap(local,14,0,0,7),help,Gap(T("版本  1.0   ·   本地运行",11,"#8CA4BC"),14,9)),12,6,12,16)),Rail,0,0);
        notice=T("",12.5,Sub);
        discard=Btn("撤销更改",Reset);apply=Btn("保存并应用",Apply,true,"\uE74E");
        var footer=Box(Gap(Cols("* a",notice,H(discard,Gap(apply,10))),28,15,28,15),"White",0,0,Line);
        root=Cols("192 *",left,Fill(new Border(),page,footer));Content=root;
        Go(0);
        Closing+=(s,e)=>{if(Dirty()&&firstView!=Store.Json(plan)&&!Ask("尚有未应用的调整。关闭后将丢弃这些更改。","丢弃草稿并退出？"))e.Cancel=true;};
        Closed+=(s,e)=>{if(tray!=null){tray.Visible=false;tray.Dispose();}};
        PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.S && Keyboard.Modifiers==ModifierKeys.Control){Apply();e.Handled=true;}
            if(e.Key==Key.F5){RefreshAll();e.Handled=true;}
        };
    }
    TextBlock hookText;
    TextBlock ColStatus(){hookText=T("",13,"#ACE6DB",true);return hookText;}
    void Seed(){
        string monitor=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"TokenMonitor\Token Monitor\Token Monitor.exe");
        if(File.Exists(monitor)&&!sources.Any(x=>Inventory.Same(x.File,monitor)))
            plan.Items.Add(new Entry{Name="Token Monitor",File=monitor});
        foreach(string key in new[]{"QQNT","Weixin"}){
            var src=sources.FirstOrDefault(s=>s.Can&&s.On&&s.Kind=="Run"&&s.Key==key);
            if(src==null)continue;
            var e=FromSource(src);e.Join=key=="Weixin"&&plan.Items.Any(x=>x.Name=="QQ");e.Delay=2;
            if((key=="QQNT"&&e.Args=="/background")||(key=="Weixin"&&e.Args=="-autorun"))e.Args="";
            plan.Items.Add(e);
        }
    }
    Entry FromSource(Source s){return new Entry{Name=s.Title,File=s.File,Args=s.Args,Dir=s.Dir,Original=s.ToOrigin(),Enabled=s.On};}
    void RefreshCore(){sources=Inventory.Read(out warning);}
    bool Dirty(){return Store.Json(plan)!=Store.Json(applied);}
    void State(string msg=null){
        bool dirty=Dirty(),hook=Store.Hook(),need=applied.Items.Any(e=>e.Enabled);
        bool conflict=applied.Items.Any(e=>e.Original!=null&&Store.OriginalStatus(e,sources)!="");
        hookText.Text=conflict?"●  原入口有变化":hook?"●  登录调度已开启":need?"●  登录入口未启用":"○  登录调度未开启";
        bool initial=!File.Exists(Store.Config)&&dirty;
        notice.Text=msg??(initial?(firstView==Store.Json(plan)?"当前为建议草稿，尚未更改系统自启":"草稿尚未应用，系统自启保持原样"):dirty?"有未应用的更改，当前系统设置保持原样":conflict?"发现原入口变更，请检查系统自启项":hook?"配置已应用，下次登录按队列执行":"未启用登录调度");
        notice.ToolTip=notice.Text;notice.Foreground=C(dirty?"#96641C":Sub);
        apply.IsEnabled=dirty||conflict||need!=hook;discard.IsEnabled=dirty;discard.Content=initial?"清空草稿":"撤销更改";
    }
    Button Nav(string title,string symbol,int n){
        bool active=n==tab;string fg=active?"#C1FAEF":"#C6D2E1";
        var b=Btn(title,()=>Go(n));b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Background=C(active?"#204B55":Rail);b.BorderBrush=b.Background;b.Height=44;b.Padding=M(13,0,11,0);
        b.Content=Cols("29 * a",Glyph(symbol,16,active?"#63E5CD":"#A8BBD1"),T(title,14,fg,active),active?T("●",9,"#60D6C1"):T(""));
        return b;
    }
    internal void Go(int id){
        double offset=tab==0&&queueList!=null?queueList.VerticalOffset:0;
        tab=id;rail.Children.Clear();dragging=null;
        help.Background=C(id==5?"#204B55":Rail);help.BorderBrush=help.Background;
        for(int i=0;i<panels.Length;i++)rail.Children.Add(Gap(Nav(panels[i],symbols[i],i),12,0,12,5));
        page.Child=id==0?QueuePage():id==1?SourcePage():id==2?LogPage():id==3?HistoryPage():id==4?SettingsPage():GuidePage();
        if(id==0&&offset>0)queueList.ScrollToVerticalOffset(offset);
        State();
    }
    void RefreshAll(){RefreshCore();loaded=false;Go(tab);}
    FrameworkElement Head(string title,string subtitle,params UIElement[] buttons){
        return Gap(Cols("* a",V(T(title,25,Ink,true),Gap(T(subtitle,12.5,Sub),0,7)),H(buttons)),0,0,0,22);
    }
    FrameworkElement Blank(string title,string info){
        var el=V(T(title,17,Ink,true),Gap(T(info,13,Sub),0,8));el.HorizontalAlignment=HorizontalAlignment.Center;el.VerticalAlignment=VerticalAlignment.Center;
        return Box(el,"White",20,10,Line);
    }
    public void MinTray(){
        if(tray==null){
            tray=new Forms.NotifyIcon{Text="开机自启管理",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Store.Exe)};
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("打开自启管理",null,(s,e)=>BringBack());menu.Items.Add("退出",null,(s,e)=>{BringBack();Close();});
            tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>BringBack();
        }
        tray.Visible=true;Hide();
    }
    public void BringBack(){Show();WindowState=WindowState.Normal;Activate();if(tray!=null)tray.Visible=false;}
    FrameworkElement Flow(){
        var flow=H();int n=0;
        flow.Children.Add(H(Gap(Glyph("\uE7F4",16,Teal),0,0,7),T("登录",13,Teal,true)));
        foreach(var group in plan.Groups()){
            n++;var on=group.Where(e=>e.Enabled).ToList();if(on.Count==0)continue;
            flow.Children.Add(Gap(Glyph("\uE72A",16,"#85ADA9"),14,0,14));
            var apps=H();
            foreach(var item in on){
                var block=H(Logo(item.File,18),Gap(T(item.Name,12,Ink,true),6));
                block.ToolTip=item.Name+"  ·  组内延迟 "+item.Delay+" 秒";
                apps.Children.Add(Gap(block,0,0,10));
            }
            string timing=on.Any(x=>x.Delay!=on[0].Delay)?"分别延迟":on[0].Delay==0?"立即":"延迟 "+on[0].Delay+" 秒";
            var header=T("第 "+n+" 组  ·  "+(on.Count>1?"并行  ·  ":"")+timing,11.5,Teal,true);
            var s=V(header,Gap(apps,0,6));flow.Children.Add(s);
        }
        if(!plan.Items.Any(x=>x.Enabled))flow.Children.Add(Gap(T("暂无启用项",13,Sub),14));
        var view=new ScrollViewer{Content=flow,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=DisabledScroll};
        return Gap(Box(view,"#E6F5F2",17,10,"#D1EAE5"),0,0,0,19);
    }
    const ScrollBarVisibility DisabledScroll=ScrollBarVisibility.Disabled;
    const string queueCols="44 * 78 72 90 65 105";
    FrameworkElement QueuePage(){
        int count=plan.Items.Count,active=plan.Items.Count(e=>e.Enabled);
        var head=Head("启动队列","共 "+count+" 个应用   /   已启用 "+active+" 个   /   "+plan.Groups().Count+" 个分组",
          Gap(Btn("模拟启动",Simulate,false,"\uE768"),0,0,10),Btn("添加应用",()=>AddFile(null),true,"\uE710"));
        var table=V();var header=Cols(queueCols,T("序号",12,Sub),T("应用名称",12,Sub),T("分组",12,Sub),T("延迟",12,Sub),T("窗口方式",12,Sub),T("自启",12,Sub),T("操作",12,Sub));
        header.Margin=M(17,13,17,13);
        int i=0,g=0;
        foreach(var group in plan.Groups()){
            g++;
            foreach(var e in group){
                int index=i++;var pos=index;
                var order=H(Gap(Glyph("\uE700",11,Soft),0,0,5),T((pos+1).ToString(),12,Sub,true));
                order.Cursor=Cursors.SizeAll;order.ToolTip="按住并拖动调整顺序";
                var hint=e.Original==null?"手动添加":e.Original.Kind=="Run"?"用户注册表":"启动文件夹";
                if(e.Wait!="")hint="等待 "+e.Wait;
                if(e.Network)hint+=" · 等待网络";
                if(e.Admin)hint+=" · 管理员";
                bool missing=!File.Exists(e.File);
                var appliedItem=applied.Items.FirstOrDefault(x=>x.Id==e.Id);
                var bad=appliedItem==null?"":Store.OriginalStatus(appliedItem,sources);
                if(bad!="")hint=bad;
                var title=Cols("42 *",Logo(e.File),V(Gap(T(e.Name,14,Ink,true),0,0,0,3),T(missing?"文件缺失":hint,11.5,missing||bad!=""?Red:Soft)));
                title.VerticalAlignment=VerticalAlignment.Center;title.ToolTip=e.File;
                var sw=Switch(e.Enabled,"切换 "+e.Name+" 登录自启",value=>{e.Enabled=value;Go(0);});
                var up=Small("\uE74A","上移",()=>Move(pos,pos-1));up.IsEnabled=pos>0;
                var dn=Small("\uE74B","下移",()=>Move(pos,pos+1));dn.IsEnabled=pos<count-1;
                var edit=Small("\uE70F","编辑或移出",()=>EditOne(e,false));
                var opts=H(up,dn,Gap(edit,7));
                var cells=Cols(queueCols,order,title,Pill("第 "+g+" 组",e.Enabled),T(e.Delay==0?"立即":e.Delay+" 秒",13,Sub),T(Mode(e.Mode),13,Sub),sw,opts);
                cells.Margin=M(16,0,16,0);cells.Height=73;
                var row=Box(cells,"White",0,0,Line);row.BorderThickness=M(0,1,0,0);row.AllowDrop=true;
                row.MouseEnter+=(s,a)=>row.Background=C("#F8FBFD");row.MouseLeave+=(s,a)=>row.Background=Brushes.White;
                row.MouseLeftButtonDown+=(s,a)=>{
                    if(a.ClickCount==2){dragging=null;EditOne(e,false);a.Handled=true;return;}
                    down=a.GetPosition(row);dragging=e;
                };
                row.PreviewMouseLeftButtonUp+=(s,a)=>dragging=null;
                row.MouseMove+=(s,a)=>{
                    if(a.LeftButton!=MouseButtonState.Pressed){dragging=null;return;}
                    if(dragging!=e||Math.Abs(a.GetPosition(row).Y-down.Y)<4)return;
                    dragging=null;DragDrop.DoDragDrop(row,new DataObject("Morning.Item",e.Id),DragDropEffects.Move);
                };
                row.DragOver+=(s,a)=>{if(a.Data.GetDataPresent("Morning.Item")){row.Background=C("#DDF5EF");a.Effects=DragDropEffects.Move;a.Handled=true;}};
                row.DragLeave+=(s,a)=>row.Background=Brushes.White;
                row.Drop+=(s,a)=>{row.Background=Brushes.White;if(a.Data.GetDataPresent("Morning.Item")){string id=(string)a.Data.GetData("Morning.Item");Move(plan.Items.FindIndex(x=>x.Id==id),pos);a.Handled=true;}};
                table.Children.Add(row);
            }
        }
        queueList=Scroll(table);FrameworkElement body=Box(Fill(header,queueList),"White",0,10,Line);
        if(count==0)body=Blank("添加第一个应用","拖入应用或快捷方式，也可从「系统自启项」选择。");
        var tip=Gap(Cols("* a",H(Gap(Glyph("\uE946",14,Soft),0,0,7),T("拖动行调整顺序，双击编辑分组。相同组并行，组间依次启动。",12,Sub)),Btn("从系统选择",()=>Go(1))),0,13);
        var grid=Fill(V(head,Flow()),body,tip);grid.AllowDrop=true;
        grid.Drop+=(s,a)=>{if(a.Data.GetDataPresent(DataFormats.FileDrop)){foreach(string f in (string[])a.Data.GetData(DataFormats.FileDrop))AddFile(f);}};
        return grid;
    }
    internal void Move(int a,int b){plan.Move(a,b);Go(0);}

    void EditOne(Entry item,bool fresh){
        var edit=new Edit(this,item,fresh,fresh?plan.Items.Count==0:plan.Items.IndexOf(item)==0,x=>{
            var copy=new Plan{Items=new List<Entry>(plan.Items)};
            if(fresh)copy.Items.Add(x);else copy.Items[copy.Items.IndexOf(item)]=x;copy.Check();
        });
        if(edit.ShowDialog()!=true)return;
        if(edit.DeleteItem)plan.Remove(item);else if(fresh)plan.Items.Add(edit.Item);else plan.Items[plan.Items.IndexOf(item)]=edit.Item;
        Go(0);
    }
    void AddFile(string f){
        if(f==null){
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="应用与快捷方式|*.exe;*.lnk",DereferenceLinks=false};
            if(dialog.ShowDialog(this)!=true)return;f=dialog.FileName;
        }
        var item=new Entry{File=f,Name=Path.GetFileNameWithoutExtension(f)};
        if(Inventory.Same(Path.GetExtension(f),".lnk")){
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link=shell.CreateShortcut(f);
            item.File=link.TargetPath;item.Args=link.Arguments;item.Dir=link.WorkingDirectory;
            Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);
        }
        if(!Inventory.LocalExe(item.File)||!File.Exists(item.File)){Warn("请选择本机的 EXE，或指向它的快捷方式。");return;}
        var known=plan.Items.Find(e=>Inventory.Same(e.File,item.File));
        if(known!=null){EditOne(known,false);return;}
        var origin=sources.Find(s=>Inventory.Same(s.File,item.File)&&s.Can);
        if(origin!=null){JoinSource(origin);return;}
        EditOne(item,true);
    }
    void JoinSource(Source s){
        var e=FromSource(s);
        var same=applied.Items.Find(x=>x.Original!=null&&x.Original.Id==s.Id);
        if(same!=null)e=same.Clone();
        EditOne(e,true);
    }
    void LoadExtra(){
        if(scanning||loaded)return;scanning=true;
        Task.Run(()=>{
            string err;var found=Inventory.Extra(out err);
            Dispatcher.BeginInvoke(new Action(()=>{extras=found;extraWarning=err;loaded=true;scanning=false;if(tab==1)DrawSources();}));
        });
    }
    StackPanel srcRows;
    TextBlock srcCount;
    FrameworkElement SourcePage(){
        var head=Head("系统自启项","从现有入口选择应用。计划任务及全局项目仅供查看。",
         Gap(Btn("Windows 启动设置",()=>Process.Start(new ProcessStartInfo("ms-settings:startupapps"){UseShellExecute=true})),0,0,8),Btn("刷新",RefreshAll,false,"\uE72C"));
        var search=Input(query);search.ToolTip="搜索名称或软件路径";
        var sel=new ComboBox{ItemsSource=new[]{"全部来源","可加入队列","已启用","已禁用","用户注册表","系统注册表","启动文件夹","计划任务","应用包"},SelectedItem=mode};
        srcRows=V();srcCount=T("",12,Sub);
        search.TextChanged+=(s,a)=>{query=search.Text;DrawSources();};sel.SelectionChanged+=(s,a)=>{mode=sel.SelectedItem.ToString();DrawSources();};
        var filter=Cols("a * 170",Gap(H(Gap(Glyph("\uE721",15,Soft),0,0,7),T("搜索",13,Sub)),0,0,10),search,Gap(sel,10));
        DrawSources();LoadExtra();
        return Fill(V(head,Gap(filter,0,0,0,12),Gap(srcCount,0,0,0,11)),Box(Scroll(srcRows),"White",0,10,Line));
    }
    void DrawSources(){
        srcRows.Children.Clear();
        var list=sources.Concat(extras).Where(x=>(x.Key+" "+x.Title+" "+x.File).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0&&
           (mode=="全部来源"||mode==x.Type||(mode=="启动文件夹"&&x.Type.Contains("启动文件夹"))||mode=="可加入队列"&&x.Can||mode=="已启用"&&x.On||mode=="已禁用"&&!x.On)).OrderByDescending(x=>x.Can).ThenByDescending(x=>x.On).ThenBy(x=>x.Title).ToList();
        var errors=String.Join("、",new[]{warning,extraWarning}.Where(x=>x!=""));
        srcCount.Text="找到 "+list.Count+" 个入口"+(!loaded?"  ·  正在读取任务与应用包…":"")+(errors!=""?"  ·  未能读取 "+errors:"")+"  ·  不含 Microsoft 任务目录与服务";
        foreach(var s in list){
            var e=plan.Items.Find(x=>(x.Original!=null&&x.Original.Id==s.Id)||Inventory.Same(x.File,s.File));
            bool managed=applied.Items.Any(x=>x.Original!=null&&x.Original.Id==s.Id);
            var name=T(s.Title,13.5,Ink,true);name.ToolTip=s.Key;
            var path=T(s.File!=""?s.File:s.Info,11.5,Soft);path.ToolTip=s.File;
            var action=e!=null?Btn("编辑队列项",()=>EditOne(e,false)):Btn("加入队列",()=>JoinSource(s));
            if(e==null&&!s.Can){action.IsEnabled=false;action.Content="只读";action.ToolTip=s.Info;}
            var cells=Cols("42 * 110 90 102",Logo(s.File,27),V(name,Gap(path,0,3)),T(s.Type,12,Sub),Pill(managed&&s.On?"重复入口":managed?"已接管":s.On?"已启用":"已禁用",s.On&&!managed),action);
            var row=Box(Gap(cells,15,12,15,12),"White",0,0,Line);row.BorderThickness=M(0,0,0,1);srcRows.Children.Add(row);
        }
        if(list.Count==0)srcRows.Children.Add(Blank("没有匹配项","尝试其他搜索条件。"));
    }
    void Simulate(){
        try{
            RefreshCore();plan.Check();var report=new StringBuilder();int n=0;
            if(!plan.Items.Any(x=>x.Enabled)){Warn("没有已启用的应用。");return;}
            foreach(var group in plan.Groups()){
                n++;if(!group.Any(x=>x.Enabled))continue;
                report.AppendLine("第 "+n+" 组   /   "+(group.Count(x=>x.Enabled)>1?"同组并行":"单独启动"));
                foreach(var e in group.Where(x=>x.Enabled)){
                    string status=e.Skip&&Inventory.Running(e.File)?"检测到已运行，届时跳过":"路径可用";
                    if(!File.Exists(e.File)||(e.Dir!=""&&!Directory.Exists(e.Dir)))status="文件或目录缺失";
                    if(sources.Concat(extras).Any(x=>x.On&&Inventory.Same(x.File,e.File)&&(e.Original==null||e.Original.Id!=x.Id)))status="存在其他自启入口";
                    report.AppendLine("   "+e.Name+"   +"+e.Delay+" 秒   "+Mode(e.Mode)+"   ·   "+status);
                    if(e.Wait!=""||e.Network)report.AppendLine("   等待 "+e.Wait+(e.Network?" 网络":"")+"，超时 "+e.Timeout+" 秒");
                }
                report.AppendLine();
            }
            Viewer("模拟启动","按当前桌面状态检查，不启动应用，不写入系统。",report.ToString(),null);
        }catch(Exception e){Warn(e.Message);}
    }
    bool Viewer(string title,string sub,string text,string ok){
        var w=new Window{Title=title,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
         Width=598,Height=Math.Min(545,SystemParameters.WorkArea.Height-42),Background=C(Paper),FontFamily=FontFamily,FontSize=13,MinWidth=425,MinHeight=322};
        var close=Btn(ok==null?"关闭":"取消",()=>w.DialogResult=false);close.IsCancel=true;
        var bar=H(close);bar.HorizontalAlignment=HorizontalAlignment.Right;
        if(ok!=null)bar.Children.Add(Gap(Btn(ok,()=>w.DialogResult=true,true),10));
        w.Content=Gap(Fill(V(T(title,20,Ink,true),Gap(Wrap(sub,12.5),0,6,0,14)),Box(Scroll(Wrap(text,13,Ink)),"White",17,9,Line),Gap(bar,0,15)),22,20,22,20);
        return w.ShowDialog()==true;
    }
    void Reset(){
        if(!Dirty()||Ask("撤销所有未应用的修改？已生效的系统设置不会改变。")){
            plan=Store.Decode<Plan>(Store.Json(applied));Go(0);
        }
    }
    void Apply(){
        if(!apply.IsEnabled)return;
        try {
            RefreshCore();
            string issues;var tasks=Inventory.Extra(out issues);
            var j=Store.Prepare(applied,plan,sources.Concat(tasks).ToList());
            var message=new StringBuilder();
            int n=0;
            foreach(var group in plan.Groups()){
                n++;
                foreach(var item in group){
                    message.AppendLine((item.Enabled?"第 "+n+" 组":"已停用")+"    "+item.Name+(item.Enabled?"   +"+item.Delay+" 秒   "+Mode(item.Mode)+(item.Admin?"   管理员":""):""));
                    if(item.Enabled){
                       message.AppendLine("    "+item.File);
                       var src=sources.Find(x=>item.Original!=null&&x.Id==item.Original.Id);
                       if(src!=null&&src.Args!=item.Args)message.AppendLine("    启动参数已调整"+(item.Args==""?"，将按普通方式打开":"，请在编辑页核实"));
                    }
                }
            }
            if(plan.Items.Count==0)message.AppendLine("清空队列，停止本应用的登录调度。");
            message.AppendLine("\n本次系统变更");
            if(j.Changes.Count==0)message.AppendLine("仅更新本地方案，不修改系统入口。");
            foreach(var c in j.Changes){
                message.AppendLine("• "+(c.Kind=="Manager"?(c.Next==""?"移除":"添加")+"当前用户的登录调度入口":(Inventory.Enabled(c.Next)?"恢复":"停用")+"原入口  "+c.Key));
            }
            foreach(var past in applied.Items.Where(x=>x.Original!=null&&!plan.Items.Any(y=>y.Original!=null&&y.Original.Id==x.Original.Id))){
                if(!j.Changes.Any(c=>c.Kind==past.Original.Kind&&c.Key==past.Original.Key))message.AppendLine("• "+past.Name+" 移出队列，原入口已变化或原本停用，保持现状。");
            }
            if(issues!=""||warning!="")message.AppendLine("扫描受限，未能完全核对 "+warning+" "+issues);
            message.AppendLine("\n原入口保留命令和快捷方式。移出队列并保存可恢复未被更改的原开关。仅关闭队列开关会让该应用保持停用。");
            if(!Viewer("确认应用启动方案","先备份当前方案，再写入设置。当前运行中的程序不会被关闭或重启。",message.ToString(),"确认应用"))return;
            Store.Commit(j);applied=Store.Load();plan=Store.Decode<Plan>(Store.Json(applied));
            Store.Log("自启管理","已保存方案 · 启用 "+plan.Items.Count(x=>x.Enabled)+" 项");RefreshAll();State("保存成功，已备份上一版。新设置在下次登录生效。");
        }catch(Exception ex){Warn("未能应用方案。\n\n"+ex.Message);}
    }
    FrameworkElement LogPage(){
        var head=Head("启动记录","仅记录本应用的操作。已发起启动不代表主窗口已就绪。",Gap(Btn("打开文件夹",()=>Reveal(Store.Logs)),0,0,8),Btn("刷新",()=>Go(2)));
        var p=V();
        if(Directory.Exists(Store.Logs))foreach(var file in Directory.GetFiles(Store.Logs,"????-??-??.log").OrderByDescending(x=>x).Take(15)){
            p.Children.Add(Gap(T(Path.GetFileNameWithoutExtension(file),15,Ink,true),0,14,0,9));
            foreach(string l in File.ReadLines(file).Reverse().Take(150)){
                var parts=l.Split('\t');if(parts.Length!=3)continue;
                p.Children.Add(Gap(Cols("115 165 *",T(parts[0],12,Soft),T(parts[1],13,Ink,true),Wrap(parts[2],12.5,parts[2].Contains("失败")?Red:Teal)),0,6,0,6));
            }
        }
        return Fill(head,p.Children.Count==0?Blank("暂无启动记录","应用方案后，可在这里查看启动结果、失败原因和耗时。"):Box(Scroll(p),"White",18,10,Line));
    }
    FrameworkElement HistoryPage(){
        var head=Head("备份与恢复","每次应用前自动保存上一版。恢复时先载入草稿，不立即改动系统。",
            Gap(Btn("打开文件夹",()=>Reveal(Store.Back)),0,0,8),Btn("备份已应用方案",()=>{Store.Backup(applied);Go(3);},true));
        var rows=V();
        foreach(var f in Store.Backups()){
            try{
                var copy=Store.Unpack(File.ReadAllText(f));
                var button=Btn("载入草稿",()=>{if(Dirty()&&!Ask("载入后将覆盖当前草稿，是否继续？"))return;plan=copy;Go(0);State("已载入备份，核对后保存并应用。");});
                rows.Children.Add(Gap(Cols("* 125 a",V(T(File.GetLastWriteTime(f).ToString("yyyy-MM-dd   HH:mm:ss"),14,Ink,true),Gap(T(copy.Items.Count==0?"空方案":String.Join("、",copy.Items.Select(e=>e.Name)),12,Sub),0,5)),T(copy.Items.Count+" 个应用",13,Sub),button),0,12,0,12));
            }catch{rows.Children.Add(Gap(T(Path.GetFileName(f)+"   无法读取此备份",12,Red),0,8));}
        }
        return Fill(head,rows.Children.Count==0?Blank("还没有备份","首次应用前会自动备份空队列，便于恢复原有自启方式。"):Box(Scroll(rows),"White",18,10,Line));
    }
    FrameworkElement SettingsPage(){
        var limit=new ComboBox{ItemsSource=Enumerable.Range(1,12),SelectedItem=plan.Limit,Width=115,HorizontalAlignment=HorizontalAlignment.Left};
        limit.SelectionChanged+=(s,e)=>{if(limit.SelectedItem!=null){plan.Limit=(int)limit.SelectedItem;State();}};
        var cooldown=new ComboBox{ItemsSource=new int[]{5,10,15,20,30,45,60,90,120,180,300},SelectedItem=plan.MaxWait,Width=115,HorizontalAlignment=HorizontalAlignment.Left};
        cooldown.SelectionChanged+=(s,e)=>{if(cooldown.SelectedItem!=null){plan.MaxWait=(int)cooldown.SelectedItem;State();}};
        var body=V(T("调度策略",17,Ink,true),Gap(Cols("* a",T("同时发起的启动请求上限"),limit),0,20,0,8),
            CheckLine("高负载时延后下一组","CPU 使用率高于约 85% 或内存使用率超过 90% 时短暂等待，不影响首组。",plan.LightLoad,b=>{plan.LightLoad=b;State();}),
            Gap(Cols("* a",T("最长等待时间（秒）"),cooldown),0,9,0,22),
            T("应用与数据",17,Ink,true),Gap(Wrap("登录时在后台执行，队列处理结束后退出。管理窗口也可手动收进托盘。方案与备份使用当前 Windows 用户加密，日志不记录启动参数。"),0,10,0,14),
            H(Btn("打开应用目录",()=>Reveal(Store.Root)),Gap(Btn("收进托盘",MinTray),10),Gap(Btn("使用说明",()=>Go(5)),10)));
        return Fill(Head("运行设置","这里的调整会随启动队列一起保存。"),Box(Scroll(body),"White",22,10,Line));
    }
    FrameworkElement GuidePage(){
        var file=Path.Combine(Store.Root,"使用说明.md");
        string text=File.Exists(file)?File.ReadAllText(file):"在启动队列添加应用，拖动排序，双击编辑。确认保存并应用后，下次登录生效。";
        var rows=V();
        foreach(string line in text.Split('\n')){
            string a=line.Trim().Replace("\u0060","");if(a==""||a.StartsWith("# "))continue;
            rows.Children.Add(a.StartsWith("## ")?Gap(T(a.Substring(3),16,Ink,true),0,15,0,6):Gap(Wrap(a,13,Sub),0,3));
        }
        return Fill(Head("使用说明","开机自启管理  1.0",Btn("返回启动队列",()=>Go(0))),Box(Scroll(rows),"White",20,10,Line));
    }
 }
 public static class Program {
    [STAThread] public static int Main(string[] args){
        bool login=args.Length==1 && args[0]=="--login";
        try{
            if(args.Length!=0&&!login)return 2;
            bool owner;
            using(var gate=new Mutex(true,@"Local\MorningQueue."+(login?"Runner":"Editor"),out owner)){
                if(!owner){if(!login)new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\MorningQueue.Show").Set();return 0;}
                if(login){
                    if(File.Exists(Store.JournalPath)||!Store.Hook()||!File.Exists(Store.Config))return 1;
                    var plan=Store.Load();string warning;
                    var found=Inventory.Read(out warning);
                    string extras;found.AddRange(Inventory.Extra(out extras));
                    if(warning!=""||extras!="")Store.Log("登录调度","部分入口读取受限 · "+warning+" "+extras);
                    var worker=new Runner{Sources=found};
                    Store.Log("登录调度","开始 · "+plan.Items.Count(e=>e.Enabled)+" 项");
                    worker.Run(plan);Store.Log("登录调度","已结束");return 0;
                }
                var app=NewApp();
                app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show(e.Exception.Message,"自启管理 · 操作未完成");e.Handled=true;};
                var desk=new MainDesk();
                using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\MorningQueue.Show")){
                    var watcher=ThreadPool.RegisterWaitForSingleObject(ev,(o,t)=>desk.Dispatcher.BeginInvoke(new Action(desk.BringBack)),null,-1,false);
                    app.Run(desk);watcher.Unregister(null);
                }
            }
            return 0;
        }catch(Exception ex){
            if(login)Store.Log("登录调度","未执行 · "+ex.GetType().Name);
            else MessageBox.Show("未能打开应用。请核对当前用户的配置与备份。\n"+ex.Message,"开机自启管理");
            return 1;
        }
    }
    public static Application NewApp(){
        var app=new Application();
        using(var stream=typeof(Program).Assembly.GetManifestResourceStream("Theme.xaml"))app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
        return app;
    }
 }
}

