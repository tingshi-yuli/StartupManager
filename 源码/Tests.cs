using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using System.Windows.Automation;

namespace Morning
{
    public static class Tests
    {
        static int passed;
        static string root;
        static void Assert(bool condition,string message)
        {
            if(!condition) throw new Exception("FAIL "+message);
            passed++; Console.WriteLine("PASS "+message);
        }
        static void Reject(Action fn,string name){
            bool caught=false;
            try{fn();}catch(InvalidDataException){caught=true;}catch(IOException){caught=true;}catch(ArgumentException){caught=true;}
            Assert(caught,name);
        }
        static Checklist Sample()
        {
            var x=new Checklist { 总体目标="快速响应",其他要求="第一行\n第二行" };
            for(int i=1;i<=3;i++)
            {
                var g=new Group{名称="示例分组 "+i,启动条件=Choices.Conditions[i-1]};
                for(int j=1;j<=4;j++)
                    g.应用.Add(new AppRequest{名称="示例 "+i+"-"+j,启动方式=Choices.Modes[j-1]});
                x.启动分组.Add(g);
            }
            return x;
        }
        static void ModelTests()
        {
            var edit=Sample();var g=edit.启动分组;var item=g[0].应用[0];
            edit.MoveApp(item,g[1],2);
            Assert(g[0].应用.Count==3&&g[1].应用[2]==item,"cross-group move");
            edit.MoveApp(item,g[1],5);
            Assert(g[1].应用.Last()==item,"in-group order");
            var first=g[0];edit.MoveGroup(first,3);
            Assert(g.Last()==first&&g[0].应用.Last()==item,"drag whole group");
            var old=g[0];edit.RemoveGroup(g[0],g[1]);
            Assert(g.Count==2&&edit.All().Count()==12&&g[0].应用.Last()==item,"remove group and move contents");
            g[0].应用.Remove(item);
            Assert(!edit.Has(item.名称)&&!edit.All().Any(x=>x.自启状态=="关闭自启"),"remove is not disable");
            g[0].应用.Add(item);g[0].应用.Add(item);
            Reject(edit.Validate,"reject duplicate");
            g[0].应用.RemoveAt(g[0].应用.Count-1);
            foreach(var condition in Choices.Conditions) {
                g[0].启动条件=condition;g[0].延迟秒数=condition==Choices.Delay?23:0;
                Assert(Format.Markdown(edit).Contains(g[0].Description()),"condition "+condition);
            }
            item.备注="x | y\n[ref] <img> \"中文\" & \\";
            foreach(var state in Choices.States){
                item.自启状态=state;Assert(Format.Markdown(edit).Contains(state),"state "+state);
            }
            item.自启状态=Choices.States[0];edit.工作区联动.启用=true;edit.工作区联动.额外等待秒数=7;
            var raw=Format.Indent(edit);
            Assert(Format.Json(edit)==Format.Json(Format.Parse(raw)),"JSON readable round trip");
            var md=Format.Markdown(edit);
            Assert(md.Contains("&#124;")&&md.Contains("<br>")&&!md.Contains("<img>")&&md.Contains("7 秒")&&md.Contains("不补开"),"Markdown escaping and workspace policy");
            Assert(!raw.Contains(".exe")&&!raw.Contains("注册表")&&!raw.Contains("BatchId")&&!raw.Contains("Arguments"),"no machine fields");
            var invalid=Sample();invalid.工作区联动.仅处理已打开应用=false;Reject(invalid.Validate,"no missing app launch");
            Reject(()=>Format.Parse("{}"),"incomplete JSON rejected");
            Reject(()=>Format.Parse("bad"),"corrupt JSON rejected");
            var f=new Files(Path.Combine(root,"scratch"));f.Save(edit);
            Assert(File.Exists(f.Source)&&File.ReadAllText(f.View)==md,"paired files");
            f.Save(edit);Assert(!f.Snapshots().Any(),"no redundant history");
            var external=new Files(f.Root);var other=external.Load();other.其他要求="变更";external.Save(other);
            Assert(Format.Json(f.ReadHistory(f.Snapshots().Single()))==Format.Json(edit),"archive prior JSON and view");
            Reject(()=>f.Save(edit),"conflict detected");
            File.WriteAllText(f.View,"test");
            var read=f.Load();f.SyncMarkdown();
            Assert(read.其他要求=="变更"&&File.ReadAllText(f.View)==Format.Markdown(read),"JSON overrides modified Markdown");
            var c=new Catalog();c.Add("Example Demo","",Source.Open);c.Add("example-demo.exe","",Source.Startup);
            Assert(c.Items.Count()==1&&c.Items.Single().Sources==(Source.Open|Source.Startup),"merged candidates");
            var empty=new Checklist();Assert(Format.Parse(Format.Indent(empty)).启动分组.Count==0,"empty list allowed");
        }
        static void Render(Window w,string name,int width,int height)
        {
            var view=(FrameworkElement)w.Content;
            view.Width=width;view.Height=height;
            view.Measure(new Size(width,height));view.Arrange(new Rect(0,0,width,height));view.UpdateLayout();
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){
                dc.DrawRectangle(w.Background,null,new Rect(0,0,width,height));
                dc.DrawRectangle(new VisualBrush(view){AutoLayoutContent=false,Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top},null,new Rect(0,0,width,height));
            }
            image.Render(visual);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
            using(var stream=File.Create(Path.Combine(root,name+".png")))enc.Save(stream);
        }

