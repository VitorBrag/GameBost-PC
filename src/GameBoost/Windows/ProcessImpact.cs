using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GameBoost
{
    internal static class BrowserReview
    {
        static readonly string[] Roots={Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)};
        static readonly string[] Installs={@"Google\Chrome\Application\chrome.exe",@"Microsoft\Edge\Application\msedge.exe",
            @"BraveSoftware\Brave-Browser\Application\brave.exe",@"Mozilla Firefox\firefox.exe",@"Vivaldi\Application\vivaldi.exe",
            @"Programs\Opera\opera.exe",@"Programs\Opera GX\opera.exe"};
        static readonly HashSet<string> BrowserPaths=new HashSet<string>(Roots.Where(root=>!string.IsNullOrEmpty(root))
            .SelectMany(root=>Installs.Select(install=>Path.Combine(root,install))),StringComparer.OrdinalIgnoreCase);

        public static bool IsBrowser(string path)
        {
            if(string.IsNullOrWhiteSpace(path))return false;
            return BrowserPaths.Contains(path);
        }

        public static bool IsInstalled(string executable)
        {
            return BrowserPaths.Any(path=>string.Equals(Path.GetFileName(path),executable,StringComparison.OrdinalIgnoreCase)&&File.Exists(path));
        }

        public static string Advice(ProcessRow row)
        {
            if(ProcessExplanation.Finding(row)!=null)return "Origem para revisar • fechamento bloqueado";
            if(row.Path==null)return "Executável inacessível";
            if(string.Equals(Path.GetFileName(row.Path),"msedgewebview2.exe",StringComparison.OrdinalIgnoreCase))
                return "WebView2 compartilhado • preservado";
            if(IsBrowser(row.Path))
                return row.CanAskToClose?"Navegador • pode pedir fechamento":"Navegador • revisar atividade em segundo plano";
            if(ProcessExplanation.CanOfferClose(row.Path))
                return row.CanAskToClose?"Opcional • pode pedir fechamento":"Opcional • fechar pelo próprio aplicativo";
            if(row.Category=="Aplicativo do usuário")return "Revisar no aplicativo";
            return row.Category??"Revisão manual";
        }
    }

    public sealed class ImpactSample
    {
        public DateTime Time {get;set;}
        public List<ProcessRow> Processes {get;set;}
    }

    public sealed class AppImpact
    {
        public string Name {get;set;}
        public string Key {get;set;}
        public string Advice {get;set;}
        public bool Browser {get;set;}
        public int Now {get;set;}
        public int PeakCount {get;set;}
        public double? PeakCpu {get;set;}
        public double? PeakRam {get;set;}
        public double? PeakIo {get;set;}
        public int? PeakTcp {get;set;}
        public double? DiskMiB {get;set;}
        public double? NetworkMiB {get;set;}
        public DateTime? CpuTime {get;set;}
        public DateTime? RamTime {get;set;}
        public DateTime? IoTime {get;set;}
        public DateTime? DiskTime {get;set;}
        public DateTime? NetworkTime {get;set;}
        public List<ProcessRow> Current {get;set;}
    }

    public sealed class ImpactSession
    {
        public int FirstCount {get;private set;}
        public int LastCount {get;private set;}
        public int PeakCount {get;private set;}
        public int Samples {get;private set;}
        public bool LimitedVisibility {get;private set;}
        public string TraceStatus {get;private set;}
        public List<ProcessRow> Current {get;private set;}
        public List<AppImpact> Apps {get;private set;}

        public static async Task<ImpactSession> Capture(int seconds,bool trace,CancellationToken cancellation)
        {
            var processes=new ProcessService();
            var samples=new List<ImpactSample>();
            var watch=Stopwatch.StartNew();
            using(var traffic=trace?ImpactTrace.TryStart():null)
            {
                do
                {
                    cancellation.ThrowIfCancellationRequested();
                    samples.Add(new ImpactSample{Time=DateTime.Now,Processes=processes.Read(null,true,true).Where(row=>row.Pid>0).ToList()});
                    if(watch.Elapsed.TotalSeconds>=seconds)break;
                    await Task.Delay(1500,cancellation).ConfigureAwait(false);
                }while(true);
                if(traffic!=null)traffic.Stop();
                return Build(samples,traffic);
            }
        }

        public static ImpactSession Build(IList<ImpactSample> samples)
        {
            return Build(samples,null);
        }

        static ImpactSession Build(IList<ImpactSample> samples,ImpactTrace traffic)
        {
            if(samples.Count==0)throw new ArgumentException("A coleta não retornou amostras.");
            var byPath=new Dictionary<string,AppImpact>(StringComparer.OrdinalIgnoreCase);
            var first=samples[0];var last=samples[samples.Count-1];
            var session=new ImpactSession{FirstCount=first.Processes.Count,LastCount=last.Processes.Count,Current=last.Processes,
                PeakCount=samples.Max(sample=>sample.Processes.Count),Samples=samples.Count,
                LimitedVisibility=!last.Processes.Any(row=>row.Pid==4)};
            foreach(var sample in samples)
            foreach(var group in sample.Processes.GroupBy(ProcessGroup.Of,StringComparer.OrdinalIgnoreCase))
            {
                AppImpact impact;
                if(!byPath.TryGetValue(group.Key,out impact))
                {
                    var row=group.First();
                    impact=new AppImpact{Name=row.Name,Key=group.Key,Browser=BrowserReview.IsBrowser(row.Path),Current=new List<ProcessRow>()};
                    byPath.Add(group.Key,impact);
                }
                var members=group.ToList();
                impact.PeakCount=Math.Max(impact.PeakCount,members.Count);
                var cpu=Total(members.Select(row=>row.Cpu));var ram=Total(members.Select(row=>row.Ram));var io=Total(members.Select(row=>row.IoMiB));
                if(cpu.HasValue&&(!impact.PeakCpu.HasValue||cpu>impact.PeakCpu)){impact.PeakCpu=cpu;impact.CpuTime=sample.Time;}
                if(ram.HasValue&&(!impact.PeakRam.HasValue||ram>impact.PeakRam)){impact.PeakRam=ram;impact.RamTime=sample.Time;}
                if(io.HasValue&&(!impact.PeakIo.HasValue||io>impact.PeakIo)){impact.PeakIo=io;impact.IoTime=sample.Time;}
                if(members.Any(row=>row.Tcp.HasValue))impact.PeakTcp=Math.Max(impact.PeakTcp??0,members.Sum(row=>row.Tcp??0));
                if(sample!=last)continue;
                impact.Current=members;impact.Now=members.Count;
                impact.Advice=BrowserReview.Advice(members.FirstOrDefault(row=>row.CanAskToClose)??members[0]);
            }
            foreach(var impact in byPath.Values.Where(app=>app.Now==0))impact.Advice="Já finalizado";
            if(traffic!=null)
            {
                traffic.Annotate(samples,byPath);
                session.TraceStatus=traffic.Status;
            }
            session.Apps=byPath.Values.OrderByDescending(app=>app.Now).ThenByDescending(app=>app.PeakRam).ToList();
            return session;
        }

        static double? Total(IEnumerable<double?> metrics)
        {
            var values=metrics.Where(value=>value.HasValue).ToList();
            return values.Count==0?null:(double?)Math.Round(values.Sum(value=>value.Value),2);
        }
    }
}
