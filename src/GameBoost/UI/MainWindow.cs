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
        readonly Dictionary<string,AnimatedMetric> metrics=new Dictionary<string,AnimatedMetric>();
        readonly StackPanel body=Design.Stack();
        readonly TextBlock crumb=Design.Label("",12,Design.Muted), status=Design.Label("Lendo sensores…",11,Design.Muted);
        readonly ScrollViewer viewer=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        string page="", metric="CPU", report="", scanResult="", processFilter="";
        TextBlock gameText, ramText, commitText, temperatureText, gpuMemoryText;
        AnimatedMetric countMetric;
        UsageGraph graph;
        DataGrid processGrid;
        List<ProcessRow> rows=new List<ProcessRow>();
        DateTime lastBooster=DateTime.MinValue;
        DateTime lastSample=DateTime.MinValue;
        bool working, closing, closed;
        public MainWindow(Store storage)
        {
            store=storage; prefs=store.Read("perfis.json",()=>new Preferences());prefs.Upgrade();
            hw=Hardware.Detect();ReloadCatalog();booster=new Booster(store,catalog);
            latestComparison=store.Read<OptimizationComparison>("comparacao.json",()=>null);
            report=latestComparison!=null && latestComparison.Report!=null?latestComparison.Report:store.Read("relatorio.json",()=>"");
            Motion.Enabled=!prefs.DisableAnimations;
            Title="GameBoost PC";Width=1320;Height=850;MinWidth=760;MinHeight=535;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Background=Design.Bg;Foreground=Design.Text;FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding=true;SnapsToDevicePixels=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            Content=DecorateShell(Shell());
            Design.DarkTitleBar(this);
            StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized)Motion.Pause(this);};
            IsVisibleChanged+=(s,e)=>{if(!IsVisible)Motion.Pause(this);};
            ConfigureTray();
            Navigate("Dashboard");
            Loaded+=async (s,e)=>{PlayStartup();await Tick();if(!closing)timer.Start();};
            timer.Interval=TimeSpan.FromSeconds(2);timer.Tick+=async(s,e)=>await Tick();
            Closing+=async (s,e)=>{
                if(closed)return;
                e.Cancel=true;if(closing)return; closing=true;timer.Stop();toastTimer.Stop();Motion.Pause(this);
                if(captureCancellation!=null)captureCancellation.Cancel();
                if(downloadCancellation!=null)downloadCancellation.Cancel();
                if(impactCancellation!=null)impactCancellation.Cancel();
                await Dispatcher.Yield(DispatcherPriority.Background);
                await gate.WaitAsync();
                try
                {
                    await Task.Run((Action)booster.Restore);
                    ObserveServiceTrials(true);
                }
                catch(Exception ex){store.Log("Restauração pendente • "+ex.Message);MessageBox.Show(ex.Message,"Restauração pendente");}
                finally {DisposeTray();telemetry.Dispose();gate.Release();closed=true;Close();}
            };
        }
        void ReloadCatalog(){catalog=Catalog.Create(prefs,hw.GamingGpu);engine=new ChangeEngine(store,catalog);}
        UIElement Shell()
        {
            var layout=Design.Columns(220,-1);layout.Background=Design.Bg;
            var side=new DockPanel {Background=Design.RailFill,LastChildFill=true};
            var brand=Design.Row();brand.Margin=new Thickness(14,20,10,15);
            brand.Children.Add(Design.Box(Design.Logo(),new Thickness(5,4,5,4),Design.AccentSurface));Design.Gap(brand,10);
            var wordmark=Design.Label("GameBoost PC",17,null,true);brand.Children.Add(wordmark);
            DockPanel.SetDock(brand,Dock.Top);side.Children.Add(brand);
            var footer=Design.Row();footer.Margin=new Thickness(20,10,10,19);
            footer.Children.Add(Design.Icon("\uE946",13,Design.Muted));Design.Gap(footer,7);
            var version=Design.Label(ReleaseVersions.Current,11,Design.Muted);footer.Children.Add(version);footer.ToolTip="GameBoost PC "+ReleaseVersions.Current;
            DockPanel.SetDock(footer,Dock.Bottom);side.Children.Add(footer);
            side.Children.Add(new ScrollViewer{Content=WorkspaceMenu(),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            Design.Put(layout,side,0);
            var main=new DockPanel();
            var top=new Border{Height=43,Padding=new Thickness(28,0,26,0),Child=crumb,Background=Design.Side};
            DockPanel.SetDock(top,Dock.Top);main.Children.Add(top);
            workspaceBar=new Border{Child=workspaceTabs,Padding=new Thickness(27,2,27,4),Background=Design.Side,
                BorderBrush=Design.Line,BorderThickness=new Thickness(0,0,0,1)};
            DockPanel.SetDock(workspaceBar,Dock.Top);main.Children.Add(workspaceBar);
            var foot=new Border{Child=status,Padding=new Thickness(28,6,10,7),BorderBrush=Design.Line,BorderThickness=new Thickness(0,1,0,0),Background=Design.Side};
            DockPanel.SetDock(foot,Dock.Bottom);main.Children.Add(foot);
            viewer.Content=body;body.Margin=new Thickness(28,24,28,22);body.MaxWidth=1480;
            main.Children.Add(viewer);Design.Put(layout,main,1);
            layout.SizeChanged+=(s,e)=>{
                bool compact=e.NewSize.Width<1020;
                layout.ColumnDefinitions[0].Width=new GridLength(compact?72:220);
                wordmark.Visibility=version.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
                SetCompactNavigation(compact);
                body.Margin=compact?new Thickness(18,19,18,18):new Thickness(28,24,28,22);
            };
            return layout;
        }
        void Navigate(string name)
        {
            page=name;body.Children.Clear();metrics.Clear();gameProfileCards.Clear();graph=null;processGrid=null;gameText=null;
            UpdateWorkspace(name);
            viewer.ScrollToTop();
            if(name=="Dashboard") Dashboard();
            else if(name=="Processos") ProcessesPage();
            else if(name=="Restauração") BackupPage();
            else if(name=="Segurança") SecurityPage();
            else if(name=="Game Booster") BoosterPage();
            else if(name=="Perfis") ProfilesPage();
            else if(name==UltraPower.Name)UltraPage();
            else if(name=="Debloat") DebloaterPage();
            else if(name=="Diagnósticos") PerformancePage();
            else if(name=="Benchmark") BenchmarkPage();
            else if(name=="Diagnóstico do PC")SmartPcPage();
            else if(name.EndsWith(" Optimizer",StringComparison.Ordinal))OptimizerPage(name);
            else if(name=="Startup Manager")StartupPage();
            else if(name==ImpactRoute)ImpactPage();
            else if(name==ServicesRoute)ServicesPage();
            else if(name==SvchostRoute)SvchostPage();
            else if(name=="Histórico")HistoryPage();
            else if(name=="Configurações")SettingsPage();
            else if(name=="Ferramentas")ToolboxPage();
            else OptionsPage(name);
            Motion.Reveal(body,8);
        }
        void Heading(string title,string subtitle,Button action=null)
        {
            var g=new DockPanel();
            if(action!=null){action.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(action,Dock.Right);g.Children.Add(action);}
            var p=Design.Stack();p.Children.Add(Design.Label(title,33,null,true));Design.Gap(p,5);p.Children.Add(Design.Label(subtitle,13,Design.Muted));g.Children.Add(p);
            body.Children.Add(g);Design.Gap(body,21);
        }
        void Sub(string text){Design.Gap(body,8);body.Children.Add(Design.Label(text,17,null,true));Design.Gap(body,10);}
        void Card(UIElement content){body.Children.Add(Design.Box(content,new Thickness(17)));Design.Gap(body,9);}
        async void Work(string label,Func<Task> action)
        {
            if(working||closing)return;
            working=true;IsEnabled=false;status.Text=label+"…";
            await gate.WaitAsync();
            try {await action();status.Text="Concluído • "+label;Notify("Concluído  ·  "+label);}
            catch(OperationCanceledException){status.Text="Operação cancelada • "+label;}
            catch(Exception ex){store.Log(label+" • "+ex.Message);status.Text="Atenção • "+label;ShowResult(label,ex.Message);}
            finally{gate.Release();working=false;IsEnabled=true;}
        }
        async Task Tick()
        {
            if(working||closing||!gate.Wait(0))return;
            try
            {
                ObserveServiceTrials();
                bool visible=IsVisible && WindowState!=WindowState.Minimized;
                bool readProcesses=visible && page=="Processos";
                var rules=prefs.Games.Select(g=>new GameRule{Path=g.Path,SessionProfile=g.SessionProfile,LowerOptionalPriority=g.LowerOptionalPriority,Enabled=g.Enabled,HighPower=g.HighPower,AboveNormal=g.AboveNormal,AffinityMask=g.AffinityMask,PauseMedia=g.PauseMedia==null?null:g.PauseMedia.ToList()}).ToArray();
                bool pollGame=(DateTime.UtcNow-lastBooster).TotalSeconds>=8 && (visible||rules.Any(g=>g.Enabled||g.HighPower||g.AboveNormal||g.LowerOptionalPriority||g.AffinityMask!=0||GameSessionProfiles.Options(g.SessionProfile).Length>0||(g.PauseMedia!=null&&g.PauseMedia.Count>0))||booster.Pending||booster.PowerBackup||booster.MediaActive||booster.SchedulingPending||booster.SessionPending);
                if(pollGame)lastBooster=DateTime.UtcNow;
                bool readSample=visible&&(page=="Dashboard"||readProcesses)&&
                    (!prefs.LowImpactMonitoring||!booster.HasGame||(DateTime.UtcNow-lastSample).TotalSeconds>=6);
                if(readSample)lastSample=DateTime.UtcNow;
                if(!readSample&&!pollGame)return;
                Sample sample=null;List<ProcessRow> snapshot=null;
                var permanent=pollGame?engine.Journal.Where(c=>c.Status!="Restaurado").Select(c=>c.Id).ToArray():null;
                await Task.Run(()=>{
                    if(readSample)sample=telemetry.Read(readProcesses);
                    if(readProcesses&&sample!=null)snapshot=processes.Read(sample.ProcessGpu,true);
                    if(pollGame)booster.Update(rules,permanent);
                });
                if(sample!=null){history.Add(sample);history.RemoveAll(x=>(sample.Time-x.Time).TotalSeconds>60);UpdateMetrics(sample);}
                if(snapshot!=null && processGrid!=null){rows=snapshot;FilterProcesses();}
                if(gameText!=null)gameText.Text=booster.Detected;
                if(!working && sample!=null)status.Text="Monitoramento local   ·   Última leitura às "+sample.Time.ToString("HH:mm:ss");
            }catch(Exception ex){status.Text=ex.Message;store.Log("Monitoramento • "+ex.Message);}
            finally{gate.Release();}
        }
        void Dashboard()
        {
            var hero=new DockPanel();
            var actions=Design.Stack();actions.VerticalAlignment=VerticalAlignment.Center;actions.Margin=new Thickness(13,0,0,0);
            actions.Children.Add(Design.Button("Abrir ajustes",()=>Navigate("Windows Tweaks"),true));
            DockPanel.SetDock(actions,Dock.Right);hero.Children.Add(actions);
            var intro=Design.Stack();
            intro.Children.Add(Design.Label("Visão geral",35,null,true));Design.Gap(intro,5);
            intro.Children.Add(Design.Label("CPU, GPU, memória e disco em tempo real",13,Design.Muted));
            Design.Gap(intro,12);
            intro.Children.Add(Design.Label(hw.Windows,12,Design.Muted));
            hero.Children.Add(intro);
            var heroCard=Design.Raised(hero,new Thickness(23,20,23,20),Design.HeroFill);
            heroCard.BorderBrush=Design.AccentStroke;
            body.Children.Add(heroCard);Design.Gap(body,16);

            var cards=new AdaptiveTiles(137,4);
            string[] keys={"CPU","RAM","GPU","Disco"},icons={"\uE950","\uE964","\uE7F4","\uEDA2"},captions={"Processador","Memória física","Motor mais ativo","Atividade de disco"};
            for(int i=0;i<keys.Length;i++)
            {
                var p=Design.Stack();var r=Design.Row();
                r.Children.Add(Design.Box(Design.Icon(icons[i],15,Design.Red),new Thickness(7),Design.AccentSurface));
                Design.Gap(r,8);r.Children.Add(Design.Label(keys[i],13,null,true));p.Children.Add(r);
                Design.Gap(p,9);var val=new AnimatedMetric("0'%'");metrics[keys[i]]=val;p.Children.Add(val);
                p.Children.Add(Design.Label(captions[i],11,Design.Muted));
                cards.Children.Add(Design.Box(p,new Thickness(15,13,15,13)));
            }
            body.Children.Add(cards);Design.Gap(body,16);
            var chart=Design.Stack();
            chart.Children.Add(Design.Label("Utilização dos recursos",19,null,true));Design.Gap(chart,3);
            chart.Children.Add(Design.Label("Últimos 60 segundos",12,Design.Muted));Design.Gap(chart,13);
            var switcher=new WrapPanel();
            var tabs=new Dictionary<string,Button>();
            Action highlight=()=>{
                foreach(var item in tabs)
                {
                    item.Value.Background=item.Key==metric?Design.AccentSurface:Design.Soft;
                    item.Value.Foreground=item.Key==metric?Design.Red:Design.Muted;
                }
            };
            foreach(string key in keys)
            {
                var k=key;
                var b=Design.Button(k,()=>{metric=k;graph.Metric=k;graph.InvalidateVisual();highlight();Motion.Reveal(graph,3,160);});
                b.MinHeight=29;b.Padding=new Thickness(10,4,10,4);b.FontSize=11;b.Margin=new Thickness(0,0,6,4);
                tabs.Add(k,b);switcher.Children.Add(b);
            }
            highlight();
            chart.Children.Add(switcher);Design.Gap(chart,10);graph=new UsageGraph{Height=184,History=history,Metric=metric};chart.Children.Add(graph);
            var system=Design.Stack();system.Children.Add(Design.Label("Estado do sistema",17,null,true));Design.Gap(system,15);
            system.Children.Add(Design.Label("Processos ativos",11,Design.Muted));
            countMetric=new AnimatedMetric("0"){FontSize=23};system.Children.Add(countMetric);Design.Gap(system,11);
            temperatureText=Info(system,"Temperaturas");ramText=Info(system,"Memória em uso");
            commitText=Info(system,"Memória comprometida / limite");
            body.Children.Add(Design.Split(Design.Box(chart,new Thickness(19)),Design.Box(system,new Thickness(19))));
            Design.Gap(body,15);
            var inventory=Design.Stack();inventory.Children.Add(Design.Label("Hardware detectado",17,null,true));Design.Gap(inventory,10);
            HardwareLine(inventory,"CPU",hw.Cpu);HardwareLine(inventory,"GPU",hw.Gpu);HardwareLine(inventory,"OS",hw.Windows);
            var profile=Design.Stack();profile.Children.Add(Design.Label("Perfil ativo",12,Design.Muted));profile.Children.Add(Design.Label(prefs.Selected,22,null,true));
            profile.Children.Add(Design.Label(prefs.Current.Approved.Count+" ajustes aprovados",12,Design.Muted));Design.Gap(profile,12);profile.Children.Add(Design.Button("Gerenciar perfis  ›",()=>Navigate("Perfis")));
            body.Children.Add(Design.Split(Design.Box(inventory,new Thickness(17)),Design.Box(profile,new Thickness(17))));
            Sub("Memória gráfica por adaptador");
            gpuMemoryText=Design.Label("Aguardando leitura da GPU…",13);
            Card(gpuMemoryText);
            if(history.Count>0)UpdateMetrics(history.Last());
        }
        static TextBlock Info(StackPanel panel,string name)
        {panel.Children.Add(Design.Label(name,11,Design.Muted));var t=Design.Label("—",16,null,true);panel.Children.Add(t);Design.Gap(panel,10);return t;}
        static void HardwareLine(StackPanel p,string key,string value)
        {var g=Design.Columns(38,-1);Design.Put(g,Design.Label(key,11,Design.Muted,true),0);Design.Put(g,Design.Label(value,12),1);g.Margin=new Thickness(0,3,0,3);p.Children.Add(g);}
        void UpdateMetrics(Sample s)
        {
            if(page!="Dashboard")return;
            foreach(var pair in metrics)pair.Value.Read(UsageGraph.Value(s,pair.Key));
            countMetric.Read(s.Processes);
            var temps=new List<string>();
            if(s.GpuCelsius.HasValue)temps.Add("GPU "+s.GpuCelsius.Value.ToString("0")+" °C");
            if(s.GpuHotspot.HasValue)temps.Add("Hotspot "+s.GpuHotspot.Value.ToString("0")+" °C");
            if(s.Thermal.HasValue)temps.Add("ACPI "+s.Thermal.Value.ToString("0")+" °C");
            temperatureText.Text=temps.Count>0?string.Join("   ·   ",temps):"Sensor indisponível";
            ramText.Text=s.Ram.HasValue?s.UsedGB.ToString("0.0")+" / "+s.TotalGB.ToString("0.0")+" GB":"Indisponível";
            commitText.Text=s.CommittedGB.HasValue?s.CommittedGB.Value.ToString("0.0")+" / "+s.CommitLimitGB.Value.ToString("0.0")+" GB":"Indisponível";
            gpuMemoryText.Text=s.GraphicsMemory.Count==0?"Contadores de memória gráfica indisponíveis.":
                string.Join("\n\n",s.GraphicsMemory.Select(a=>a.Name+"\nVRAM dedicada   "+AdapterMemory.Format(a.DedicatedUsed,a.DedicatedCapacity)+
                    "    ·    Memória compartilhada   "+AdapterMemory.Format(a.SharedUsed,a.SharedLimit)));
            if(graph!=null)graph.InvalidateVisual();
        }
    }
}
