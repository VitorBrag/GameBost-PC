using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GameBoost
{
    public sealed class ProcessRow
    {
        public int Pid { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
        public string Category { get; set; }
        public string Vendor { get; set; }
        public double? Cpu { get; set; }
        public double? Ram { get; set; }
        public double? Gpu {get;set;}
        public double? IoMiB {get;set;}
        public int? Tcp {get;set;}
        public int? Threads {get;set;}
        public string Priority {get;set;}
        public string Affinity {get;set;}
        public bool CanAskToClose {get;set;}
        public long Birth;
    }
    public sealed class ProcessService
    {
        readonly Dictionary<int,Tuple<long,double,long>> previous=new Dictionary<int,Tuple<long,double,long>>();
        readonly Dictionary<int,Tuple<long,double,long>> ioHistory=new Dictionary<int,Tuple<long,double,long>>();
        readonly Dictionary<string,string> vendors=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public static readonly string CharacterMap=System.IO.Path.Combine(Environment.SystemDirectory,"charmap.exe");
        public static bool IsOptional(string path)
        {
            if(MediaSessions.Paths().Contains(path,StringComparer.OrdinalIgnoreCase))return true;
            return new[]{"charmap.exe","notepad.exe","mspaint.exe","SnippingTool.exe"}.Any(n=>
                string.Equals(path,System.IO.Path.Combine(Environment.SystemDirectory,n),StringComparison.OrdinalIgnoreCase));
        }
        public static string Classify(string path)
        {
            if(string.IsNullOrWhiteSpace(path))return "Processo desconhecido";
            var name=System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if(name=="vgc"||name=="vgtray"||name.StartsWith("easyanticheat")||name.StartsWith("beservice")||name.StartsWith("battleye"))return "Anticheat";
            if(IsOptional(path))return "Processo opcional";
            if(Trust.Temporary(path))return "Processo desconhecido";
            if(new[]{"nvcontainer","nvdisplay.container","atieclxx","atiesrxx","rtkauduservice64","amd3dvcachesvc"}.Contains(name))return "Essencial ao hardware";
            if(path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase))return "Essencial ao Windows";
            if(GameLibrary.PlatformForPath(path)!=null)return "Relacionado a jogos";
            return "Aplicativo do usuário";
        }
        public List<ProcessRow> Read(IDictionary<int,double> gpu=null,bool detailed=false,bool impactScan=false)
        {
            var rows=new List<ProcessRow>();
            var tcp=detailed?ProcessMetrics.Counts():null;
            int session=-1;
            if(detailed)using(var self=Process.GetCurrentProcess())session=self.SessionId;
            long now=Stopwatch.GetTimestamp();
            foreach(var p in Process.GetProcesses())
            using(p)
            {
                var row=new ProcessRow { Pid=p.Id, Name="Acesso restrito", Vendor="—" };
                try { row.Name=p.ProcessName; row.Ram=Math.Round(p.WorkingSet64/1048576d,1); } catch(SystemException) {}
                try
                {
                    row.Birth=p.StartTime.ToUniversalTime().Ticks;
                    double time=p.TotalProcessorTime.TotalSeconds;
                    Tuple<long,double,long> prior;
                    if(previous.TryGetValue(row.Pid,out prior) && prior.Item1==row.Birth && now>prior.Item3)
                        row.Cpu=Math.Round(Math.Max(0,Math.Min(100,100*(time-prior.Item2)*Stopwatch.Frequency/(now-prior.Item3)/Environment.ProcessorCount)),1);
                    previous[row.Pid]=Tuple.Create(row.Birth,time,now);
                } catch(SystemException) {}
                row.Path=ProcessMetrics.ImagePath(row.Pid);
                if(detailed)
                {
                    if(tcp!=null){int connections;tcp.TryGetValue(p.Id,out connections);row.Tcp=connections;}
                    double utilization;
                    if(gpu!=null&&gpu.TryGetValue(p.Id,out utilization))row.Gpu=utilization;
                    if(!impactScan)
                    {
                        try{row.Threads=p.Threads.Count;}catch(SystemException){}
                        try{row.Priority=p.PriorityClass.ToString();row.Affinity="0x"+p.ProcessorAffinity.ToInt64().ToString("X");}catch(SystemException){}
                    }
                    try
                    {
                        double? total=ProcessMetrics.TransferBytes(p.Handle);
                        Tuple<long,double,long> prior;
                        if(total.HasValue && row.Birth!=0)
                        {
                            if(ioHistory.TryGetValue(p.Id,out prior)&&prior.Item1==row.Birth&&now>prior.Item3 && total.Value>=prior.Item2)
                                row.IoMiB=Math.Round((total.Value-prior.Item2)*Stopwatch.Frequency/(now-prior.Item3)/1048576d,2);
                            ioHistory[p.Id]=Tuple.Create(row.Birth,total.Value,now);
                        }
                    }catch(SystemException){}
                }
                row.Category=ProcessExplanation.Finding(row)!=null?"Requer revisão":Classify(row.Path);
                if(detailed && row.Birth!=0 && ProcessExplanation.CanOfferClose(row.Path))
                {
                    try{row.CanAskToClose=p.SessionId==session && p.MainWindowHandle!=IntPtr.Zero;}
                    catch(SystemException){}
                }
                if(row.Path!=null && Trust.Local(row.Path))
                {
                    string vendor;
                    if(!vendors.TryGetValue(row.Path,out vendor))
                    {
                        try {vendor=FileVersionInfo.GetVersionInfo(row.Path).CompanyName;} catch(SystemException){vendor=null;}
                        vendors[row.Path]=vendor;
                    }
                    row.Vendor=vendor ?? "Não informado";
                }
                rows.Add(row);
            }
            var live=new HashSet<int>(rows.Select(r=>r.Pid));
            foreach(int pid in previous.Keys.Where(id=>!live.Contains(id)).ToArray()) previous.Remove(pid);
            foreach(int pid in ioHistory.Keys.Where(id=>!live.Contains(id)).ToArray()) ioHistory.Remove(pid);
            return rows;
        }
        public static bool Close(ProcessRow row,bool allowUserApp=false)
        {
            using(var p=Process.GetProcessById(row.Pid))
            using(var self=Process.GetCurrentProcess())
            {
                var path=ProcessMetrics.ImagePath(row.Pid);
                if(path==null || row.Birth==0)throw new InvalidOperationException("Identidade do processo indisponível.");
                if(!string.Equals(path,row.Path,StringComparison.OrdinalIgnoreCase)
                    || p.StartTime.ToUniversalTime().Ticks!=row.Birth || self.SessionId!=p.SessionId)
                    throw new InvalidOperationException("Processo protegido ou identidade alterada.");
                if(!IsOptional(path) && !(allowUserApp && ProcessExplanation.IsUserApp(path) && Trust.Verify(path)==0))
                    throw new InvalidOperationException("O fechamento pelo GameBoost está indisponível para este executável.");
                if(!p.CloseMainWindow()) throw new InvalidOperationException("O processo não aceitou o pedido de fechamento.");
                return p.WaitForExit(1500);
            }
        }
    }
    public sealed class Booster
    {
        readonly Store store;
        public bool Pending {get;private set;}
        readonly ChangeEngine power;
        readonly MediaSessions media;
        readonly GameScheduling scheduling;
        readonly SessionTweaks sessionTweaks;
        public bool HasGame {get;private set;}
        public bool SessionPending {get{return sessionTweaks.Pending;}}
        public bool OwnsTweak(string id){return sessionTweaks.Owns(id);}
        public bool SchedulingPending {get{return scheduling.Pending;}}
        public bool MediaActive {get{return media.Active;}}
        bool suppressSession;
        public bool PowerBackup {get{lock(power)return power.Journal.Any(c=>c.Status!="Restaurado");}}
        bool powerAttempted;
        delegate bool WindowVisitor(IntPtr hwnd,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor,IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
        public string Detected { get; private set; }
        public Booster(Store s,IEnumerable<Option> catalog){ store=s; Pending=s.Read("sessao.json",()=>false); Detected="Nenhum jogo detectado";
            var powerOption=catalog.Single(o=>o.Id=="power");
            power=new ChangeEngine(s,new[]{powerOption},"booster-energia.json");media=new MediaSessions(s);scheduling=new GameScheduling(s);
            sessionTweaks=new SessionTweaks(s,catalog);
            suppressSession=PowerBackup||Pending||scheduling.Pending||sessionTweaks.Pending;}
        public static bool Matches(string left,string right){return string.Equals(left,right,StringComparison.OrdinalIgnoreCase);}
        public void Update(GameRule[] rules,string[] permanent)
        {
            scheduling.Begin();
            var scheduled=new Dictionary<int,GameRule>();
            var games=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool active=false,highPower=false,authorizedGame=false,lowerMedia=false;
            var pause=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var profiles=new HashSet<string>(StringComparer.Ordinal);
            int session;using(var self=Process.GetCurrentProcess())session=self.SessionId;
            var visible=new HashSet<int>();
            EnumWindows(delegate(IntPtr window,IntPtr data){int pid;if(IsWindowVisible(window)){GetWindowThreadProcessId(window,out pid);visible.Add(pid);}return true;},IntPtr.Zero);
            foreach(var p in Process.GetProcesses())
            using(p)
            {
                try
                {
                    if(p.SessionId!=session) continue;
                    string name=p.ProcessName;
                    bool registered=rules.Any(g=>Matches(System.IO.Path.GetFileNameWithoutExtension(g.Path),name));
                    if(!registered && !visible.Contains(p.Id)) continue;
                    string path=p.MainModule.FileName;
                    var rule=rules.FirstOrDefault(g=>Matches(g.Path,path));
                    if(rule!=null || (GameLibrary.PlatformForPath(path)!=null && GameScheduling.Eligible(path)))
                        games.Add(System.IO.Path.GetFileNameWithoutExtension(path));
                    if(rule!=null && rule.Enabled) active=true;
                    if(rule!=null && rule.HighPower) highPower=true;
                    if(rule!=null)
                    {
                        if(GameSessionProfiles.Options(rule.SessionProfile).Length>0)profiles.Add(rule.SessionProfile);
                        lowerMedia|=rule.LowerOptionalPriority;
                        authorizedGame|=rule.Enabled||rule.HighPower||rule.AboveNormal||rule.AffinityMask!=0||(rule.PauseMedia!=null&&rule.PauseMedia.Count>0)||profiles.Count>0||lowerMedia;
                        if(rule.PauseMedia!=null)pause.UnionWith(rule.PauseMedia);
                        if(rule.AboveNormal||rule.AffinityMask!=0)scheduled[p.Id]=rule;
                    }
                } catch(SystemException){}
            }
            Detected=games.Count==0 ? "Nenhum jogo detectado" : string.Join(", ",games);
            HasGame=games.Count>0;
            if(!authorizedGame)suppressSession=false;
            if(suppressSession || !authorizedGame){powerAttempted=false;Restore();return;}
            sessionTweaks.Reconcile(profiles,permanent);
            var lower=new HashSet<int>();
            if(lowerMedia)
                foreach(string name in MediaSessions.Paths().Select(System.IO.Path.GetFileNameWithoutExtension).Distinct(StringComparer.OrdinalIgnoreCase))
                foreach(var process in Process.GetProcessesByName(name))
                using(process)
                try
                {
                    if(process.SessionId!=session||scheduled.ContainsKey(process.Id))continue;
                    string path=process.MainModule.FileName;
                    if(!GameScheduling.IsBackgroundCandidate(path)||pause.Contains(path)||rules.Any(g=>Matches(g.Path,path)))continue;
                    scheduled.Add(process.Id,new GameRule{Path=path});lower.Add(process.Id);
                }
                catch(SystemException){}
            scheduling.Reconcile(scheduled,lower);
            if(!active)RestoreUtility();
            pause.ExceptWith(rules.Select(g=>g.Path));
            media.Reconcile(pause);
            if(highPower && !powerAttempted)
            {
                powerAttempted=true;
                lock(power)if(!PowerBackup)power.Apply("power",new[]{"power"});
            }
            if(!highPower){powerAttempted=false;RestorePower();}
            if(!active)return;
            if(Pending) return;
            var targets=Process.GetProcessesByName("charmap");
            try
            {
                // Only a single stateless utility with a known system path is eligible.
                if(targets.Length!=1) return;
                var target=targets[0];
                if(!Matches(target.MainModule.FileName,ProcessService.CharacterMap)) return;
                var row=new ProcessRow {Pid=target.Id, Birth=target.StartTime.ToUniversalTime().Ticks,Path=ProcessService.CharacterMap};
                store.Save("sessao.json",true);Pending=true;
                store.Log("Booster • pedido de fechamento do Mapa de Caracteres");
                if(!ProcessService.Close(row)) store.Log("Booster • fechamento pendente");
            }finally{foreach(var p in targets)p.Dispose();}
        }
        public void Restore()
        {
            try{sessionTweaks.Restore();}finally{
                try{scheduling.Restore();}finally{try{media.Restore();}finally{try{RestoreUtility();}finally{RestorePower();}}}
            }
        }
        public void RestoreUntilExit(){suppressSession=true;Restore();}
        public void RestoreScheduling(){scheduling.Restore();}
        public void RestorePower()
        {
            lock(power)foreach(var c in power.Journal.Where(c=>c.Status!="Restaurado").Reverse())power.Undo(c);
        }
        void RestoreUtility()
        {
            if(!Pending) return;
            var running=Process.GetProcessesByName("charmap");
            bool present;
            using(var self=Process.GetCurrentProcess())
            try{present=running.Any(p=>p.SessionId==self.SessionId && Matches(p.MainModule.FileName,ProcessService.CharacterMap));}
            finally{foreach(var p in running)p.Dispose();}
            if(!present) using(var restarted=Process.Start(new ProcessStartInfo(ProcessService.CharacterMap){UseShellExecute=false})){}
            store.Save("sessao.json",false);Pending=false;
            store.Log("Booster • Mapa de Caracteres restaurado");
        }
    }
}
