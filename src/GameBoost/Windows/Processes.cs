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
        public long Birth;
    }
    public sealed class ProcessService
    {
        readonly Dictionary<int,Tuple<long,double,long>> previous=new Dictionary<int,Tuple<long,double,long>>();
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
            if(string.IsNullOrWhiteSpace(path)) return "Protegido";
            if(IsOptional(path)) return "Opcional";
            if(Trust.Temporary(path)) return "Suspeito • revisar";
            if(path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase)) return "Essencial / sistema";
            return "Protegido";
        }
        public List<ProcessRow> Read()
        {
            var rows=new List<ProcessRow>();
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
                    row.Path=p.MainModule.FileName;
                } catch(SystemException) {}
                row.Category=Classify(row.Path);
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
            return rows;
        }
        public static bool Close(ProcessRow row)
        {
            using(var p=Process.GetProcessById(row.Pid))
            using(var self=Process.GetCurrentProcess())
            {
                var path=p.MainModule.FileName;
                if(!IsOptional(path) || !string.Equals(path,row.Path,StringComparison.OrdinalIgnoreCase)
                    || p.StartTime.ToUniversalTime().Ticks!=row.Birth || self.SessionId!=p.SessionId)
                    throw new InvalidOperationException("Processo protegido ou identidade alterada.");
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
        public Booster(Store s,Option powerOption){ store=s; Pending=s.Read("sessao.json",()=>false); Detected="Nenhum jogo detectado";
            power=new ChangeEngine(s,new[]{powerOption},"booster-energia.json");media=new MediaSessions(s);scheduling=new GameScheduling(s);
            suppressSession=PowerBackup||Pending||scheduling.Pending;}
        public static bool Matches(string left,string right){return string.Equals(left,right,StringComparison.OrdinalIgnoreCase);}
        public void Update(GameRule[] rules)
        {
            scheduling.Begin();
            var scheduled=new Dictionary<int,GameRule>();
            var games=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool active=false,highPower=false,authorizedGame=false;
            var pause=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
                    if(rule!=null || path.IndexOf(@"\steamapps\common\",StringComparison.OrdinalIgnoreCase)>=0 ||
                        path.IndexOf(@"\Epic Games\",StringComparison.OrdinalIgnoreCase)>=0)
                        games.Add(System.IO.Path.GetFileNameWithoutExtension(path));
                    if(rule!=null && rule.Enabled) active=true;
                    if(rule!=null && rule.HighPower) highPower=true;
                    if(rule!=null)
                    {
                        authorizedGame|=rule.Enabled||rule.HighPower||rule.AboveNormal||rule.AffinityMask!=0||(rule.PauseMedia!=null&&rule.PauseMedia.Count>0);
                        if(rule.PauseMedia!=null)pause.UnionWith(rule.PauseMedia);
                        if(rule.AboveNormal||rule.AffinityMask!=0)scheduled[p.Id]=rule;
                    }
                } catch(SystemException){}
            }
            Detected=games.Count==0 ? "Nenhum jogo detectado" : string.Join(", ",games);
            if(!authorizedGame)suppressSession=false;
            if(suppressSession || !authorizedGame){powerAttempted=false;Restore();return;}
            scheduling.Reconcile(scheduled);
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
            try{scheduling.Restore();}finally{try{media.Restore();}finally{try{RestoreUtility();}finally{RestorePower();}}}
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
