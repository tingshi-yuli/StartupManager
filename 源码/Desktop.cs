using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;

using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Threading;

[assembly:System.Reflection.AssemblyTitle("开机自启配置")]
[assembly:System.Reflection.AssemblyProduct("StartupManager")]
[assembly:System.Reflection.AssemblyFileVersion("3.0.0.0")]
[assembly:System.Reflection.AssemblyVersion("3.0.0.0")]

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

    protected Files files;
    protected FrameworkElement IconFor(string name,int side=24){
        var image=IconStore.Load(files,name);
        if(image!=null)return new Image{Source=image,Height=side,Width=side,VerticalAlignment=VerticalAlignment.Center};
        string letter=String.IsNullOrWhiteSpace(name)?"?":System.Globalization.StringInfo.GetNextTextElement(name.Trim()).ToUpperInvariant();
        var content=T(letter,12,Teal,true);content.HorizontalAlignment=HorizontalAlignment.Center;
        var b=Box(content,"#DBF2EC",0,6);b.Width=b.Height=side;b.VerticalAlignment=VerticalAlignment.Center;return b;
    }
    protected static ComboBox SelectOne(IEnumerable<string> options,string value,string label,int width=0){
        var box=new ComboBox{ItemsSource=options.ToList(),SelectedItem=value,VerticalAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(box,label);if(width>0)box.Width=width;return box;
    }
    protected static TextBox Input(string text,string label,int limit=120){
        var t=new TextBox{Text=text??"",MaxLength=limit,AllowDrop=false};
        AutomationProperties.SetName(t,label);return t;
    }
    protected static TElement Tip<TElement>(TElement el,string tip) where TElement:FrameworkElement{
        el.ToolTip=tip;AutomationProperties.SetName(el,tip);return el;
    }
    protected static TextBox Lines(string text,string label,int max=12000){
        var t=Input(text,label,max);t.TextWrapping=TextWrapping.Wrap;t.AcceptsReturn=true;
        t.VerticalContentAlignment=VerticalAlignment.Top;t.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        t.MinHeight=56;t.MaxHeight=140;t.Padding=M(9,7,9,7);return t;
    }
    protected static TextBox Inline(string value,string label,int max){
        var field=Input(value,label,max);field.MinHeight=26;field.BorderBrush=Brushes.Transparent;
        field.Background=Brushes.Transparent;field.Padding=M(3,2,3,2);
        field.MouseEnter+=(s,e)=>{field.Background=C("#F8FDFA");field.BorderBrush=C("#B1DCD4");};
        field.MouseLeave+=(s,e)=>{field.Background=Brushes.Transparent;field.BorderBrush=Brushes.Transparent;};
        field.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){Keyboard.ClearFocus();e.Handled=true;}};
        return field;
    }
    protected Window Dialog(string title,double width,double height){
       return new Window{Owner=this,Title=title,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
          Width=Math.Min(width,SystemParameters.WorkArea.Width-32),Height=Math.Min(height,SystemParameters.WorkArea.Height-32),
          MinWidth=485,MinHeight=320,Foreground=C(Ink),Background=C(Paper),FontFamily=FontFamily,FontSize=13};
    }
    protected static Button Cancel(Window w,string label="取消"){
        var c=Btn(label,()=>w.DialogResult=false);c.IsCancel=true;return c;
    }
    protected void Warn(string text){MessageBox.Show(this,text,"开机自启配置",MessageBoxButton.OK,MessageBoxImage.Information);}
    protected bool Ask(string text,string title="确认更改"){return MessageBox.Show(this,text,title,MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;}
    protected Desk(){
        Background=C(Paper);Foreground=C(Ink);FontSize=13;FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        try{using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Desk).Assembly.Location)){
           Icon=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}}catch{}
    }
 }
 public static class Program {
    public static Application NewApp(){
        var app=new Application();
        using(var stream=typeof(Program).Assembly.GetManifestResourceStream("Theme.xaml"))
            app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
        return app;
    }
    [STAThread] public static int Main(string[] args){
        // An obsolete v2 login command must never open a window or run any task.
        if(args.Length!=0)return 2;
        try{
            var app=NewApp();
            app.DispatcherUnhandledException+=(sender,e)=>{
                MessageBox.Show(e.Exception.Message,"未完成操作",MessageBoxButton.OK,MessageBoxImage.Warning);
                e.Handled=true;
            };
            var files=new Files(AppDomain.CurrentDomain.BaseDirectory);
            var plan=files.Load();
            var editor=new Editor(files,plan);
            try{files.SyncMarkdown();}catch(Exception problem){editor.SetStatus("请重新保存以更新 Markdown",problem.Message);}
            app.Run(editor);return 0;
        }catch(Exception error){
            MessageBox.Show("无法打开清单，未覆盖原文件。\n"+error.Message,"开机自启配置",MessageBoxButton.OK,MessageBoxImage.Error);
            return 1;
        }
    }
 }
}
