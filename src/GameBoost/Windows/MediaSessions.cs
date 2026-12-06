using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GameBoost
{
    // Windows 11 closes a process-state object and releases its suspension when its owner exits.
    public sealed class MediaSessions
    {
        readonly Store store;
        sealed class Paused
        {
            public SafeFileHandle State;
            public string Path;
        }
        readonly Dictionary<int,Paused> paused=new Dictionary<int,Paused>();
        public bool Active {get{return paused.Count!=0;}}
        public MediaSessions(Store storage){store=storage;}
        public static IEnumerable<string> Paths()
        {
            foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)}.Distinct())
            foreach(var relative in new[]{@"VideoLAN\VLC\vlc.exe",@"Windows Media Player\wmplayer.exe"})
                yield return Path.Combine(root,relative);
        }
        [DllImport("kernel32.dll",SetLastError=true)]static extern SafeFileHandle OpenProcess(uint access,bool inherit,int pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(SafeFileHandle p,uint flags,StringBuilder path,ref int size);
        [DllImport("ntdll.dll")]static extern int NtCreateProcessStateChange(out SafeFileHandle state,uint access,IntPtr attributes,SafeFileHandle process,ulong reserved);
        [DllImport("ntdll.dll")]static extern int NtChangeProcessState(SafeFileHandle state,SafeFileHandle process,int operation,IntPtr info,IntPtr size,ulong reserved);
        public void Reconcile(IEnumerable<string> requested)
        {
            if(Environment.OSVersion.Version.Build<22000)return;
            var paths=new HashSet<string>(Paths().Intersect(requested,StringComparer.OrdinalIgnoreCase),StringComparer.OrdinalIgnoreCase);
            foreach(int id in paused.Keys.Where(pid=>!paths.Contains(paused[pid].Path)).ToArray())Release(id);
            if(paths.Count==0)return;
            int session;using(var self=Process.GetCurrentProcess())session=self.SessionId;
            foreach(var name in paths.Select(Path.GetFileNameWithoutExtension).Distinct(StringComparer.OrdinalIgnoreCase))
            foreach(var process in Process.GetProcessesByName(name))
            using(process)
            {
                if(paused.ContainsKey(process.Id) || process.SessionId!=session)continue;
                using(var handle=OpenProcess(0x1a00,false,process.Id))
                {
                    if(handle.IsInvalid)continue;
                    int length=32768;var path=new StringBuilder(length);
                    if(!QueryFullProcessImageName(handle,0,path,ref length)||!paths.Contains(path.ToString()))continue;
                    SafeFileHandle state;
                    const uint changeState=0x0001;
                    int code=NtCreateProcessStateChange(out state,changeState,IntPtr.Zero,handle,0);
                    if(code<0){if(state!=null)state.Dispose();throw new InvalidOperationException("O Windows recusou a pausa de "+name+".");}
                    try
                    {
                        store.Log("Pausa autorizada • "+path+" • PID "+process.Id);
                        if(NtChangeProcessState(state,handle,0,IntPtr.Zero,IntPtr.Zero,0)<0)throw new InvalidOperationException("Não foi possível pausar "+name+".");
                        paused.Add(process.Id,new Paused{State=state,Path=path.ToString()});state=null;
                    }finally{if(state!=null)state.Dispose();}
                }
            }
        }
        void Release(int id)
        {
            paused[id].State.Dispose();paused.Remove(id);store.Log("Pausa liberada • PID "+id);
        }
        public void Restore(){foreach(int pid in paused.Keys.ToArray())Release(pid);}
    }
}
