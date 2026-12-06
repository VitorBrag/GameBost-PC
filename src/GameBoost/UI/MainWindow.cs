using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GameBoost
{
    public sealed partial class MainWindow : Window
    {
        readonly Store store;
        Preferences prefs;
        List<Option> catalog;
        ChangeEngine engine;
        readonly Hardware hw;
        readonly Telemetry telemetry=new Telemetry();
        readonly ProcessService processes=new ProcessService();
        readonly Booster booster;
        readonly List<Sample> history=new List<Sample>();
        readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly Dictionary<string,Button> nav=new Dictionary<string,Button>();
        readonly Dictionary<string,TextBlock> metrics=new Dictionary<string,TextBlock>();
        readonly StackPanel body=Design.Stack();
        readonly TextBlock crumb=Design.Label("",12,Design.Muted), status=Design.Label("Lendo sensores…",11,Design.Muted);
        readonly ScrollViewer viewer=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        string page="", metric="CPU", report="", scanResult="", processFilter="";
        TextBlock gameText, ramText, commitText, temperatureText, countText;
        UsageGraph graph;
        DataGrid processGrid;
        List<ProcessRow> rows=new List<ProcessRow>();
        DateTime lastBooster=DateTime.MinValue;
        bool working, closing, closed;
        public MainWindow(Store storage)
        {
            store=storage; prefs=store.Read("perfis.json",()=>new Preferences());prefs.Upgrade();
            hw=Hardware.Detect();ReloadCatalog();booster=new Booster(store,catalog.First(o=>o.Id=="power"));
            report=store.Read("relatorio.json",()=>"");
            Title="GameBoost PC 2.0 — Full Performance Edition";Width=1260;Height=826;MinWidth=940;MinHeight=650;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Background=Design.Bg;Foreground=Design.Text;FontFamily=new FontFamily("Segoe UI");
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            Content=Shell();
            ConfigureTray();
            Navigate("Dashboard");
            Loaded+=async (s,e)=>{await Tick();timer.Start();};
            timer.Interval=TimeSpan.FromSeconds(2);timer.Tick+=async(s,e)=>await Tick();
            Closing+=async (s,e)=>{
                if(closed)return;
                e.Cancel=true;if(closing)return; closing=true;timer.Stop();
                await Dispatcher.Yield(DispatcherPriority.Background);
                await gate.WaitAsync();
                try {await Task.Run((Action)booster.Restore);}
                catch(Exception ex){store.Log("Restauração pendente • "+ex.Message);MessageBox.Show(ex.Message,"Restauração pendente");}
                finally {DisposeTray();telemetry.Dispose();gate.Release();closed=true;Close();}
            };
        }
        void ReloadCatalog(){catalog=Catalog.Create(prefs,hw.GamingGpu);engine=new ChangeEngine(store,catalog);}
        UIElement Shell()
        {
            var layout=Design.Columns(207,-1);layout.Background=Design.Bg;
            var side=new DockPanel {Background=Design.Side,LastChildFill=true};
            var brand=Design.Row();brand.Margin=new Thickness(18,23,0,22);brand.Children.Add(Design.Logo());Design.Gap(brand,9);
            var title=Design.Stack();title.Children.Add(Design.Label("GameBoost",23,null,true));title.Children.Add(Design.Label("PC   /   DESKTOP",10,Design.Muted,true));brand.Children.Add(title);
            DockPanel.SetDock(brand,Dock.Top);side.Children.Add(brand);
            var footer=Design.Stack();footer.Margin=new Thickness(18,10,14,18);
            footer.Children.Add(Design.Label("Full Performance Edition",12,null,true));Design.Gap(footer,4);footer.Children.Add(Design.Label("GameBoost PC   ·   v2.0",11,Design.Muted));
            DockPanel.SetDock(footer,Dock.Bottom);side.Children.Add(footer);
            var menu=Design.Stack();menu.Margin=new Thickness(10,2,10,0);
            SectionNav(menu,"MONITORAMENTO");
            Nav(menu,"Dashboard","\uE80F");Nav(menu,"Processos","\uE9D9");
            SectionNav(menu,"OTIMIZAÇÃO");
            Nav(menu,"Windows Tweaks","\uE713");Nav(menu,"Debloat","\uE74D");Nav(menu,"Gaming Tweaks","\uE7FC");Nav(menu,"Game Booster","\uE945");Nav(menu,"Perfis","\uE8B7");
            Nav(menu,"Diagnósticos","\uE9D9");Nav(menu,"Benchmark","\uE9D2");
            SectionNav(menu,"SISTEMA");
            Nav(menu,"Segurança","\uEA18");Nav(menu,"Restauração","\uE777");
            side.Children.Add(new ScrollViewer{Content=menu,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            Design.Put(layout,side,0);
            var main=new DockPanel();
            var header=Design.Columns(-1,-1);header.Margin=new Thickness(28,0,28,0);
            var trail=Design.Row();trail.Children.Add(Design.Icon("\uE80F",14,Design.Muted));Design.Gap(trail,10);
            trail.Children.Add(Design.Label("Painel   /   ",12,Design.Muted));trail.Children.Add(crumb);Design.Put(header,trail,0);
            var local=Design.Row();local.HorizontalAlignment=HorizontalAlignment.Right;
            local.Children.Add(Design.Label(DateTime.Now.ToString("dd MMM yyyy"),12,Design.Muted));Design.Gap(local,16);
            local.Children.Add(Design.Icon("\uE839",14,Design.Green));Design.Gap(local,6);local.Children.Add(Design.Label("Sessão local",12));Design.Put(header,local,1);
            var top=new Border{Height=52,BorderBrush=Design.Line,BorderThickness=new Thickness(0,0,0,1),Child=header};
            DockPanel.SetDock(top,Dock.Top);main.Children.Add(top);
            var foot=new Border{Child=status,Padding=new Thickness(28,5,10,6),BorderBrush=Design.Line,BorderThickness=new Thickness(0,1,0,0)};
            DockPanel.SetDock(foot,Dock.Bottom);main.Children.Add(foot);
            viewer.Content=body;body.Margin=new Thickness(27,23,27,20);main.Children.Add(viewer);Design.Put(layout,main,1);return layout;
        }
        void SectionNav(StackPanel menu,string name)
        {var t=Design.Label(name,10,Design.Muted,true);t.Margin=new Thickness(10,16,0,7);menu.Children.Add(t);}
        void Nav(StackPanel menu,string name,string glyph)
        {
            var b=Design.Button("",()=>Navigate(name));b.HorizontalAlignment=HorizontalAlignment.Stretch;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Padding=new Thickness(12,8,8,8);b.Margin=new Thickness(0,1,0,1);
            var r=Design.Row();r.Children.Add(Design.Icon(glyph,15));Design.Gap(r,12);r.Children.Add(Design.Label(name,13));b.Content=r;
            menu.Children.Add(b);nav[name]=b;
        }
        void Navigate(string name)
        {
            page=name;crumb.Text=name;body.Children.Clear();metrics.Clear();graph=null;processGrid=null;gameText=null;
            foreach(var pair in nav)
            {
                bool active=pair.Key==name;
                pair.Value.Background=active?Design.B("#3A2328"):Design.Side;
                var label=((StackPanel)pair.Value.Content).Children.OfType<TextBlock>();
                foreach(var t in label)t.Foreground=active?Design.Red:Design.Muted;
            }
            viewer.ScrollToTop();
            if(name=="Dashboard") Dashboard();
            else if(name=="Processos") ProcessesPage();
            else if(name=="Restauração") BackupPage();
            else if(name=="Segurança") SecurityPage();
            else if(name=="Game Booster") BoosterPage();
            else if(name=="Perfis") ProfilesPage();
            else if(name=="Debloat") DebloaterPage();
            else if(name=="Diagnósticos") PerformancePage();
            else if(name=="Benchmark") BenchmarkPage();
            else OptionsPage(name);
            if(SystemParameters.ClientAreaAnimation) body.BeginAnimation(OpacityProperty,new DoubleAnimation(.72,1,TimeSpan.FromMilliseconds(150)));
        }
        void Heading(string title,string subtitle,Button action=null)
        {
            var g=new DockPanel();
            if(action!=null){action.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(action,Dock.Right);g.Children.Add(action);}
            var p=Design.Stack();p.Children.Add(Design.Label(title,31,null,true));Design.Gap(p,4);p.Children.Add(Design.Label(subtitle,13,Design.Muted));g.Children.Add(p);
            body.Children.Add(g);Design.Gap(body,22);
        }
        void Sub(string text){Design.Gap(body,8);body.Children.Add(Design.Label(text,17,null,true));Design.Gap(body,10);}
        void Card(UIElement content){body.Children.Add(Design.Box(content,new Thickness(17)));Design.Gap(body,9);}
        static bool Confirm(string title,string text){return MessageBox.Show(text,title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
        async void Work(string label,Func<Task> action)
        {
            if(working||closing)return;
            working=true;IsEnabled=false;status.Text=label+"…";
            await gate.WaitAsync();
            try {await action();status.Text="Concluído • "+label;}
            catch(Exception ex){store.Log(label+" • "+ex.Message);status.Text="Atenção • "+label;MessageBox.Show(this,ex.Message,label,MessageBoxButton.OK,MessageBoxImage.Information);}
            finally{gate.Release();working=false;IsEnabled=true;}
        }
        async Task Tick()
        {
            if(working||closing||!gate.Wait(0))return;
            try
            {
                bool visible=IsVisible && WindowState!=WindowState.Minimized;
                bool readProcesses=visible && page=="Processos";
                var rules=prefs.Games.Select(g=>new GameRule{Path=g.Path,Enabled=g.Enabled,HighPower=g.HighPower,AboveNormal=g.AboveNormal,AffinityMask=g.AffinityMask,PauseMedia=g.PauseMedia==null?null:g.PauseMedia.ToList()}).ToArray();
                bool pollGame=(DateTime.UtcNow-lastBooster).TotalSeconds>=8 && (visible||rules.Any(g=>g.Enabled||g.HighPower||g.AboveNormal||g.AffinityMask!=0||(g.PauseMedia!=null&&g.PauseMedia.Count>0))||booster.Pending||booster.PowerBackup||booster.MediaActive||booster.SchedulingPending);
                if(pollGame)lastBooster=DateTime.UtcNow;
                Sample sample=null;List<ProcessRow> snapshot=null;
                await Task.Run(()=>{
                    if(visible)sample=telemetry.Read();
                    if(readProcesses)snapshot=processes.Read();
                    if(pollGame)booster.Update(rules);
                });
                if(sample!=null){history.Add(sample);history.RemoveAll(x=>(sample.Time-x.Time).TotalSeconds>60);UpdateMetrics(sample);}
                if(snapshot!=null && processGrid!=null){rows=snapshot;FilterProcesses();}
                if(gameText!=null)gameText.Text=booster.Detected;
                if(!working && sample!=null)status.Text="Monitoramento local   ·   Última leitura às "+sample.Time.ToString("HH:mm:ss");
            }catch(Exception ex){status.Text=ex.Message;store.Log("Monitoramento • "+ex.Message);}
            finally{gate.Release();}
        }
        static string Percent(double? value){return value.HasValue?value.Value.ToString("0")+"%":"—";}
        void Dashboard()
        {
            Heading("Visão geral","Acompanhe o desempenho do seu PC em tempo real.",Design.Button("⚡  Otimizar agora",()=>ApplyApproved(),true));
            var cards=Design.Columns(-1,10,-1,10,-1,10,-1);
            string[] keys={"CPU","RAM","GPU","Disco"},icons={"\uE950","\uE964","\uE7F4","\uEDA2"},captions={"Processador","Memória física","Motor mais ativo","Atividade de disco"};
            for(int i=0;i<keys.Length;i++)
            {
                var p=Design.Stack();var r=Design.Row();
                r.Children.Add(Design.Box(Design.Icon(icons[i],15,Design.Red),new Thickness(6),Design.B("#34252A")));Design.Gap(r,8);r.Children.Add(Design.Label(keys[i],13,null,true));p.Children.Add(r);
                Design.Gap(p,6);var val=Design.Label("—",30,null,true);metrics[keys[i]]=val;p.Children.Add(val);p.Children.Add(Design.Label(captions[i],11,Design.Muted));
                Design.Put(cards,Design.Box(p,new Thickness(14,12,14,12)),i*2);
            }
            body.Children.Add(cards);Design.Gap(body,14);
            var band=Design.Columns(-2.05,12,-1);
            var chart=Design.Stack();
            chart.Children.Add(Design.Label("Histórico de utilização",18,null,true));Design.Gap(chart,3);
            chart.Children.Add(Design.Label("Últimos 60 segundos",12,Design.Muted));Design.Gap(chart,12);
            var switcher=Design.Row();foreach(string key in keys)
            {
                var k=key;var b=Design.Button(k,()=>{metric=k;Navigate("Dashboard");});b.MinHeight=24;b.Padding=new Thickness(10,3,10,3);
                b.FontSize=11;b.Background=k==metric?Design.B("#44282C"):Design.Soft;b.Foreground=k==metric?Design.Red:Design.Muted;
                switcher.Children.Add(b);Design.Gap(switcher,4);
            }
            chart.Children.Add(switcher);Design.Gap(chart,12);graph=new UsageGraph{Height=127,History=history,Metric=metric};chart.Children.Add(graph);
            Design.Put(band,Design.Box(chart,new Thickness(17)),0);
            var system=Design.Stack();system.Children.Add(Design.Label("Estado do sistema",17,null,true));Design.Gap(system,15);
            countText=Info(system,"Processos ativos");temperatureText=Info(system,"Temperaturas");ramText=Info(system,"Memória em uso");
            commitText=Info(system,"Memória comprometida / limite");
            Design.Put(band,Design.Box(system,new Thickness(16)),2);body.Children.Add(band);Design.Gap(body,13);
            var bottom=Design.Columns(-2.05,12,-1);
            var inventory=Design.Stack();inventory.Children.Add(Design.Label("Hardware detectado",17,null,true));Design.Gap(inventory,10);
            HardwareLine(inventory,"CPU",hw.Cpu);HardwareLine(inventory,"GPU",hw.Gpu);HardwareLine(inventory,"OS",hw.Windows);
            Design.Put(bottom,Design.Box(inventory,new Thickness(16)),0);
            var profile=Design.Stack();profile.Children.Add(Design.Label("Perfil ativo",12,Design.Muted));profile.Children.Add(Design.Label(prefs.Selected,22,null,true));
            profile.Children.Add(Design.Label(prefs.Current.Approved.Count+" ajustes aprovados",12,Design.Muted));Design.Gap(profile,12);profile.Children.Add(Design.Button("Gerenciar perfis  ›",()=>Navigate("Perfis")));
            Design.Put(bottom,Design.Box(profile,new Thickness(16)),2);body.Children.Add(bottom);
            if(history.Count>0)UpdateMetrics(history.Last());
        }
        static TextBlock Info(StackPanel panel,string name)
        {panel.Children.Add(Design.Label(name,11,Design.Muted));var t=Design.Label("—",16,null,true);panel.Children.Add(t);Design.Gap(panel,10);return t;}
        static void HardwareLine(StackPanel p,string key,string value)
        {var g=Design.Columns(38,-1);Design.Put(g,Design.Label(key,11,Design.Muted,true),0);Design.Put(g,Design.Label(value,12),1);g.Margin=new Thickness(0,3,0,3);p.Children.Add(g);}
        void UpdateMetrics(Sample s)
        {
            if(page!="Dashboard")return;
            foreach(var pair in metrics)pair.Value.Text=Percent(UsageGraph.Value(s,pair.Key));
            countText.Text=s.Processes.ToString();
            var temps=new List<string>();
            if(s.GpuCelsius.HasValue)temps.Add("GPU "+s.GpuCelsius.Value.ToString("0")+" °C");
            if(s.Thermal.HasValue)temps.Add("ACPI "+s.Thermal.Value.ToString("0")+" °C");
            temperatureText.Text=temps.Count>0?string.Join("   ·   ",temps):"Sensor indisponível";
            ramText.Text=s.Ram.HasValue?s.UsedGB.ToString("0.0")+" / "+s.TotalGB.ToString("0.0")+" GB":"Indisponível";
            commitText.Text=s.CommittedGB.HasValue?s.CommittedGB.Value.ToString("0.0")+" / "+s.CommitLimitGB.Value.ToString("0.0")+" GB":"Indisponível";
            if(graph!=null)graph.InvalidateVisual();
        }
    }
}
