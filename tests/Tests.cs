using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        Check(legacy.Profiles.Count==7 && legacy.Selected=="Competitive Gaming" && legacy.Current.Approved.Single()=="capture" &&
            legacy.Profiles.Single(p=>p.Name==UltraPower.Name).Approved.Count==0,"Migração de perfis preserva aprovações e inicia ULTRA POWER vazio");
        var ultraCandidates=new[]{new Option{Id="mode",Risk="Baixo"},new Option{Id="capture",Risk="Baixo"},
            new Option{Id="hags",Risk="Moderado",Available=false},new Option{Id="animation",Risk="Experimental"},
            new Option{Id="unknown",Risk="Seguro"}};
        Check(UltraPower.Plan(ultraCandidates,new[]{"mode","hags","animation","unknown"}).Single().Id=="mode",
            "ULTRA POWER exige seleção e exclui ajustes desconhecidos, indisponíveis e experimentais");
        var simulatedGpu=new AdapterMemory{Luid="00000000_00000042",Name="GPU de teste",DedicatedCapacity=8000,SharedLimit=6000};
        var dedicated=new[]{new KeyValuePair<string,double>("luid_0x0_0x42_phys_0",100),
            new KeyValuePair<string,double>("luid_0x0_0x42_phys_0#1",100),
            new KeyValuePair<string,double>("luid_0x0_0x42_phys_1",40)};
        var shared=new[]{new KeyValuePair<string,double>("luid_0x0_0x42_phys_0",0),
            new KeyValuePair<string,double>("luid_0x0_0x43_phys_0",12)};
        var memory=GpuMemory.Merge(new[]{simulatedGpu},dedicated,shared);
        Check(memory[0].DedicatedUsed==140 && memory[0].SharedUsed==0 && memory[0].SharedLimit==6000 &&
            memory[0].DedicatedCapacity==8000 && !memory[1].DedicatedUsed.HasValue && memory[1].SharedUsed==12,
            "VRAM e memória compartilhada isoladas por adaptador sem duplicar instâncias");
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
        Check(fps.Minimum==25&&fps.Maximum==100&&fps.Series.Count<=240&&fps.Comparable(fps)&&
            !fps.Comparable(new FrameResult{Application="Outro.exe",Source=fps.Source}),"Frametime, extremos e proteção da comparação");
        File.WriteAllLines(csv,new[]{"Application,ProcessID,SwapChainAddress,FrameTime,GPUBusy","jogo.exe,2,A,16.7,9.4","jogo.exe,2,A,20,N/A","menu.exe,2,B,10,50"});
        var withBusy=FrameCapture.Parse(csv,"Depois");
        Check(withBusy.Frames==2&&Math.Abs(withBusy.GpuBusyMs.Value-9.4)<0.01,"GPU Busy separado por fluxo e valor ausente ignorado");
        Check(ReleaseVersions.Compare("v3.0.0","3.0.0-beta.10")>0&&ReleaseVersions.Compare("v3.0.0-beta.10","v3.0.0-beta.2")>0&&
            ReleaseVersions.Latest(new[]{new GameBoostRelease{tag_name="v3.0.0-beta.2",prerelease=true},new GameBoostRelease{tag_name="v2.5"}},false).tag_name=="v2.5",
            "Ordenação de versões e canais do atualizador");
        var asset=new ReleaseAsset{name="GameBoost-PC.zip",size=500,digest="sha256:"+new string('a',64),
            browser_download_url="https://github.com/VitorBrag/GameBost-PC/releases/download/v3/GameBoost-PC.zip"};
        Check(Releases.CanDownload(asset),"Arquivo da release com digest reconhecido");
        asset.browser_download_url="https://github.com/outro/GameBost-PC/releases/download/v3/GameBoost-PC.zip";
        Check(!Releases.CanDownload(asset),"Atualizador recusa ativos de outro repositório");
        var groups=ProcessGroup.Build(new[]{new ProcessRow{Name="Game",Path=@"C:\Games\A.exe",Ram=8,Cpu=2},
            new ProcessRow{Name="game",Path=@"c:\games\a.exe",Ram=5,Cpu=3},
            new ProcessRow{Name="Game",Path=@"C:\Outra\A.exe"}});
        Check(groups.Count==2&&groups[0].Count==2&&groups[0].Ram==13&&groups[0].Cpu==5&&groups[1].Ram==null,
            "Grupos por executável preservam telemetria indisponível");
        Check(GameLibrary.PlatformForPath(@"E:\SteamLibrary\steamapps\common\Game\x.exe")=="Steam" &&
            GameLibrary.PlatformForPath(@"C:\XboxGames\Game\Content\x.exe")=="Xbox"&&
            GameLibrary.PlatformForPath(@"D:\Games\Game.exe")==null,"Reconhecimento de bibliotecas sem autorizar ajustes");
        var temporary=new LocalSetting();
        var edge=new LocalSetting();
        var session=new SessionTweaks(store,new[]{new Option{Id="capture",Title="Captura",Target="1",Setting=temporary},
            new Option{Id="edge.background",Title="Edge",Target="1",Setting=edge}});
        session.Reconcile(new[]{"Ultra Power"},new[]{"edge.background"});
        Check(temporary.Value=="1"&&edge.Writes==0&&session.Pending,"Sessão preserva ajustes sob controle permanente");
        session.Reconcile(new[]{"Gaming","Normal"},new string[0]);
        Check(temporary.Writes==1,"Sessões simultâneas não reaplicam ajustes compartilhados");
        session.Reconcile(new[]{"Normal"},new string[0]);
        Check(temporary.Value=="ausente"&&!session.Pending,"Tweak temporário restaurado após o último jogo");
        var backupPath=Path.Combine(root,"exportado.json");
        var copied=new LocalSetting{Value="1"};
        var exporter=new ChangeEngine(store,new[]{new Option{Id="restore",Title="Importado",Target="1",Setting=copied}},"outro-backup.json");
        BackupExchange.Export(store,backupPath,new[]{new Change{Id="restore",Before="ausente",After="1",Status="Aplicado"}});
        Check(exporter.Import(BackupExchange.Read(store,backupPath))==1&&copied.Writes==0&&
            exporter.Import(BackupExchange.Read(store,backupPath))==0,"Importação autenticada é idempotente e só consulta o Windows");
        Check(exporter.Undo(exporter.Journal.Single())=="Restaurado"&&copied.Value=="ausente","Backup importado permite restaurar");
        var changed=LocalExchange.Read<BackupFile>(backupPath,1024*1024);
        changed.Mac=Convert.ToBase64String(new byte[32]);LocalExchange.Write(backupPath,changed);
        bool invalid=false;
        try{BackupExchange.Read(store,backupPath);}catch(InvalidDataException){invalid=true;}
        Check(invalid,"Adulteração de backup rejeitada");
        var conflict=new ChangeEngine(store,new[]{
            new Option{Id="a",Resource="same",Title="A",Target="1",Setting=new LocalSetting()},
            new Option{Id="b",Resource="same",Title="B",Target="0",Setting=new LocalSetting()} },"conflict.json");
        conflict.Apply("a",new[]{"a"});
        Check(Reject(()=>conflict.Apply("b",new[]{"b"})),"Planos para o mesmo recurso exigem restaurar a primeira mudança");
        var ultraTest=new ChangeEngine(store,new[]{new Option{Id="mode",Title="Game Mode",Target="1",Setting=new LocalSetting()}},"ultra-test.json");
        ultraTest.Apply("mode",new[]{"mode"},UltraPower.Name);
        Check(store.Read("ultra-test.json",()=>new List<Change>()).Single().Origin==UltraPower.Name &&
            ultraTest.Undo(ultraTest.Journal.Single())=="Restaurado","Backup ULTRA POWER registra a origem e permite desfazer");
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
        Check(HardwareProfiles.Match(new Hardware{Cpu="AMD Ryzen 7 7800X3D",Gpu="RTX 3080 Ti"},null,false)
            .Any(p=>p.Name=="AMD Ryzen X3D"),"Detecção de perfil Ryzen X3D por hardware");
        var topology=CpuTopology.Read();
        Check(topology.Count==0||topology.GroupBy(c=>c.Group+":"+c.Thread).All(g=>g.Count()==1),"Topologia nativa sem processadores lógicos duplicados");
        using(var mon=new Telemetry())
        {
            var first=mon.Read();System.Threading.Thread.Sleep(1100);var s=mon.Read();
            Check(s.Processes>0&&s.Ram>=0&&s.Ram<=100&&s.Cpu>=0&&s.Cpu<=100,"Leitura nativa de RAM, CPU e processos");
            Console.WriteLine("Amostra real: CPU "+s.Cpu+"; RAM "+s.Ram+"; GPU "+s.Gpu+"; disco "+s.Disk+"; processos "+s.Processes);
            foreach(var card in s.GraphicsMemory)
                Console.WriteLine("Memória GPU • "+card.Name+" • dedicada "+AdapterMemory.Format(card.DedicatedUsed,card.DedicatedCapacity)+
                    " • compartilhada "+AdapterMemory.Format(card.SharedUsed,card.SharedLimit));
        }
        var rows=new ProcessService().Read(null,true);Check(rows.Any(r=>r.Pid==System.Diagnostics.Process.GetCurrentProcess().Id&&r.Threads>0),"Listagem real de processos e threads");
        var measured=ImpactSession.Capture(0,false,System.Threading.CancellationToken.None).GetAwaiter().GetResult();
        Check(measured.Samples==1&&measured.Current.All(row=>row.Pid>0)&&measured.Apps.Sum(group=>group.Now)==measured.LastCount,
            "Scanner lê somente processos reais e conta cada PID uma vez");
        string browserPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Google\Chrome\Application\chrome.exe");
        var at=DateTime.Now;
        var browserRows=new List<ProcessRow>{
            new ProcessRow{Pid=112,Name="chrome",Path=browserPath,Cpu=1,Ram=51,Tcp=3,IoMiB=0.50,CanAskToClose=true,Birth=at.AddMinutes(-1).Ticks},
            new ProcessRow{Pid=113,Name="chrome",Path=browserPath,Cpu=3,Ram=19,Tcp=2,IoMiB=1.25,Birth=at.AddMinutes(-1).Ticks},
            new ProcessRow{Pid=120,Name="msedgewebview2",Path=@"C:\Program Files\Microsoft\EdgeWebView\msedgewebview2.exe",Ram=15}};
        var groupedImpact=ImpactSession.Build(new[]{new ImpactSample{Time=at,Processes=browserRows},
            new ImpactSample{Time=at.AddSeconds(2),Processes=browserRows.Skip(1).ToList()}});
        var browser=groupedImpact.Apps.Single(group=>group.Name=="chrome");
        Check(browser.Now==1&&browser.PeakCount==2&&browser.PeakCpu==4&&browser.PeakRam==70&&browser.PeakTcp==5&&browser.PeakIo==1.75&&
            browser.CpuTime==at&&browser.DiskMiB==null&&browser.NetworkMiB==null&&groupedImpact.LimitedVisibility&&
            groupedImpact.Apps.Single(group=>group.Name=="msedgewebview2").Advice.Contains("preservado"),
            "Navegador agrupado, horário de pico real e WebView2 preservado");
        Check(ServiceReview.CanOffer("Fax","3",true,false)&&!ServiceReview.CanOffer("Fax","3",true,true)&&
            !ServiceReview.CanOffer("Fax","3",false,false)&&!ServiceReview.CanOffer("WinDefend","2",true,false)&&
            !ServiceReview.CanOffer("bthserv","3",true,false),"Serviços só são elegíveis após checar a lista opcional e suas dependências");
        CheckImpactTrace(browserPath);
        CheckServiceTrial(store);
        var systemHost=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"System32","svchost.exe");
        var hostRows=new[]{new ProcessRow{Pid=701,Name="svchost",Path=systemHost,Cpu=2.4,Ram=41},
            new ProcessRow{Pid=702,Name="svchost",Path=Path.Combine(root,"svchost.exe"),Ram=8},
            new ProcessRow{Pid=703,Name="svchost",Path=null}};
        var knownServices=new[]{new ReviewedService{Pid=701,Name="RpcSs",Display="RPC",Review="Preservado",Purpose="Comunicação do Windows"},
            new ReviewedService{Pid=701,Name="RpcEptMapper",Display="Mapeador RPC",Review="Preservado",Purpose="Pontos de comunicação"}};
        var analyzers=SvchostAnalysis.Build(hostRows,knownServices);
        Check(analyzers.Single(host=>host.Pid==701).Count==2&&analyzers.Single(host=>host.Pid==701).Ram==41&&
            analyzers.Single(host=>host.Pid==702).Identity.Contains("fora")&&analyzers.Single(host=>host.Pid==703).Identity.Contains("não verificado")&&
            !ProcessExplanation.CanOfferClose(systemHost),"Svchost agrupa serviços sem duplicar métricas, sinaliza a origem e impede fechamento");
        var spotify=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Spotify","Spotify.exe");
        var discord=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Discord","app-1.0.1","Discord.exe");
        Check(ProcessExplanation.CanOfferClose(spotify)&&ProcessExplanation.CanOfferClose(discord)&&
            !ProcessExplanation.CanOfferClose(Path.Combine(root,"Spotify.exe"))&&!ProcessExplanation.CanOfferClose(Path.Combine(root,"Discord.exe")),
            "Fechamento opcional de apps reconhece instalações e rejeita nomes copiados");
        List<ReviewedService> actualServices=null;
        try
        {
            actualServices=ServiceReview.Read(rows);
            Check(actualServices.All(service=>service.Pid==0||service.Hosted==actualServices.Count(other=>other.Pid==service.Pid)),
                "O inventário associa serviços compartilhados ao mesmo PID");
            Check(actualServices.Where(service=>service.State=="Não consultado").All(service=>service.Pid==0&&!service.CanDisable),
                "Inventário do Registro mantém ações indisponíveis quando faltam estado e dependentes ao vivo");
        }
        catch(System.ComponentModel.Win32Exception ex){Console.WriteLine("Inventário de serviços indisponível neste ambiente: "+ex.NativeErrorCode);}
        catch(UnauthorizedAccessException){Console.WriteLine("Inventário de serviços com acesso restrito neste ambiente.");}
        var executable=Path.Combine(Environment.SystemDirectory,"cmd.exe");
        Check(Scanner.Inspect(executable).Contains("SHA-256"),"Hash e consulta de assinatura local");
        if(!args.Contains("--ui"))return;
        var app=new Application();Design.Theme(app);
        var window=new MainWindow(store);
        typeof(MainWindow).GetField("impact",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(window,groupedImpact);
        typeof(MainWindow).GetField("serviceProcesses",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(window,hostRows.ToList());
        typeof(MainWindow).GetField("reviewedServices",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(window,actualServices??
            new List<ReviewedService>{new ReviewedService{Name="Fax",Display="Fax",State="Parado",Startup="Manual",CanDisable=true}});
        typeof(MainWindow).GetField("apps",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(window,inventory);
        var samples=(List<Sample>)typeof(MainWindow).GetField("history",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(window);
        using(var monitor=new Telemetry())
        for(int i=0;i<(args.Contains("--preview")?9:2);i++){samples.Add(monitor.Read());if(i==0||args.Contains("--preview"))System.Threading.Thread.Sleep(1000);}
        var nav=typeof(MainWindow).GetMethod("Navigate",BindingFlags.NonPublic|BindingFlags.Instance);
        var content=(FrameworkElement)window.Content;
        foreach(string page in new[]{"Dashboard","Processos","Windows Tweaks","Gaming Tweaks","Game Booster","Perfis","Segurança","Restauração","Debloat","Diagnósticos","Benchmark",UltraPower.Name,"Ferramentas",
            "Diagnóstico do PC","CPU Optimizer","GPU Optimizer","RAM Optimizer","Network Optimizer","Storage Optimizer","Latency Optimizer","Startup Manager","Histórico","Configurações",
            "Impacto dos apps","Serviços","Svchost Analyzer"})
        {
            nav.Invoke(window,new object[]{page});
            content.Measure(new Size(1250,800));content.Arrange(new Rect(0,0,1250,800));content.UpdateLayout();
            var bitmap=new RenderTargetBitmap(1250,800,96,96,PixelFormats.Pbgra32);bitmap.Render(content);
            Check(content.ActualWidth>900 && bitmap.PixelWidth==1250,"Tela WPF • "+page);
            if(args.Contains("--preview") && (page=="Dashboard"||page=="Debloat"||page=="Windows Tweaks"))
            {
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                string preview=page=="Dashboard"?"dashboard":page=="Debloat"?"aplicativos":"ajustes";
                using(var file=File.Create(Path.Combine(Environment.CurrentDirectory,"artifacts",preview+".png")))png.Save(file);
            }
        }
        var tabs=(System.Windows.Controls.WrapPanel)typeof(MainWindow).GetField("workspaceTabs",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(window);
        var sectionButtons=(System.Collections.IDictionary)typeof(MainWindow).GetField("workspaceButtons",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(window);
        nav.Invoke(window,new object[]{"Debloat"});
        Check(sectionButtons.Count==6&&tabs.Children.OfType<System.Windows.Controls.Button>().Any(b=>Equals(b.Content,"Inicialização")),
            "Menu principal compacto com navegação contextual de aplicativos");
        nav.Invoke(window,new object[]{"CPU Optimizer"});
        Check(tabs.Children.OfType<System.Windows.Controls.Button>().Any(b=>Equals(b.Content,"Todos os módulos")),
            "Ferramentas especializadas mantêm o caminho de volta aos módulos");
        CheckTweakReview(window,nav,store);
        foreach(string compactPage in new[]{"Dashboard","Windows Tweaks","Game Booster",UltraPower.Name})
        {
            nav.Invoke(window,new object[]{compactPage});
            content.Measure(new Size(780,560));content.Arrange(new Rect(0,0,780,560));content.UpdateLayout();
            var compact=new RenderTargetBitmap(780,560,96,96,PixelFormats.Pbgra32);compact.Render(content);
            Check(content.ActualWidth==780&&compact.PixelHeight==560,"Layout compacto • "+compactPage);
            if(args.Contains("--preview") && compactPage=="Dashboard")
            {
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(compact));
                using(var file=File.Create(Path.Combine(Environment.CurrentDirectory,"artifacts","dashboard-compacto.png")))encoder.Save(file);
            }
        }
        var comparisonMethod=typeof(MainWindow).GetMethod("ComparisonCard",BindingFlags.NonPublic|BindingFlags.Static);
        var comparison=new OptimizationComparison{Before=new OptimizationReading{Cpu=12.5,Processes=6},After=new OptimizationReading{Cpu=8.5,Processes=5}};
        store.Save("comparison-test.json",comparison);
        var comparisonCard=(FrameworkElement)comparisonMethod.Invoke(null,new object[]{store.Read<OptimizationComparison>("comparison-test.json",()=>null)});
        var bars=Tree(comparisonCard).OfType<ProgressBar>().ToArray();
        Check(bars.Select(bar=>bar.Value).SequenceEqual(new[]{12.5,8.5,6d,5d}),"Comparação usa leituras persistidas e omite barras para sensores indisponíveis");
        var coverPath=Path.Combine(root,"cover-test.png");
        var coverBitmap=BitmapSource.Create(2,2,96,96,PixelFormats.Bgra32,null,new byte[16],8);
        var coverPng=new PngBitmapEncoder();coverPng.Frames.Add(BitmapFrame.Create(coverBitmap));
        using(var file=File.Create(coverPath))coverPng.Save(file);
        var gameTile=typeof(MainWindow).GetMethod("GameTile",BindingFlags.NonPublic|BindingFlags.Instance);
        var tile=(FrameworkElement)gameTile.Invoke(window,new object[]{new InstalledGame{Name="Jogo de teste",Platform="Steam",Directory=root,CoverPath=coverPath}});
        Check(Tree(tile).OfType<Border>().Any(border=>border.Background is ImageBrush)&&
            Tree(tile).OfType<TextBlock>().Any(label=>label.Text=="Jogo de teste"),"Biblioteca renderiza capa local e nome do jogo");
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

    static IEnumerable<DependencyObject> Tree(DependencyObject root)
    {
        yield return root;
        foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach(var descendant in Tree(child))yield return descendant;
    }

    static void CheckServiceTrial(Store store)
    {
        var fake=new LocalSetting{Value="0"};
        var option=new Option{Id="service.test",Title="Serviço de teste",Setting=fake,Target="1"};
        var engine=new ChangeEngine(store,new[]{option},"temporary-service-test.json");
        bool hasBackup=false;
        engine.Apply(option.Id,new[]{option.Id},"Teste temporário",change=>{
            hasBackup=store.Read("temporary-service-test.json",()=>new List<Change>()).Single().Before=="0";
            fake.Write(change.After);
        });
        var recorded=engine.Journal.Single();
        Check(hasBackup&&!engine.RecordRestored(recorded)&&fake.Writes==1,"Teste temporário persiste a configuração original antes de qualquer escrita");
        fake.Value="0";
        Check(engine.RecordRestored(recorded)&&recorded.Status=="Restaurado"&&fake.Writes==1,
            "GameBoost reconhece a restauração externa sem reescrever a configuração");
        var type=typeof(ServiceReview).Assembly.GetType("GameBoost.ServiceTrial");
        var script=(string)type.GetMethod("Script",BindingFlags.Static|BindingFlags.NonPublic)
            .Invoke(null,new object[]{"Fax","3",@"Local\GameBoost.ServiceTrial.validation",123,456L});
        var encoded=Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        string parsed=Commands.ReadPS("$code=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('"+encoded+
            "')); $tokens=$null; $issues=$null; $null=[Management.Automation.Language.Parser]::ParseInput($code,[ref]$tokens,[ref]$issues); "+
            "if($issues.Count){throw ($issues|Out-String)}; 'OK'");
        Check(parsed=="OK"&&script.Contains("finally")&&script.Contains("Set-Startup $mode"),
            "Comando de teste do serviço é validado pelo PowerShell sem executá-lo");
    }

    static void CheckImpactTrace(string browserPath)
    {
        const BindingFlags member=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var traceType=typeof(ImpactSession).Assembly.GetType("GameBoost.ImpactTrace");
        var recordType=traceType.GetNestedType("TraceRecord",BindingFlags.NonPublic);
        var trace=Activator.CreateInstance(traceType,true);
        long start=(long)traceType.GetField("startFileTime",member).GetValue(trace);
        var eventData=System.Runtime.InteropServices.Marshal.AllocHGlobal(64);
        try
        {
            Action<string,byte,byte,ushort> emit=(provider,opcode,version,length)=>{
                var record=Activator.CreateInstance(recordType);
                recordType.GetField("Provider",member).SetValue(record,new Guid(provider));
                recordType.GetField("Opcode",member).SetValue(record,opcode);
                recordType.GetField("Version",member).SetValue(record,version);
                recordType.GetField("Length",member).SetValue(record,length);
                recordType.GetField("FileTime",member).SetValue(record,start+TimeSpan.TicksPerSecond);
                recordType.GetField("Data",member).SetValue(record,eventData);
                traceType.GetMethod("ReadEvent",member).Invoke(trace,new[]{record});
            };
            System.Runtime.InteropServices.Marshal.WriteInt32(eventData,0,112);
            System.Runtime.InteropServices.Marshal.WriteInt32(eventData,4,541);
            emit("3d6fa8d1-fe05-11d0-9dda-00c04fd7ba7c",3,2,8);
            System.Runtime.InteropServices.Marshal.WriteInt32(eventData,8,2097152);
            System.Runtime.InteropServices.Marshal.WriteInt32(eventData,48,541);
            emit("3d6fa8d4-fe05-11d0-9dda-00c04fd7ba7c",10,3,52);
            System.Runtime.InteropServices.Marshal.WriteInt32(eventData,4,1048576);
            emit("9a280ac0-c8e0-11d1-84e2-00c04fb998a2",10,2,8);
            emit("9a280ac0-c8e0-11d1-84e2-00c04fb998a2",14,2,8);
            traceType.GetField("usable",member).SetValue(trace,true);
            var key=browserPath;
            var impacts=new Dictionary<string,AppImpact>{{key,new AppImpact()}};
            var rows=new List<ProcessRow>{new ProcessRow{Pid=112,Name="chrome",Path=browserPath,Birth=DateTime.FromFileTimeUtc(start).Ticks}};
            traceType.GetMethod("Annotate",member).Invoke(trace,new object[]{new[]{new ImpactSample{Processes=rows}},impacts});
            Check(impacts[key].DiskMiB==2&&impacts[key].NetworkMiB==1&&impacts[key].DiskTime.HasValue&&impacts[key].NetworkTime.HasValue,
                "Eventos ETW de disco e TCP contam bytes por PID e ignoram retransmissão");
        }
        finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(eventData);}
    }

    static void Mark(CheckBox check,bool selected)
    {
        check.IsChecked=selected;
        check.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    static void CheckTweakReview(MainWindow window,MethodInfo navigate,Store store)
    {
        const BindingFlags instance=BindingFlags.Instance|BindingFlags.NonPublic;
        var catalog=(List<Option>)typeof(MainWindow).GetField("catalog",instance).GetValue(window);
        var body=(Panel)typeof(MainWindow).GetField("body",instance).GetValue(window);
        var newIds=new[]{"visual.client","visual.menus","visual.combo","visual.tooltips","visual.list-scroll",
            "power.sleep.ac","power.display.ac","power.throttling","notifications.suggestions","notifications.setup",
            "notifications.sound","privacy.language","privacy.launch-tracking","search.cloud","privacy.consumer","updates.delivery.http","audio.ducking",
            "gamebar.controller","gamebar.tips"};
        Check(newIds.All(id=>{
            var option=catalog.Single(o=>o.Id==id);
            return option.Setting.Accepts(option.Target)&&option.Source.StartsWith("https://")&&!string.IsNullOrEmpty(option.Effects);
        })&&catalog.Single(o=>o.Id=="updates.delivery.http").Target=="0",
            "Catálogo com 19 ajustes documentados e atualizações mantidas em modo HTTP");
        var read=typeof(MainWindow).GetMethod("GetMarkedTweaks",instance);
        var review=typeof(MainWindow).GetMethod("CreateTweakReview",instance);
        var complete=typeof(MainWindow).GetMethod("CompleteTweakSelection",instance);
        var pendingRestore=typeof(MainWindow).GetMethod("GetMarkedRestorations",instance);
        Func<string,CheckBox> checkbox=id=>Tree(body).OfType<CheckBox>().Single(check=>AutomationProperties.GetAutomationId(check)=="tweak."+id);
        var initial=store.Read("perfis.json",()=>new Preferences()).Current.Approved.ToArray();
        var priorJournal=store.Read("backups.json",()=>new List<Change>()).Count;
        navigate.Invoke(window,new object[]{"Windows Tweaks"});
        Check(!Tree(body).OfType<Button>().Single(button=>Equals(button.Content,"Revisar marcações")).IsEnabled &&
            Tree(body).OfType<CheckBox>().Where(check=>AutomationProperties.GetName(check).StartsWith("Marcar ")).All(check=>check.IsChecked==false),
            "Seleção manual inicia vazia e revisão fica desabilitada");
        Check(!checkbox("power.throttling").IsEnabled,"Ajuste experimental exige ação individual");
        var animated=checkbox("notifications.suggestions");
        animated.ApplyTemplate();
        Check(animated.Template.FindName("Tick",animated) is FrameworkElement,"Caixa de ajuste usa o indicador de seleção personalizado");
        Mark(checkbox("notifications.suggestions"),true);
        navigate.Invoke(window,new object[]{"Gaming Tweaks"});
        Mark(checkbox("gamebar.tips"),true);
        Mark(checkbox("mode"),true);
        Mark(checkbox("mode"),false);
        navigate.Invoke(window,new object[]{"Windows Tweaks"});
        Check(checkbox("notifications.suggestions").IsChecked==true &&
            Tree(body).OfType<Button>().Any(button=>Equals(button.Content,"Revisar 2 ajustes")&&button.IsEnabled),
            "Marcações preservadas ao trocar de aba");
        var marked=(List<Option>)read.Invoke(window,null);
        var dialog=(Window)review.Invoke(window,new object[]{marked,new List<Change>()});
        var preview=Tree((DependencyObject)dialog.Content).OfType<TextBlock>().Select(label=>label.Text).ToArray();
        Check(marked.Select(option=>option.Id).OrderBy(id=>id).SequenceEqual(new[]{"gamebar.tips","notifications.suggestions"}) &&
            marked.All(option=>preview.Contains(option.Title))&&!preview.Contains(catalog.Single(option=>option.Id=="mode").Title) &&
            Tree((DependencyObject)dialog.Content).OfType<Button>().Any(button=>Equals(button.Content,"Confirmar e aplicar")),
            "Revisão contém somente caixas atualmente marcadas");
        Check(store.Read("perfis.json",()=>new Preferences()).Current.Approved.SequenceEqual(initial)&&
            store.Read("backups.json",()=>new List<Change>()).Count==priorJournal,
            "Marcar e gerar revisão preservam perfil e diário de alterações");
        var engineField=typeof(MainWindow).GetField("engine",instance);
        var originalEngine=engineField.GetValue(window);
        var states=(Dictionary<string,string>)typeof(MainWindow).GetField("tweakStates",instance).GetValue(window);
        var notification=marked.Single(option=>option.Id=="notifications.suggestions");
        var tips=marked.Single(option=>option.Id=="gamebar.tips");
        var fake=new LocalSetting{Value="1"};
        var fakeEngine=new ChangeEngine(store,new[]{new Option{Id=notification.Id,Title=notification.Title,Target=notification.Target,Setting=fake}},"ui-confirm-test.json");
        try
        {
            var selectedIds=marked.Select(option=>option.Id).ToArray();
            fakeEngine.Apply(notification.Id,selectedIds,"Seleção manual");
            engineField.SetValue(window,new ChangeEngine(store,new[]{new Option{Id=notification.Id,Target=notification.Target,Setting=fake}},"ui-confirm-test.json"));
            states[notification.Id]=fake.Read();
            complete.Invoke(window,new object[]{new[]{notification.Id}});
            navigate.Invoke(window,new object[]{"Windows Tweaks"});
            var applied=checkbox(notification.Id);
            Check(applied.IsChecked==true&&applied.IsEnabled&&Equals(((TextBlock)applied.Content).Text,"Aplicado")&&
                ((List<Option>)read.Invoke(window,null)).Single().Id==tips.Id,
                "Aplicação com backup mantém caixa marcada e preserva apenas itens pendentes na revisão");
            Mark(applied,false);
            var restoration=(List<Change>)pendingRestore.Invoke(window,null);
            var mixed=(Window)review.Invoke(window,new object[]{(List<Option>)read.Invoke(window,null),restoration});
            Check(restoration.Single().Id==notification.Id&&fake.Value=="0"&&fake.Writes==1&&
                Tree((DependencyObject)mixed.Content).OfType<TextBlock>().Any(label=>label.Text=="Restaurar o valor anterior"),
                "Desmarcar inclui o backup na mesma revisão sem restaurar antes da confirmação");
            Mark(applied,true);
            Check(applied.IsChecked==true&&((List<Change>)pendingRestore.Invoke(window,null)).Count==0&&fake.Writes==1,
                "Marcar novamente cancela a restauração pendente");
            var clear=Tree(body).OfType<Button>().Single(button=>Equals(button.Content,"Limpar marcações"));
            clear.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Check(((List<Option>)read.Invoke(window,null)).Count==0 && checkbox(notification.Id).IsChecked==true,
                "Limpar marcações pendentes mantém os ajustes aplicados marcados");
            var reopened=(ChangeEngine)engineField.GetValue(window);
            Mark(checkbox(notification.Id),false);
            reopened.Undo(((List<Change>)pendingRestore.Invoke(window,null)).Single());
            states[notification.Id]=fake.Read();
            navigate.Invoke(window,new object[]{"Windows Tweaks"});
            Check(checkbox(notification.Id).IsChecked==false&&checkbox(notification.Id).IsEnabled,
                "Restaurar valor original desmarca a caixa aplicada");
            navigate.Invoke(window,new object[]{"Gaming Tweaks"});
            Mark(checkbox(tips.Id),true);
            states[tips.Id]=tips.Target;
            complete.Invoke(window,new object[]{new[]{tips.Id}});
            navigate.Invoke(window,new object[]{"Gaming Tweaks"});
            Check(checkbox(tips.Id).IsChecked==true&&Equals(((TextBlock)checkbox(tips.Id).Content).Text,"Configurado")&&
                ((List<Option>)read.Invoke(window,null)).Count==0,
                "Confirmação de valor já configurado mantém a marca sem criar backup fictício");
        }
        finally
        {
            engineField.SetValue(window,originalEngine);
            states.Remove(notification.Id);
            states.Remove(tips.Id);
        }
    }
}
