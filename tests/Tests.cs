using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Reflection;
using System.Windows.Media.Imaging;
using GameBoost;

public static class Tests
{
    sealed class LocalSetting : ISetting
    {
        public string Value="ausente";
        public int Writes;
        public bool FailAfterWrite;
        public string Read(){return Value;}
        public bool Accepts(string value){return new[]{"ausente","0","1"}.Contains(value);}
        public void Write(string value){Writes++;Value=value;if(FailAfterWrite)throw new IOException("Interrupção de teste");}
    }
    static int count;
    static void Check(bool condition,string name)
    {if(!condition)throw new Exception(name);Console.WriteLine("OK  "+name);count++;}
    static bool Reject(Action action){try{action();return false;}catch(InvalidOperationException){return true;}}
    [STAThread] public static int Main(string[] args)
    {
        try
        {
            var root=Path.Combine(Path.GetTempPath(),"GameBoost-tests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try{Run(root,args);}finally{foreach(var path in Directory.GetFiles(root))File.Delete(path);Directory.Delete(root);}
            Console.WriteLine(count+" verificações aprovadas.");return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
    static void Run(string root,string[] args)
    {
        var store=new Store(root);
        var setting=new LocalSetting();
        var options=new[]{new Option{Id="safe",Title="Ajuste de teste",Target="1",Setting=setting}};
        var engine=new ChangeEngine(store,options);
        var approved=new[]{"safe"};
        Check(Reject(()=>engine.Apply("safe",new string[0])) && setting.Writes==0,"Aprovação obrigatória");
        Check(engine.Apply("safe",approved)=="Aplicado" && setting.Value=="1","Aplicação confirmada");
        Check(engine.Apply("safe",approved)=="Já configurado" && setting.Writes==1,"Repetição idempotente");
        Check(new ChangeEngine(store,options).Journal.Single().Before=="ausente","Backup persistido");
        setting.Value="0";Check(Reject(()=>engine.Undo(engine.Journal[0])) && setting.Value=="0","Conflito externo preservado");
        setting.Value="1";Check(engine.Undo(engine.Journal[0])=="Restaurado"&&setting.Value=="ausente","Restauração individual");
        Check(engine.Undo(engine.Journal[0])=="Já restaurado","Restauração idempotente");
        setting.FailAfterWrite=true;
        try{engine.Apply("safe",approved);}catch(IOException){}
        setting.FailAfterWrite=false;engine=new ChangeEngine(store,options);
        Check(engine.Journal.Last().Status=="Pendente","Intenção preservada após interrupção");
        Check(engine.Undo(engine.Journal.Last())=="Restaurado" && setting.Value=="ausente","Recuperação após reinício");
        setting.Value="não suportado";Check(Reject(()=>engine.Apply("safe",approved)),"Formato desconhecido bloqueado");
        var prefs=new Preferences();prefs.Profiles[1].Approved.Add("mode");store.Save("perfis.json",prefs);
        var retrieved=store.Read("perfis.json",()=>new Preferences());
        Check(retrieved.Current.Approved.Count==0 && retrieved.Profiles[1].Approved.Single()=="mode","Aprovações independentes e JSON");
        var legacy=new Preferences{Selected="Gaming competitivo",Profiles=new List<Profile>{
            new Profile{Name="Gaming competitivo",Approved=new List<string>{"capture"}}}};
        legacy.Upgrade();
        Check(legacy.Profiles.Count==6 && legacy.Selected=="Competitive Gaming" && legacy.Current.Approved.Single()=="capture","Migração de perfis preserva aprovações");
        Check(GameScheduling.ParseMask("0xFF")==255 && GameScheduling.ParseMask("")==0 && Reject(()=>GameScheduling.ParseMask("0")) &&
            !GameScheduling.Eligible(Path.Combine(Environment.SystemDirectory,"svchost.exe")),"Afinidade inválida e executáveis do sistema bloqueados");
        var safeApp=new InstalledApp{Family="Microsoft.Windows.Photos_8wekyb3d8bbwe",Name="Fotos",Package="photos"};
        Check(safeApp.CanRemove && !new InstalledApp{Family=safeApp.Family,Package="photos",Protected=true}.CanRemove &&
            !new InstalledApp{Family="Microsoft.WindowsStore_8wekyb3d8bbwe",Package="store"}.CanRemove,"Lista de remoção protege Store e pacotes sinalizados");
        Check(safeApp.Recovery.StartsWith("Sem método"),"Reinstalação desconhecida informada");
        Check(GraphicsPreference.Merge("AutoHDREnable=1;GpuPreference=1;","GpuPreference=","GpuPreference=2;")==
            "AutoHDREnable=1;GpuPreference=2;" && GraphicsPreference.Merge("AutoHDREnable=1;GpuPreference=1;","GpuPreference=","ausente")==
            "AutoHDREnable=1;","Preferência gráfica preserva outras configurações no mesmo valor");
        store.Save("remocoes.json",new List<AppRemoval>{new AppRemoval{App=safeApp,Result="Pendente",Date=DateTime.Now}});
        Check(store.Read("remocoes.json",()=>new List<AppRemoval>()).Single().App.Name=="Fotos","Histórico de remoções persistido");
        var inventory=Apps.Read();
        Check(inventory.Items.Count>0 && inventory.Items.All(a=>!a.CanRemove || Apps.KnownFamily(a.Family)),
            "Inventário real sem alteração e remoção limitada ao catálogo");
        if(inventory.Warning!=null)Console.WriteLine(inventory.Warning);
        var csv=Path.Combine(root,"presentmon.csv");
        File.WriteAllLines(csv,new[]{"Application,ProcessID,SwapChainAddress,FrameTime"}.
            Concat(Enumerable.Repeat("\"Jogo, Exemplo.exe\",1,A,10",999)).Concat(new[]{"\"Jogo, Exemplo.exe\",1,A,40","Outro.exe,2,B,500","Outro.exe,2,B,NaN"}));
        var fps=FrameCapture.Parse(csv,"Antes");
        Check(fps.Frames==1000 && fps.Stream.Contains("Jogo, Exemplo") && fps.Low01==25 &&
            Math.Abs(fps.Average-1000/10.03)<0.01 && Math.Abs(fps.Low1-1000/13d)<0.01,"FPS e lows por fluxo real do CSV");
        var conflict=new ChangeEngine(store,new[]{
            new Option{Id="a",Resource="same",Title="A",Target="1",Setting=new LocalSetting()},
            new Option{Id="b",Resource="same",Title="B",Target="0",Setting=new LocalSetting()} },"conflict.json");
        conflict.Apply("a",new[]{"a"});
        Check(Reject(()=>conflict.Apply("b",new[]{"b"})),"Planos para o mesmo recurso exigem restaurar a primeira mudança");
        Check(!ProcessService.IsOptional(null)&&!ProcessService.IsOptional(@"C:\Temp\charmap.exe"),"Nome idêntico fora da pasta aprovada bloqueado");
        Check(ProcessService.IsOptional(ProcessService.CharacterMap),"Utilitário permitido por caminho exato");
        Check(new[]{"steam.exe","Discord.exe","obs64.exe","vgc.exe","MsMpEng.exe","svchost.exe"}.All(n=>!ProcessService.IsOptional(Path.Combine(Environment.SystemDirectory,n))),"Plataformas, anticheats e serviços protegidos");
        Check(!new GameRule().Enabled && !Booster.Matches(@"C:\Jogos\A.exe",@"D:\Jogos\A.exe"),"Booster exige caminho e autorização");
        Check(Telemetry.CpuDelta(10,100)==90 && !Telemetry.CpuDelta(1,0).HasValue,"Delta de CPU e amostra inválida");
        Check(!MediaSessions.Paths().Any(p=>p.IndexOf("steam",StringComparison.OrdinalIgnoreCase)>=0||p.IndexOf("discord",StringComparison.OrdinalIgnoreCase)>=0),"Pausa restrita a players de mídia");
        var media=new MediaSessions(store);media.Reconcile(new[]{@"C:\Temp\vlc.exe"});Check(!media.Active,"Caminho externo à lista de pausa ignorado");
        var blocked=new Store(Path.Combine(root,"blocked"));
        Directory.CreateDirectory(Path.Combine(root,"blocked","backups.json"));
        var unavailable=new ChangeEngine(blocked,options);
        setting.Value="ausente";int writes=setting.Writes;
        try{unavailable.Apply("safe",approved);}catch(IOException){}catch(UnauthorizedAccessException){}
        Check(writes==setting.Writes && unavailable.Journal.Count==0,"Falha ao persistir backup impede alteração");
        Directory.Delete(Path.Combine(root,"blocked","backups.json"));
        foreach(var f in Directory.GetFiles(Path.Combine(root,"blocked")))File.Delete(f);
        Directory.Delete(Path.Combine(root,"blocked"));
        var hw=Hardware.Detect();Check(hw.Cpu.Length>0,"Inventário real de hardware");
        using(var mon=new Telemetry())
        {
            var first=mon.Read();System.Threading.Thread.Sleep(1100);var s=mon.Read();
            Check(s.Processes>0&&s.Ram>=0&&s.Ram<=100&&s.Cpu>=0&&s.Cpu<=100,"Leitura nativa de RAM, CPU e processos");
            Console.WriteLine("Amostra real: CPU "+s.Cpu+"; RAM "+s.Ram+"; GPU "+s.Gpu+"; disco "+s.Disk+"; processos "+s.Processes);
        }
        var rows=new ProcessService().Read();Check(rows.Any(r=>r.Pid==System.Diagnostics.Process.GetCurrentProcess().Id),"Listagem real de processos");
        var executable=Path.Combine(Environment.SystemDirectory,"cmd.exe");
        Check(Scanner.Inspect(executable).Contains("SHA-256"),"Hash e consulta de assinatura local");
        if(!args.Contains("--ui"))return;
        var app=new Application();Design.Theme(app);
        var window=new MainWindow(store);
        typeof(MainWindow).GetField("apps",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(window,inventory);
        var samples=(List<Sample>)typeof(MainWindow).GetField("history",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(window);
        using(var monitor=new Telemetry())
        for(int i=0;i<(args.Contains("--preview")?9:2);i++){samples.Add(monitor.Read());if(i==0||args.Contains("--preview"))System.Threading.Thread.Sleep(1000);}
        var nav=typeof(MainWindow).GetMethod("Navigate",BindingFlags.NonPublic|BindingFlags.Instance);
        var content=(FrameworkElement)window.Content;
        foreach(string page in new[]{"Dashboard","Processos","Windows Tweaks","Gaming Tweaks","Game Booster","Perfis","Segurança","Restauração","Debloat","Diagnósticos","Benchmark"})
        {
            nav.Invoke(window,new object[]{page});
            content.Measure(new Size(1250,800));content.Arrange(new Rect(0,0,1250,800));content.UpdateLayout();
            var bitmap=new RenderTargetBitmap(1250,800,96,96,PixelFormats.Pbgra32);bitmap.Render(content);
            Check(content.ActualWidth>900 && bitmap.PixelWidth==1250,"Tela WPF • "+page);
            if(page=="Dashboard" && args.Contains("--preview"))
            {
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                using(var file=File.Create(Path.Combine(Environment.CurrentDirectory,"artifacts","dashboard.png")))png.Save(file);
            }
        }
        nav.Invoke(window,new object[]{"Dashboard"});
        samples.Clear();
        window.ShowInTaskbar=false;window.ShowActivated=false;window.WindowStartupLocation=WindowStartupLocation.Manual;
        window.Left=-30000;window.Top=-30000;
        var frame=new System.Windows.Threading.DispatcherFrame();
        var deadline=DateTime.UtcNow.AddSeconds(20);
        var watch=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
        bool closeRequested=false;
        window.Closed+=(s,e)=>frame.Continue=false;
        watch.Tick+=(s,e)=>{
            if(DateTime.UtcNow>=deadline){frame.Continue=false;return;}
            if(!closeRequested && samples.Count>=2){closeRequested=true;window.Close();}
        };
        window.Show();watch.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);watch.Stop();
        Check(closeRequested && !window.IsVisible && samples.Last().Cpu.HasValue,"Ciclo real de abertura, coleta periódica e fechamento");
    }
}