        static Button ButtonIn(Window window,string name)
        {
            return Editor.Descendants<Button>(window).First(x=>AutomationProperties.GetName(x)==name);
        }
        static void Click(Window window,string name)
        {
            var btn=ButtonIn(window,name);
            if(!btn.IsEnabled) throw new Exception("Disabled: "+name);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Flush(){
            var frame=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));
            Dispatcher.PushFrame(frame);
        }
        static void Interact()
        {
            var path=new Files(Path.Combine(root,"interactive"));
            var clean=Sample();
            path.Save(clean);
            var editor=new Editor(path,path.Load());
            editor.ShowActivated=false;editor.ShowInTaskbar=false;editor.Opacity=0;
            editor.Show();editor.UpdateLayout();
            Exception issue=null;
            Action<string,Action<Window>> dialog=(title,test)=>{
                var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
                timer.Tick+=(s,e)=>{
                    var window=Application.Current.Windows.OfType<Window>().FirstOrDefault(x=>x.Title==title);
                    if(window==null)return;
                    timer.Stop();
                    try{test(window);}catch(Exception err){issue=err;if(window.IsVisible)window.Close();}
                };
                timer.Start();
            };
            dialog("添加应用",w=>{
                var search=Editor.Descendants<TextBox>(w).First();
                foreach(var name in new[]{"样例读者 App","示例终端工具"}){
                    search.Text=name;Click(w,"使用此名称");
                }
                Click(w,"添加所选");
            });
            Click(editor,"添加应用");if(issue!=null)throw issue;
            Assert(editor.plan.All().Count()==14&&editor.plan.Has("样例读者 App"),"typed batch added via picker");
            editor.UpdateLayout();Flush();
            var states=Editor.Descendants<ComboBox>(editor).Where(x=>AutomationProperties.GetName(x).StartsWith("自启状态")).ToList();
            states.Last().SelectedIndex=2;
            var group=Editor.Descendants<ComboBox>(editor).First(x=>AutomationProperties.GetName(x).StartsWith("启动条件"));
            group.IsDropDownOpen=true;group.UpdateLayout();Flush();
            Console.WriteLine("selector loaded="+group.IsLoaded+" enabled="+group.IsEnabled+" choices="+group.Items.Count+" open="+group.IsDropDownOpen);
            Assert(group.IsDropDownOpen&&group.Items.Count==7,"condition selector opens");
            group.IsDropDownOpen=false;
            dialog("预览清单",w=>{
                var preview=Editor.Descendants<TextBox>(w).First();
                Assert(preview.IsReadOnly&&preview.Text.Contains("样例读者 App")&&preview.Text.Contains("保持现状"),"preview includes unsaved edits");
                Click(w,"关闭");
            });
            Click(editor,"预览清单");if(issue!=null)throw issue;
            Assert(path.Load().All().Count()==12,"preview does not save");
            Click(editor,"保存配置");
            Assert(path.Load().All().Count()==14&&path.Snapshots().Count()==1,"save writes one history item");
            editor.Close();
            var reopened=new Editor(path,path.Load());
            Assert(reopened.plan.All().Last().自启状态=="保持现状","reopen preserves selection");
        }

        static void UiTests()
        {
            var app=Program.NewApp();app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            var store=new Files(Path.Combine(root,"preview"));
            var live=new Files(Path.GetDirectoryName(Path.GetDirectoryName(typeof(Tests).Assembly.Location)));
            var sample=File.Exists(live.Source)?live.Load():Sample();
            if(Directory.Exists(live.Icons)){
                Directory.CreateDirectory(store.Icons);
                foreach(var r in sample.All()){
                    var local=IconStore.Location(live,r.名称);
                    if(File.Exists(local))File.Copy(local,IconStore.Location(store,r.名称),true);
                }
            }
            store.Save(sample);
            var ui=new Editor(store,store.Load());Render(ui,"full",966,1220);Render(ui,"main",966,1000);Render(ui,"small",742,568);
            var el=(DependencyObject)ui.Content;
            Assert(Editor.Descendants<ComboBox>(el).Count()==2*ui.plan.All().Count()+ui.plan.启动分组.Count,"inline controls");
            var sw=Editor.Descendants<ComboBox>(el).FirstOrDefault(x=>AutomationProperties.GetName(x).StartsWith("自启状态"));
            if(sw!=null){
                sw.SelectedIndex=1;
                Assert(ui.plan.All().First().自启状态=="关闭自启","state selection");
                Assert(!Editor.Descendants<ComboBox>(el).First(x=>AutomationProperties.GetName(x).StartsWith("启动方式")).IsEnabled,"disable irrelevant mode");
                var first=Editor.Descendants<Button>(el).First(x=>AutomationProperties.GetName(x).StartsWith("备注"));
                first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var field=Editor.Descendants<TextBox>(el).First(x=>AutomationProperties.GetName(x).StartsWith("特殊要求"));
                field.Text="自定义备注";
                Assert(ui.plan.All().First().备注=="自定义备注","inline note");
            }
            var buttons=Editor.Descendants<Button>(el).Select(x=>AutomationProperties.GetName(x)).ToList();
            Assert(!buttons.Any(s=>s.Contains("应用到系统"))&&buttons.Contains("保存配置"),"no apply flow");
            Assert(Program.Main(new[]{"--login"})!=0,"retired login switch is inert");
            var catalog=new Catalog();catalog.Collect(CancellationToken.None);
            foreach(Source source in Enum.GetValues(typeof(Source)))
                Console.WriteLine("Candidate source "+source+" "+catalog.Items.Count(x=>(x.Sources&source)!=0));
            Console.WriteLine("Candidates "+catalog.Items.Count()+" partial="+catalog.Missing);
        }
        [STAThread] public static int Main()
        {
            try{
                root=Path.Combine(Path.GetTempPath(),"ListEditorLab-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);Console.WriteLine(root);
                ModelTests();UiTests();if(Environment.GetEnvironmentVariable("EDITOR_DIALOG_TEST")=="1")Interact();Console.WriteLine("PASS ALL "+passed);return 0;
            }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
}