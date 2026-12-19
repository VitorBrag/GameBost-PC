using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;

namespace GameBoost
{
    internal static class Performance
    {
        static string Section(string title,Func<string> read)
        {try{return title+"\n"+read()+"\n\n";}catch(Exception ex){return title+"\nIndisponível • "+ex.Message+"\n\n";}}
        static string PS(string script){return Commands.ReadPS(script);}
        static string Win(string file,string args){return Commands.Run(Path.Combine(Commands.SystemDir,file),args,25000);}
        public static string Cpu(Hardware hw)
        {
            return hw.Cpu+"   ·   "+hw.Windows+"\n\n"+
                Section("Topologia e núcleos híbridos",()=>CpuTopology.Report(hw.Vendor))+
                Section("Planos do Windows",()=>Win("powercfg.exe","/list")+
                    "\nEquilibrado adapta a política à carga. Alto desempenho favorece resposta. Desempenho Máximo depende da edição e do plano instalado.")+
                Section("Core Parking • mínimo e máximo em CA/CC",()=>Win("powercfg.exe","/qh SCHEME_CURRENT SUB_PROCESSOR CPMINCORES")+
                    "\n"+Win("powercfg.exe","/qh SCHEME_CURRENT SUB_PROCESSOR CPMAXCORES"))+
                Section("Frequência e utilização por thread lógica",()=>PS(
                    "Get-CimInstance Win32_PerfFormattedData_Counters_ProcessorInformation | Where-Object {$_.Name -notlike '*_Total'} | Select-Object -First 256 Name,ProcessorFrequency,PercentProcessorTime,ParkingStatus | Format-Table | Out-String"))+
                Section("Chipset e componentes do processador",()=>PS(
                    "Get-CimInstance Win32_PnPSignedDriver | Where-Object {$_.DeviceClass -eq 'SYSTEM' -and $_.DeviceName -match 'Chipset|AMD|Intel|3D V-Cache|PPM'} | Select-Object -First 45 DeviceName,DriverProviderName,DriverVersion | Format-Table -AutoSize | Out-String -Width 160")+
                    (hw.Cpu.IndexOf("X3D",StringComparison.OrdinalIgnoreCase)>=0?
                    "\nEm modelos X3D de um CCD, o agendamento entre CCDs não se aplica. Confira Modo de Jogo e a versão dos componentes acima.":""))+
                Section("Limitações registradas pelo firmware",()=>PS(
                    "$e=Get-WinEvent -FilterHashtable @{LogName='System';ProviderName='Microsoft-Windows-Kernel-Processor-Power';Id=37;StartTime=(Get-Date).AddDays(-7)} -MaxEvents 8 -ErrorAction SilentlyContinue; if($e){$e | Format-Table TimeCreated,Id,Message -Wrap | Out-String -Width 145}else{'Nenhum evento 37 encontrado ou log inacessível.'}")+
                    "\nO evento 37 indica limitação pelo firmware. Temperatura e energia são causas possíveis.")+
                Section("Processos com maior CPU",()=>HotProcesses(true));
        }
        static string HotProcesses(bool cpu)
        {
            var process=new ProcessService();process.Read();Thread.Sleep(1200);
            return string.Join("\n",process.Read().OrderByDescending(p=>cpu?p.Cpu:p.Ram).Take(12)
                .Select(p=>p.Name+" ["+p.Pid+"]   "+Numeric(cpu?p.Cpu:p.Ram)+(cpu?"% da CPU":" MB residentes")+"   ·   "+p.Category));
        }
        public static string Numeric(double? number){return number.HasValue?number.Value.ToString("0.0"):"—";}
        public static string Overview(Hardware hw)
        {
            using(var telemetry=new Telemetry())
            {
                var s=telemetry.Read();
                var results=new List<string>{hw.Cpu,hw.Gpu,hw.Windows,"Processos ativos   "+s.Processes};
                if(s.TotalGB>0)
                {
                    double free=s.TotalGB-s.UsedGB;
                    results.Add((free/s.TotalGB<0.10?"Requer atenção":"Adequado")+" • RAM disponível "+Numeric(free)+" GiB de "+Numeric(s.TotalGB)+
                        ". Critério desta leitura: menos de 10% livres indica pressão a investigar.");
                }
                else results.Add("Informação indisponível • RAM física.");
                if(s.CommittedGB.HasValue&&s.CommitLimitGB>0)
                    results.Add((s.CommittedGB.Value/s.CommitLimitGB.Value>=0.90?"Requer atenção":"Adequado")+" • commit "+Numeric(s.CommittedGB)+
                        " GiB / "+Numeric(s.CommitLimitGB)+" GiB. Critério: investigar a partir de 90% do limite.");
                results.Add(s.GpuCelsius.HasValue?"Temperatura GPU NVIDIA   "+Numeric(s.GpuCelsius)+" °C":"Informação indisponível • temperatura GPU NVIDIA.");
                if(hw.Cpu.IndexOf("X3D",StringComparison.OrdinalIgnoreCase)>=0)
                    results.Add("Ryzen X3D detectado. Compare o plano Equilibrado e confira o driver de chipset no diagnóstico de CPU antes de ajustar afinidade.");
                return string.Join("\n",results)+"\n\n"+
                    Section("Placa-mãe, BIOS e drivers de vídeo",()=>PS(
                        "Get-CimInstance Win32_BaseBoard | Select-Object Manufacturer,Product | Format-List | Out-String; Get-CimInstance Win32_BIOS | Select-Object SMBIOSBIOSVersion | Format-List | Out-String; Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion,CurrentRefreshRate | Format-Table | Out-String"))+
                    Section("Plano ativo",()=>Win("powercfg.exe","/getactivescheme"))+
                    Section("Discos e espaço",()=>PS("Get-Volume | Where-Object DriveLetter | Select-Object DriveLetter,HealthStatus,SizeRemaining,Size | Format-Table | Out-String"));
            }
        }
        public static string Ram()
        {
            return Section("Módulos e frequência configurada pelo firmware",()=>PS(
                "Get-CimInstance Win32_PhysicalMemory | Select-Object DeviceLocator,Manufacturer,Capacity,ConfiguredClockSpeed,SMBIOSMemoryType,InterleavePosition | Format-Table -AutoSize | Out-String -Width 150")+
                "\nSMBIOS 26 = DDR4, 34 = DDR5. Frequência sozinha não confirma EXPO/XMP nem canais ativos.")+
                Section("Memória disponível e comprometida",()=>PS(
                "Get-CimInstance Win32_PerfFormattedData_PerfOS_Memory | Select-Object AvailableMBytes,CommittedBytes,CommitLimit,PoolPagedBytes | Format-List | Out-String"))+
                Section("Memória virtual",()=>PS(
                "Get-CimInstance Win32_ComputerSystem | Select-Object AutomaticManagedPagefile | Format-List | Out-String; Get-CimInstance Win32_PageFileUsage | Select-Object Name,AllocatedBaseSize,CurrentUsage,PeakUsage | Format-Table | Out-String"))+
                Section("Processos residentes",()=>HotProcesses(false))+
                Section("Compressão de memória",()=>PS("Get-MMAgent | Select-Object MemoryCompression | Format-List | Out-String"));
        }
        public static string Storage()
        {
            return Section("TRIM",()=>Win("fsutil.exe","behavior query DisableDeleteNotify"))+
                Section("Capacidade e espaço livre por volume",()=>string.Join("\n",DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady)
                    .Select(d=>d.Name+" • "+Numeric(d.AvailableFreeSpace/1073741824d)+" GiB livres de "+Numeric(d.TotalSize/1073741824d)+" GiB")))+
                Section("Saúde e cache de gravação expostos pelo sistema",()=>PS(
                "Get-PhysicalDisk | Select-Object FriendlyName,MediaType,BusType,HealthStatus,OperationalStatus,Size,IsWriteCacheEnabled | Format-Table -Wrap | Out-String -Width 150; Get-PhysicalDisk | Get-StorageReliabilityCounter -ErrorAction SilentlyContinue | Select-Object DeviceId,Temperature,Wear,PowerOnHours,ReadErrorsTotal,WriteErrorsTotal | Format-Table | Out-String"))+
                Section("I/O por processo",()=>PS(
                "Get-CimInstance Win32_PerfFormattedData_PerfProc_Process | Where-Object {$_.IDProcess -gt 0} | Sort-Object IODataBytesPersec -Descending | Select-Object -First 12 IdProcess,Name,IOReadBytesPersec,IOWriteBytesPersec | Format-Table | Out-String")+
                "\nO contador inclui arquivos, dispositivos e outros recursos.")+
                Section("Temporários deste usuário • arquivos na raiz",()=>{
                    var files=Directory.EnumerateFiles(Path.GetTempPath()).Take(10000).ToArray();long bytes=0;
                    foreach(var path in files)try{bytes+=new FileInfo(path).Length;}catch(IOException){}catch(UnauthorizedAccessException){}
                    return files.Length+" arquivos enumerados • "+(bytes/1048576d).ToString("0.0")+" MB na raiz.";
                });
        }
        public static string Network()
        {
            return Section("Tráfego observado por adaptador",()=>AdapterTraffic())+
                Section("Adaptadores, velocidade e DNS",()=>PS(
                "Get-NetAdapter | Select-Object Name,Status,LinkSpeed,InterfaceDescription | Format-Table | Out-String; Get-DnsClientServerAddress | Where-Object {$_.ServerAddresses} | Format-Table InterfaceAlias,AddressFamily,ServerAddresses | Out-String -Width 140"))+
                Section("Economia, EEE, Interrupt Moderation e RSS",()=>PS(
                "Get-NetAdapterPowerManagement -ErrorAction SilentlyContinue | Format-List | Out-String; Get-NetAdapterAdvancedProperty -ErrorAction SilentlyContinue | Where-Object {$_.RegistryKeyword -match 'EEE|EnergyEfficient|InterruptModeration|RSS'} | Select-Object Name,DisplayName,DisplayValue,RegistryKeyword | Format-Table | Out-String -Width 150; Get-NetAdapterRss -ErrorAction SilentlyContinue | Select-Object Name,Enabled,NumberOfReceiveQueues | Format-Table | Out-String"))+
                Section("Conexões TCP por processo",()=>PS(
                "Get-NetTCPConnection -State Established | Group-Object OwningProcess | Sort-Object Count -Descending | Select-Object -First 15 | ForEach-Object {$p=Get-Process -Id ([int]$_.Name) -ErrorAction SilentlyContinue; \"$($_.Name) $($p.ProcessName) • $($_.Count) conexões\"}")+
                "\nA contagem identifica conexões. Tráfego em bytes e UDP exigem outra fonte.");
        }
        static string AdapterTraffic()
        {
            var adapters=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up &&
                n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).ToArray();
            var first=adapters.Select(n=>n.GetIPStatistics()).ToArray();
            var elapsed=Stopwatch.StartNew();Thread.Sleep(1000);
            return string.Join("\n",adapters.Select((n,i)=>{
                var last=n.GetIPStatistics();
                return n.Name+" ("+n.NetworkInterfaceType+")   ·   Recebido "+Numeric(Math.Max(0,last.BytesReceived-first[i].BytesReceived)*8/elapsed.Elapsed.TotalSeconds/1e6)+
                    " Mb/s   ·   Enviado "+Numeric(Math.Max(0,last.BytesSent-first[i].BytesSent)*8/elapsed.Elapsed.TotalSeconds/1e6)+" Mb/s";
            }));
        }
        public static string DnsLookup(string host)
        {
            host=host.Trim();
            if(Uri.CheckHostName(host)==UriHostNameType.Unknown)throw new ArgumentException("Informe apenas o nome do host, sem endereço de página.");
            var clock=Stopwatch.StartNew();
            var addresses=Dns.GetHostAddresses(host);
            return host+"   ·   Resolução em "+clock.Elapsed.TotalMilliseconds.ToString("0.0")+" ms\n"+
                string.Join(", ",addresses.Select(a=>a.ToString()))+"\nA medição inclui o cache do resolvedor local.";
        }
        public static string PingRun(string address)
        {
            IPAddress host;
            if(!IPAddress.TryParse(address.Trim(),out host))throw new InvalidOperationException("Digite um endereço IPv4 ou IPv6.");
            var reads=new List<long>();var changes=new List<double>();long? previous=null;
            using(var ping=new Ping())
            for(int i=0;i<12;i++)
            {
                var result=ping.Send(host,1200);
                if(result.Status==IPStatus.Success)
                {
                    reads.Add(result.RoundtripTime);
                    if(previous.HasValue)changes.Add(Math.Abs(result.RoundtripTime-previous.Value));
                    previous=result.RoundtripTime;
                }else previous=null;
                Thread.Sleep(250);
            }
            return host+"   ·   "+reads.Count+"/12 respostas   ·   Perda ICMP "+((12-reads.Count)/12d).ToString("P0")+
                (reads.Count==0?"":"   ·   média "+reads.Average().ToString("0.0")+" ms   ·   máx. "+reads.Max()+" ms")+
                (changes.Count==0?"":"   ·   jitter médio "+changes.Average().ToString("0.0")+" ms");
        }
        public static string Latency()
        {
            return Section("DPC, ISR e interrupções • cinco amostras do Windows",()=>PS(
                "1..5 | ForEach-Object {Get-CimInstance Win32_PerfFormattedData_Counters_ProcessorInformation | Where-Object Name -eq '_Total' | Select-Object @{n='Hora';e={Get-Date -Format HH:mm:ss}},PercentProcessorTime,PercentDPCTime,PercentInterruptTime,InterruptsPersec; Start-Sleep -Seconds 1} | Format-Table -AutoSize | Out-String -Width 150"))+
                "Os contadores mostram atividade no intervalo e podem perder picos curtos. Para atribuir picos a um driver, abra um rastreamento ETW no Windows Performance Analyzer.\n\n"+
                "Frametime mede o ritmo de apresentação. Ping mede ida e volta na rede. Latência completa de entrada requer medição própria.";
        }
        public static string Services()
        {
            return PS("Get-CimInstance Win32_Service | Where-Object {$_.Name -in @('Spooler','Fax','MapsBroker','XblAuthManager','XblGameSave','XboxGipSvc','XboxNetApiSvc','WSearch','SysMain','WMPNetworkSvc') -or $_.PathName -match 'Program Files'} | ForEach-Object {$s=Get-Service -Name $_.Name -ErrorAction SilentlyContinue; [pscustomobject]@{Nome=$_.Name;Estado=$_.State;Inicializacao=$_.StartMode;Requer=($s.ServicesDependedOn.Name -join ', ');Dependentes=($s.DependentServices.Name -join ', ');Executavel=$_.PathName}} | Format-List | Out-String");
        }
        public static string Gpu(Hardware hw)
        {
            return hw.Gpu+"\n\n"+Section("Driver e taxa de atualização publicada pelo Windows",()=>PS(
                "Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate | Format-Table | Out-String -Width 150"))+
                Section("VRAM, temperatura e clocks NVIDIA",()=>{
                    var exe=Path.Combine(Commands.SystemDir,"nvidia-smi.exe");
                    if(!File.Exists(exe))exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\NVSMI\nvidia-smi.exe");
                    if(!File.Exists(exe)||Trust.Verify(exe)!=0)return "nvidia-smi confiável não encontrado.";
                    return Commands.Run(exe,"--query-gpu=name,memory.total,memory.used,temperature.gpu,utilization.gpu,clocks.current.graphics,clocks.current.memory --format=csv",12000);
                })+
                Section("Amostra para investigar gargalo",()=>{
                    using(var monitor=new Telemetry()){monitor.Read();Thread.Sleep(1200);var m=monitor.Read();return
                        "GPU "+(m.Gpu.HasValue?m.Gpu.Value.ToString("0.0")+"%":"indisponível")+"   ·   CPU "+(m.Cpu.HasValue?m.Cpu.Value.ToString("0.0")+"%":"indisponível")+
                        (m.GpuHotspot.HasValue?"   ·   Hotspot "+Numeric(m.GpuHotspot)+" °C":"   ·   Hotspot indisponível")+
                        (m.GpuWatts.HasValue?"   ·   GPU NVIDIA "+Numeric(m.GpuWatts)+" W":"")+
                        "\n"+string.Join("\n",m.GraphicsMemory.Select(a=>a.Name+" • VRAM dedicada "+AdapterMemory.Format(a.DedicatedUsed,a.DedicatedCapacity)+
                            " • Memória compartilhada "+AdapterMemory.Format(a.SharedUsed,a.SharedLimit)))+
                        "\nGPU sustentada perto do limite com frametime alto sugere testar resolução ou qualidade menor."; }
                });
        }
    }

    public sealed class FrameResult
    {
        public string Label {get;set;}
        public int Frames {get;set;}
        public double Average {get;set;}
        public double Low1 {get;set;}
        public double Low01 {get;set;}
        public double P99 {get;set;}
        public double MeanMs {get;set;}
        public string Source {get;set;}
        public string Telemetry {get;set;}
        public string Stream {get;set;}
        public string Application {get;set;}
        public DateTime Captured {get;set;}
        public double? Minimum {get;set;}
        public double? Maximum {get;set;}
        public double? GpuBusyMs {get;set;}
        public List<double> Series {get;set;}
        public bool Stopped {get;set;}
        public bool Comparable(FrameResult other)
        {
            return other!=null && !string.IsNullOrEmpty(Application) &&
                string.Equals(Application,other.Application,StringComparison.OrdinalIgnoreCase) && Source==other.Source;
        }
        public override string ToString()
        {
            return Label+"  ·  "+Frames+" frames  ·  "+Source+"\n"+Stream+
                "\nFPS médio "+Average.ToString("0.0")+"  ·  1% low "+Low1.ToString("0.0")+"  ·  0,1% low "+Low01.ToString("0.0")+
                "\nFrametime médio "+MeanMs.ToString("0.00")+" ms  ·  P99 "+P99.ToString("0.00")+" ms"+
                (Minimum.HasValue?"\nFPS instantâneo min/máx   "+Minimum.Value.ToString("0.0")+" / "+Maximum.GetValueOrDefault().ToString("0.0"):"")+
                (GpuBusyMs.HasValue?"   ·   GPU Busy médio "+GpuBusyMs.Value.ToString("0.00")+" ms":"")+
                (Stopped?"\nCaptura encerrada manualmente.":"")+
                (string.IsNullOrEmpty(Telemetry)?"":"\n"+Telemetry);
        }
    }
    public static class FrameCapture
    {
        sealed class StreamFrames
        {
            public string Application;
            public readonly List<double> Times=new List<double>();
            public int BusyCount;
            public double BusySum;
        }
        static string[] Split(string line)
        {
            var cells=new List<string>();var cell=new StringBuilder();bool quoted=false;
            for(int i=0;i<line.Length;i++)
            {
                char c=line[i];
                if(c=='"'){if(quoted&&i+1<line.Length&&line[i+1]=='"'){cell.Append('"');i++;}else quoted=!quoted;}
                else if(c==','&&!quoted){cells.Add(cell.ToString());cell.Clear();}
                else cell.Append(c);
            }
            cells.Add(cell.ToString());return cells.ToArray();
        }
        public static FrameResult Parse(string file,string label)
        {
            using(var input=new StreamReader(file))
            {
                var header=Split(input.ReadLine()??"");
                int frame=Array.IndexOf(header,"MsBetweenPresents");
                string source="PresentMon 1.x • intervalos entre Presents";
                if(frame<0){frame=Array.IndexOf(header,"FrameTime");source="PresentMon • FrameTime";}
                if(frame<0)throw new InvalidDataException("CSV sem coluna de frametime reconhecida do PresentMon.");
                int pid=Array.IndexOf(header,"ProcessID"),swap=Array.IndexOf(header,"SwapChainAddress"),app=Array.IndexOf(header,"Application");
                int busy=Array.IndexOf(header,"GPUBusy");
                if(busy<0)busy=Array.IndexOf(header,"MsGPUBusy");
                var streams=new Dictionary<string,StreamFrames>();
                string line;int records=0;
                while((line=input.ReadLine())!=null)
                {
                    if(++records>4000000)throw new InvalidDataException("Use uma captura com até 4 milhões de amostras.");
                    var fields=Split(line);
                    if(fields.Length!=header.Length)continue;
                    double ms;
                    if(!double.TryParse(fields[frame],NumberStyles.Float,CultureInfo.InvariantCulture,out ms)||ms<=0||double.IsInfinity(ms))continue;
                    string key=(app<0?"Aplicação":fields[app])+(pid<0?"":" • PID "+fields[pid])+(swap<0?"":" • swapchain "+fields[swap]);
                    StreamFrames bucket;
                    if(!streams.TryGetValue(key,out bucket)){bucket=new StreamFrames{Application=app<0?null:fields[app]};streams.Add(key,bucket);}
                    bucket.Times.Add(ms);
                    double duration;
                    if(busy>=0&&double.TryParse(fields[busy],NumberStyles.Float,CultureInfo.InvariantCulture,out duration)&&
                        duration>=0&&!double.IsInfinity(duration))
                    {bucket.BusySum+=duration;bucket.BusyCount++;}
                }
                if(streams.Count==0)throw new InvalidDataException("Nenhuma amostra válida capturada.");
                var selected=streams.OrderByDescending(k=>k.Value.Times.Count).First();
                var timeline=selected.Value.Times;
                var ordered=timeline.OrderByDescending(m=>m).ToArray();double average=ordered.Average();
                int bucketSize=Math.Max(1,(timeline.Count+239)/240);
                var series=new List<double>();
                for(int i=0;i<timeline.Count;i+=bucketSize)
                {
                    int end=Math.Min(i+bucketSize,timeline.Count);double sum=0;
                    for(int k=i;k<end;k++)sum+=timeline[k];
                    series.Add(sum/(end-i));
                }
                return new FrameResult{Label=label,Frames=ordered.Length,Average=1000/average,MeanMs=average,Stream=selected.Key,Source=source,
                    Application=selected.Value.Application,Captured=DateTime.Now,Minimum=1000/ordered[0],Maximum=1000/ordered[ordered.Length-1],Series=series,
                    GpuBusyMs=selected.Value.BusyCount==0?(double?)null:selected.Value.BusySum/selected.Value.BusyCount,
                    Low1=1000/ordered.Take((int)Math.Ceiling(ordered.Length*0.01)).Average(),
                    Low01=1000/ordered.Take((int)Math.Ceiling(ordered.Length*0.001)).Average(),
                    P99=ordered[ordered.Length-(int)Math.Ceiling(ordered.Length*0.99)]};
            }
        }
        public static FrameResult Capture(string tool,int pid,string label,int seconds,CancellationToken cancellation,IProgress<int> progress)
        {
            if(seconds<5||seconds>180)throw new ArgumentOutOfRangeException("seconds");
            if(Path.GetFileName(tool).IndexOf("PresentMon",StringComparison.OrdinalIgnoreCase)!=0 || Trust.Verify(tool)!=0 ||
                (FileVersionInfo.GetVersionInfo(tool).CompanyName??"").IndexOf("Intel",StringComparison.OrdinalIgnoreCase)<0)
                throw new InvalidOperationException("Escolha o PresentMon CLI assinado da Intel ou importe um CSV.");
            string file=Path.Combine(Path.GetTempPath(),"GameBoost-PresentMon-"+Guid.NewGuid().ToString("N")+".csv");
            string session="GameBoost-"+Guid.NewGuid().ToString("N");
            using(var target=Process.GetProcessById(pid))
            using(var monitor=new Telemetry())
            using(var forceStop=new CancellationTokenSource())
            {
                if(target.HasExited)throw new InvalidOperationException("O jogo saiu antes da captura.");
                var samples=new List<Sample>();
                cancellation.ThrowIfCancellationRequested();
                var watch=System.Threading.Tasks.Task.Run(()=>Commands.Run(tool,"--session_name "+session+
                    " --process_id "+pid+" --timed "+seconds+" --terminate_after_timed --terminate_on_proc_exit --no_console_stats --output_file \""+file+"\"",
                    (seconds+15)*1000,forceStop.Token));
                var clock=Stopwatch.StartNew();
                bool stopped=false;
                FrameResult result;
                try
                {
                    do
                    {
                        if(cancellation.IsCancellationRequested && !stopped && !watch.IsCompleted)
                        {
                            stopped=true;
                            try{Commands.Run(tool,"--session_name "+session+" --terminate_existing_session",4000);}
                            catch(Exception){forceStop.Cancel();}
                        }
                        samples.Add(monitor.Read());
                        if(progress!=null)progress.Report((int)Math.Min(seconds,clock.Elapsed.TotalSeconds));
                        if(!watch.IsCompleted)Thread.Sleep(850);
                    }while(!watch.IsCompleted);
                    try{watch.GetAwaiter().GetResult();}
                    catch(Exception){if(!stopped)throw;}
                    if(stopped&&!File.Exists(file))throw new OperationCanceledException("Captura encerrada antes de receber frames.");
                    result=Parse(file,label);
                    result.Stopped=stopped;
                }
                finally
                {
                    forceStop.Cancel();
                    if(File.Exists(file))File.Delete(file);
                }
                Func<IEnumerable<double?>,string> mean=values=>Performance.Numeric(values.Average());
                result.Telemetry="Média do sistema • CPU "+mean(samples.Select(s=>s.Cpu))+"% • GPU "+mean(samples.Select(s=>s.Gpu))+
                    "% • RAM "+mean(samples.Select(s=>s.Ram))+"% • GPU "+mean(samples.Select(s=>s.GpuCelsius))+
                    " °C • zona ACPI "+mean(samples.Select(s=>s.Thermal))+" °C"+
                    (samples.Any(s=>s.GpuWatts.HasValue)?" • GPU NVIDIA "+mean(samples.Select(s=>s.GpuWatts))+" W":"");
                return result;
            }
        }
    }
}
