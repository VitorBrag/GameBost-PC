using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace GameBoost
{
    public sealed class SchedulingBackup
    {
        public int Pid {get;set;}
        public long Birth {get;set;}
        public string Path {get;set;}
        public string OriginalPriority {get;set;}
        public string TargetPriority {get;set;}
        public long OriginalAffinity {get;set;}
        public long TargetAffinity {get;set;}
    }
    public sealed class GameScheduling
    {
        const string Journal="booster-processos.json";
        readonly Store store;
        readonly List<SchedulingBackup> changes;
        bool recovery;
        [DllImport("kernel32.dll")] static extern ushort GetActiveProcessorGroupCount();
        public bool Pending {get{return changes.Count>0;}}
        public GameScheduling(Store store)
        {this.store=store;changes=store.Read(Journal,()=>new List<SchedulingBackup>());recovery=changes.Count>0;}
        public static bool Eligible(string path)
        {
            if(!Trust.Local(path))return false;
            var name=System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if(new[]{"steam","steamwebhelper","discord","obs","gameboost","vgc","vgtray","easyanticheat","battleye","beservice","epicgameslauncher","msmpeng","goggalaxy","riotclient","eadesktop","ubisoftconnect",
                     "nvcontainer","nvdisplay.container","rtkauduservice","amd3dvcache","atieclxx","atiesrxx","battle.net","faceit","xigncode","mhyprot","equ8"}
                .Any(p=>name.StartsWith(p,StringComparison.Ordinal)))return false;
            string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\')+"\\";
            return !path.StartsWith(windows,StringComparison.OrdinalIgnoreCase) && !Trust.Temporary(path);
        }
        public static long ParseMask(string mask)
        {
            if(string.IsNullOrWhiteSpace(mask))return 0;
            string text=mask.Trim();if(text.StartsWith("0x",StringComparison.OrdinalIgnoreCase))text=text.Substring(2);
            ulong value;
            if(!ulong.TryParse(text,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out value)||value==0)
                throw new InvalidOperationException("Informe uma máscara hexadecimal não nula, como FF, ou deixe o campo vazio.");
            return unchecked((long)value);
        }
        public void Begin()
        {
            if(!recovery)return;
            Restore();recovery=false;
        }
        bool Identity(Process process,SchedulingBackup c)
        {
            return !process.HasExited && process.StartTime.ToUniversalTime().Ticks==c.Birth &&
                Booster.Matches(process.MainModule.FileName,c.Path);
        }
        public static bool IsBackgroundCandidate(string path)
        {
            return MediaSessions.Paths().Contains(path,StringComparer.OrdinalIgnoreCase);
        }
        public void Reconcile(Dictionary<int,GameRule> active,HashSet<int> lower)
        {
            foreach(var item in changes.Where(c=>!active.ContainsKey(c.Pid)).ToArray())Undo(item);
            foreach(var pair in active)
            {
                var rule=pair.Value;
                bool background=lower.Contains(pair.Key);
                if(changes.Any(c=>c.Pid==pair.Key) || (background?!IsBackgroundCandidate(rule.Path):!Eligible(rule.Path)))continue;
                using(var process=Process.GetProcessById(pair.Key))
                {
                    if(!Booster.Matches(process.MainModule.FileName,rule.Path))continue;
                    var previous=process.PriorityClass;
                    if(previous==ProcessPriorityClass.RealTime || (background&&previous!=ProcessPriorityClass.Normal))continue;
                    long original=rule.AffinityMask==0?0:process.ProcessorAffinity.ToInt64();
                    if(rule.AffinityMask!=0 && (GetActiveProcessorGroupCount()!=1 || (rule.AffinityMask&original)!=rule.AffinityMask))
                        throw new InvalidOperationException("Afinidade fora do conjunto disponível para "+process.ProcessName+".");
                    var desired=background?ProcessPriorityClass.BelowNormal:rule.AboveNormal?ProcessPriorityClass.AboveNormal:previous;
                    if(previous==desired && (rule.AffinityMask==0||original==rule.AffinityMask))continue;
                    var item=new SchedulingBackup{Pid=process.Id,Birth=process.StartTime.ToUniversalTime().Ticks,Path=rule.Path,
                        OriginalPriority=previous.ToString(),TargetPriority=desired.ToString(),OriginalAffinity=original,TargetAffinity=rule.AffinityMask};
                    changes.Add(item);
                    try{store.Save(Journal,changes);}catch{changes.Remove(item);throw;}
                    try
                    {
                        if(desired!=previous && process.PriorityClass==previous)process.PriorityClass=desired;
                        if(rule.AffinityMask!=0 && process.ProcessorAffinity.ToInt64()==original)process.ProcessorAffinity=new IntPtr(rule.AffinityMask);
                        process.Refresh();
                        if(process.PriorityClass!=desired || (rule.AffinityMask!=0 && process.ProcessorAffinity.ToInt64()!=rule.AffinityMask))
                            throw new InvalidOperationException("O Windows não confirmou a configuração do jogo.");
                        store.Log("Agendamento do jogo • "+rule.Path+" PID "+process.Id);
                    }
                    catch{Undo(item);throw;}
                }
            }
        }
        void Undo(SchedulingBackup item)
        {
            Process process;
            try{process=Process.GetProcessById(item.Pid);}catch(ArgumentException){process=null;}
            if(process!=null)
            using(process)
            {
                if(Identity(process,item))
                {
                    if((item.TargetPriority=="AboveNormal" || (item.TargetPriority=="BelowNormal"&&IsBackgroundCandidate(item.Path)&&item.OriginalPriority=="Normal")) && item.TargetPriority!=item.OriginalPriority &&
                        process.PriorityClass.ToString()==item.TargetPriority)
                    {
                        ProcessPriorityClass original;
                        if(Enum.TryParse(item.OriginalPriority,out original) && original!=ProcessPriorityClass.RealTime)
                        {
                            process.PriorityClass=original;process.Refresh();
                            if(process.PriorityClass!=original)throw new InvalidOperationException("Restauração de prioridade não confirmada.");
                        }
                    }
                    if(item.TargetAffinity!=0 && process.ProcessorAffinity.ToInt64()==item.TargetAffinity && item.OriginalAffinity!=0)
                    {
                        process.ProcessorAffinity=new IntPtr(item.OriginalAffinity);process.Refresh();
                        if(process.ProcessorAffinity.ToInt64()!=item.OriginalAffinity)throw new InvalidOperationException("Restauração de afinidade não confirmada.");
                    }
                }
            }
            changes.Remove(item);
            try{store.Save(Journal,changes);}catch{changes.Add(item);throw;}
            store.Log("Agendamento conciliado • "+item.Path+" PID "+item.Pid);
        }
        public void Restore(){foreach(var item in changes.ToArray())Undo(item);}
    }
}
