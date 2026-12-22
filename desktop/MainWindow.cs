using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using System.Diagnostics;

namespace AmpereDesktop;

public sealed class MainWindow : Window
{
    [STAThread] public static void Main() => new Application().Run(new MainWindow());
    readonly Engine engine = new();
    readonly TextBox server = new(), model = new(), context = new(){Text="32768"}, port = new(){Text="8901"};
    readonly ComboBox gpu = new(){IsEditable=true,ItemsSource=new[]{"0,1","0","1","2"},SelectedIndex=0};
    readonly TextBlock status = new(){Text="Offline",Foreground=Brushes.Aquamarine,TextWrapping=TextWrapping.Wrap};
    readonly ListBox library = new(), logs = new();
    readonly TabControl tabs = new();
    readonly string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"llamAmpere","profile.json");
    static SolidColorBrush ColorOf(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    static TextBlock Label(string t,double size=14)=>new(){Text=t,FontSize=size,Foreground=ColorOf("#C5D3DE"),Margin=new Thickness(0,10,0,5),TextWrapping=TextWrapping.Wrap};
    static Button ActionButton(string title,Func<Task> action)
    {
        var b=new Button{Content=title,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,6,6,4),Cursor=System.Windows.Input.Cursors.Hand};
        b.Click+=async (_,_)=>{
            b.IsEnabled=false;
            try {await action();}
            catch(OperationCanceledException) { }
            catch(Exception ex){MessageBox.Show(ex.Message,"llamAmpere");}
            finally {b.IsEnabled=true;}
        };
        return b;
    }
    static Button ButtonFor(string title,Action act)=>ActionButton(title,()=>{act();return Task.CompletedTask;});
    static void Pick(TextBox field,string filter)
    {
        var d=new OpenFileDialog {Filter=filter};
        if(d.ShowDialog()==true)field.Text=d.FileName;
    }
    Launch Read()=>new(server.Text,model.Text,gpu.Text,int.Parse(context.Text),int.Parse(port.Text));
    void Save()
    {
        var cfg=Read();
        Engine.Command(cfg);
        Directory.CreateDirectory(Path.GetDirectoryName(profile)!);
        File.WriteAllText(profile,JsonSerializer.Serialize(cfg));
        Log("Saved launch profile.");
    }
    void LoadProfile()
    {
        var cfg=JsonSerializer.Deserialize<Launch>(File.ReadAllText(profile))??throw new InvalidDataException();
        server.Text=cfg.Server; model.Text=cfg.Model; gpu.Text=cfg.Devices;
        context.Text=cfg.Context.ToString(); port.Text=cfg.Port.ToString();
    }
    void Log(string line)
    {
        logs.Items.Add(line);
        if(logs.Items.Count>800)logs.Items.RemoveAt(0);
        logs.ScrollIntoView(line);
        if(line=="Backend exited."&&!engine.Running)status.Text="Offline";
    }
    void AddTab(string name,UIElement content)=>tabs.Items.Add(new TabItem{Header=name,Padding=new Thickness(12,8,12,8),Content=content});
    public MainWindow()
    {
        Resources.MergedDictionaries.Add(new ResourceDictionary {Source=new Uri("/llamAmpere;component/AtomicTheme.xaml",UriKind.Relative)});
        Style=(Style)FindResource("AtomicWindow");
        Title="llamAmpere   /   Local inference"; Width=1140;Height=790;MinWidth=860;MinHeight=600;
        FontFamily=new FontFamily("Segoe UI");FontSize=14;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        foreach(var type in new[]{typeof(TextBox),typeof(ListBox),typeof(Button),typeof(TabControl)}) {
            var style=new Style(type);
            style.Setters.Add(new Setter(Control.BackgroundProperty,ColorOf(type==typeof(Button)?"#24544D":"#19222D")));
            style.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.WhiteSmoke));
            style.Setters.Add(new Setter(Control.BorderBrushProperty,ColorOf("#354453")));
            style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8)));
            Resources.Add(type,style);
        }
        engine.Log+=line=>Dispatcher.InvokeAsync(()=>Log(line));
        Closed+=(_,_)=>engine.Dispose();
        var root=new DockPanel{Margin=new Thickness(22)};
        Content=root;
        var side=new StackPanel{Width=345,Margin=new Thickness(0,0,22,0)};
        var scroll=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        DockPanel.SetDock(scroll,Dock.Left);root.Children.Add(scroll);root.Children.Add(tabs);
        void Add(params UIElement[] items){foreach(var item in items) side.Children.Add(item);}
        server.Text=Path.Combine(AppContext.BaseDirectory,"backend","llama-server.exe");
        Add(Label("llamAmpere",29),status,Label("Inference backend"),server,
            ButtonFor("Browse server",()=>Pick(server,"llama-server|llama-server.exe")),
            Label("Model"),model,ButtonFor("Browse GGUF",()=>Pick(model,"GGUF|*.gguf")),
            Label("GPU indices   /   CUDA PCI order"),gpu,Label("Context length"),context,Label("Local port"),port);
        var actions=new WrapPanel();
        actions.Children.Add(ActionButton("Start model",async ()=>{
            var cfg=Read();
            status.Text="Loading…";
            try {await engine.StartAsync(cfg);status.Text="Ready   •   127.0.0.1:"+cfg.Port;}
            catch{status.Text=engine.Running?"Running":"Offline";throw;}
        }));
        actions.Children.Add(ButtonFor("Stop",()=>{engine.Stop();status.Text="Offline";}));
        var profiles=new WrapPanel();
        profiles.Children.Add(ButtonFor("Save profile",Save));
        profiles.Children.Add(ButtonFor("Load profile",LoadProfile));
        Add(actions,profiles);
        var models=new DockPanel();
        var header=new StackPanel();
        var folder=new TextBox{Text=@"D:\MODELS"};
        header.Children.Add(Label("Local model library",22));header.Children.Add(folder);
        header.Children.Add(ActionButton("Find GGUF files",async ()=>{
            var location=folder.Text;
            var paths=await Task.Run(()=>Directory.EnumerateFiles(location,"*.gguf",new EnumerationOptions{
                RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint})
                .Where(p=>!Path.GetFileName(p).Contains("mmproj",StringComparison.OrdinalIgnoreCase))
                .Where(p=>!p.Contains("-of-")||p.Contains("-00001-of-")).OrderBy(p=>p).ToArray());
            library.ItemsSource=paths;Log($"Found {paths.Length} models.");
        }));
        library.SelectionChanged+=(_,_)=>{if(library.SelectedItem is string p)model.Text=p;};
        DockPanel.SetDock(header,Dock.Top);models.Children.Add(header);models.Children.Add(library);
        AddTab("Models",models);
        var chat=new DockPanel();
        var input=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=90,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var history=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var send=ActionButton("Send independent prompt",async ()=>{
            var prompt=input.Text.Trim();if(prompt.Length==0)return;
            var watch=Stopwatch.StartNew();
            var result=await engine.ChatAsync(prompt);
            history.AppendText($"You\n{prompt}\n\nModel   ·   {watch.Elapsed.TotalSeconds:F1} s\n{result}\n\n");
            history.ScrollToEnd();if(input.Text.Trim()==prompt)input.Clear();
        });
        DockPanel.SetDock(send,Dock.Bottom);DockPanel.SetDock(input,Dock.Bottom);
        chat.Children.Add(send); chat.Children.Add(input); chat.Children.Add(history);
        AddTab("Playground",chat);AddTab("Server log",logs);
        AddTab("GPU monitor",new ScrollViewer{Content=new GpuPanel(Assignment)});
    }
    static (string,string,string,string) Assignment(Card card)
    {
        var root=Environment.GetEnvironmentVariable("LLAMAMPERE_FLEET");
        if(string.IsNullOrEmpty(root)) return ("No worker information","","Untracked","—");
        try {
            var path=Path.Combine(root,"mcp.json");
            if(DateTime.UtcNow-File.GetLastWriteTimeUtc(path)>TimeSpan.FromSeconds(25))
                return ("No current sample","","Stale","—");
            using var doc=JsonDocument.Parse(File.ReadAllText(path));
            foreach(var m in doc.RootElement.GetProperty("instances").EnumerateArray()){
                if(!m.GetProperty("gpu_indices").EnumerateArray().Any(g=>g.GetInt32()==card.Index)) continue;
                string id=m.GetProperty("instance").GetString()!;
                if(id is not ("coder0" or "coder1" or "coder2")) continue;
                string file=Path.Combine(root,id);
                string state=m.GetProperty("state").ToString();
                bool active=File.Exists(file+".active")||File.Exists(file+".request");
                string task=active&&File.Exists(file+".title")?File.ReadAllText(file+".title").Trim():"No active assignment";
                return (Path.GetFileNameWithoutExtension(m.GetProperty("load_options").GetProperty("model").GetString()!)!,task,
                    state=="ready"&&active?"Assigned":state,m.GetProperty("managed_pid").ToString());
            }
            return ("No managed model","","Unassigned","—");
        } catch(Exception) {return ("Worker status unavailable","","Unknown","—");}
    }
}