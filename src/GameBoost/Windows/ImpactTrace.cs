using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace GameBoost
{
    internal sealed class ImpactTrace : IDisposable
    {
        static readonly Guid Disk=new Guid("3d6fa8d4-fe05-11d0-9dda-00c04fd7ba7c");
        static readonly Guid Threads=new Guid("3d6fa8d1-fe05-11d0-9dda-00c04fd7ba7c");
        static readonly Guid Tcp=new Guid("9a280ac0-c8e0-11d1-84e2-00c04fb998a2");
        static readonly Guid Udp=new Guid("bf3a50c5-a9c9-4988-a005-2df0b7c80f80");
        const uint RealTime=0x100, SystemLogger=0x02000000, StopSession=1;
        const uint TraceThread=2, TraceDisk=0x100, TraceNetwork=0x10000;
        const uint RealTimeRecords=0x10000100;
        const int BufferLimit=160000;
        readonly Dictionary<int,int> threadOwners=new Dictionary<int,int>();
        readonly Dictionary<long,Bytes> buckets=new Dictionary<long,Bytes>();
        readonly long startFileTime=DateTime.UtcNow.ToFileTimeUtc();
        readonly string name="GameBoost-Impact-"+Guid.NewGuid().ToString("N");
        readonly EventCallback callback;
        ulong session,consumer=ulong.MaxValue;
        IntPtr logName;
        Task<uint> reader;
        bool incomplete,usable;
        public string Status {get;private set;}

        sealed class Bytes {public long Disk,Network;}
        sealed class Totals
        {
            public readonly Dictionary<int,Bytes> Seconds=new Dictionary<int,Bytes>();
            public long Disk,Network;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Wnode
        {
            public uint Size,Provider;
            public long HistoricalContext,Timestamp;
            public Guid Guid;
            public uint ClientContext,Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct TraceProperties
        {
            public Wnode Wnode;
            public uint BufferSize,MinimumBuffers,MaximumBuffers,MaximumFileSize,Mode,FlushTimer,EnableFlags;
            public int AgeLimit;
            public uint Buffers,FreeBuffers,Lost,BuffersWritten,LogBuffersLost,RealTimeBuffersLost;
            public IntPtr LoggerThread;
            public uint FileOffset,NameOffset;
        }

        // EVENT_TRACE_LOGFILEW and EVENT_RECORD offsets from the Windows SDK, x64.
        [StructLayout(LayoutKind.Explicit,Size=448)]
        struct TraceLog
        {
            [FieldOffset(8)] public IntPtr LoggerName;
            [FieldOffset(28)] public uint Mode;
            [FieldOffset(424)] public IntPtr Callback;
        }

        [StructLayout(LayoutKind.Explicit,Size=112)]
        struct TraceRecord
        {
            [FieldOffset(4)] public ushort Flags;
            [FieldOffset(16)] public long FileTime;
            [FieldOffset(24)] public Guid Provider;
            [FieldOffset(42)] public byte Version;
            [FieldOffset(45)] public byte Opcode;
            [FieldOffset(86)] public ushort Length;
            [FieldOffset(96)] public IntPtr Data;
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate void EventCallback(ref TraceRecord record);
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern uint StartTraceW(out ulong handle,string name,IntPtr properties);
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern uint ControlTraceW(ulong handle,string name,IntPtr properties,uint control);
        [DllImport("advapi32.dll",ExactSpelling=true,SetLastError=true)]
        static extern ulong OpenTraceW(ref TraceLog log);
        [DllImport("advapi32.dll")]
        static extern uint ProcessTrace([In] ulong[] handles,uint count,IntPtr start,IntPtr end);
        [DllImport("advapi32.dll")]
        static extern uint CloseTrace(ulong handle);

        ImpactTrace(){callback=ReadEvent;}

        static IntPtr Properties()
        {
            int offset=Marshal.SizeOf(typeof(TraceProperties)), size=offset+1024;
            var memory=Marshal.AllocHGlobal(size);
            Marshal.Copy(new byte[size],0,memory,size);
            var properties=new TraceProperties{
                Wnode=new Wnode{Size=(uint)size,ClientContext=1,Flags=0x00020000},
                BufferSize=64,MinimumBuffers=16,MaximumBuffers=64,Mode=RealTime|SystemLogger,FlushTimer=1,
                EnableFlags=TraceThread|TraceDisk|TraceNetwork,NameOffset=(uint)offset};
            Marshal.StructureToPtr(properties,memory,false);
            return memory;
        }

        public static ImpactTrace TryStart()
        {
            var trace=new ImpactTrace();
            if(IntPtr.Size!=8){trace.Status="Captura ETW disponível no Windows x64.";return trace;}
            var properties=Properties();
            try
            {
                uint result=StartTraceW(out trace.session,trace.name,properties);
                if(result!=0)
                {
                    trace.session=0;
                    trace.Status=result==5?"Disco e rede por aplicativo indisponíveis nesta conta (ETW sem permissão).":
                        "Captura ETW indisponível (código "+result+").";
                    return trace;
                }
                trace.logName=Marshal.StringToHGlobalUni(trace.name);
                var log=new TraceLog{LoggerName=trace.logName,Mode=RealTimeRecords,Callback=Marshal.GetFunctionPointerForDelegate(trace.callback)};
                trace.consumer=OpenTraceW(ref log);
                if(trace.consumer==ulong.MaxValue)
                {
                    trace.Status="Não foi possível ler a sessão ETW (código "+Marshal.GetLastWin32Error()+").";
                    trace.Stop();return trace;
                }
                ulong handle=trace.consumer;
                trace.reader=Task.Run(()=>{
                    uint code=ProcessTrace(new[]{handle},1,IntPtr.Zero,IntPtr.Zero);
                    GC.KeepAlive(trace.callback);
                    return code;
                });
                return trace;
            }
            finally{Marshal.FreeHGlobal(properties);}
        }

        void ReadEvent(ref TraceRecord record)
        {
            if(record.Data==IntPtr.Zero||record.Length<8||record.Version==0)return;
            if(record.Provider==Threads)
            {
                int pid=Marshal.ReadInt32(record.Data),thread=Marshal.ReadInt32(record.Data,4);
                if((record.Opcode==1||record.Opcode==3)&&threadOwners.Count<BufferLimit)threadOwners[thread]=pid;
                else if(record.Opcode==2)threadOwners.Remove(thread);
                return;
            }
            int owner;
            uint size;
            bool disk=record.Provider==Disk;
            if(disk)
            {
                int pointerSize=(record.Flags&0x20)!=0?4:8;
                int threadOffset=32+2*pointerSize;
                if((record.Opcode!=10&&record.Opcode!=11)||record.Version<2||record.Length<threadOffset+4)return;
                if(!threadOwners.TryGetValue(Marshal.ReadInt32(record.Data,threadOffset),out owner))return;
                size=unchecked((uint)Marshal.ReadInt32(record.Data,8));
            }
            else
            {
                if((record.Provider!=Tcp&&record.Provider!=Udp)||
                    (record.Opcode!=10&&record.Opcode!=11&&record.Opcode!=26&&record.Opcode!=27))return;
                owner=Marshal.ReadInt32(record.Data);
                size=unchecked((uint)Marshal.ReadInt32(record.Data,4));
            }
            if(owner<=0 || size==0 || size>1024u*1024u*1024u)return;
            if(record.FileTime<startFileTime)return;
            long seconds=(record.FileTime-startFileTime)/TimeSpan.TicksPerSecond;
            if(seconds<0||seconds>90)return;
            long key=(seconds<<32)|(uint)owner;
            Bytes entry;
            if(!buckets.TryGetValue(key,out entry))
            {
                if(buckets.Count>=BufferLimit){incomplete=true;return;}
                entry=new Bytes();buckets.Add(key,entry);
            }
            if(disk)entry.Disk+=size;
            else entry.Network+=size;
        }

        public void Stop()
        {
            if(session==0)return;
            var properties=Properties();
            bool stopped;
            try
            {
                uint result=ControlTraceW(session,name,properties,StopSession);
                stopped=result==0;
                if(stopped)
                {
                    session=0;
                    var statistics=(TraceProperties)Marshal.PtrToStructure(properties,typeof(TraceProperties));
                    incomplete|=statistics.Lost!=0||statistics.RealTimeBuffersLost!=0;
                }
                else Status="A sessão ETW não confirmou o encerramento (código "+result+").";
            }
            finally{Marshal.FreeHGlobal(properties);}
            if(reader==null){ReleaseLogName();return;}
            bool drained=stopped && reader.Wait(3000);
            if(consumer!=ulong.MaxValue){CloseTrace(consumer);consumer=ulong.MaxValue;}
            if(reader.IsCompleted)ReleaseLogName();
            else reader.ContinueWith(done=>ReleaseLogName(),TaskScheduler.Default);
            usable=drained&&reader.Result==0;
            if(stopped)Status=usable?(incomplete?
                "ETW parcial. O Windows ou a coleta descartou parte dos eventos.":"ETW concluído. Totais de disco físico e tráfego TCP/UDP atribuídos aos processos observados."):
                "Disco e rede indisponíveis. A leitura ETW não terminou corretamente.";
        }

        public void Annotate(IList<ImpactSample> samples,IDictionary<string,AppImpact> apps)
        {
            if(!usable)return;
            var started=DateTime.FromFileTimeUtc(startFileTime);
            var byPid=samples.SelectMany(sample=>sample.Processes).Where(row=>row.Birth!=0)
                .GroupBy(row=>row.Pid).ToDictionary(group=>group.Key,group=>group.GroupBy(row=>row.Birth).Select(life=>life.First()).ToArray());
            var totals=new Dictionary<string,Totals>(StringComparer.OrdinalIgnoreCase);
            foreach(var pair in buckets)
            {
                var second=(int)(pair.Key>>32);
                var end=started.AddSeconds(second+1).Ticks;
                ProcessRow[] lives;
                if(!byPid.TryGetValue((int)(uint)pair.Key,out lives))continue;
                // Leave a reused or unobserved PID unattributed.
                if(lives.Length!=1||lives[0].Birth>end)continue;
                var key=ProcessGroup.Of(lives[0]);
                Totals aggregate;
                if(!totals.TryGetValue(key,out aggregate)){aggregate=new Totals();totals.Add(key,aggregate);}
                aggregate.Disk+=pair.Value.Disk;aggregate.Network+=pair.Value.Network;
                Bytes instant;
                if(!aggregate.Seconds.TryGetValue(second,out instant)){instant=new Bytes();aggregate.Seconds.Add(second,instant);}
                instant.Disk+=pair.Value.Disk;instant.Network+=pair.Value.Network;
            }
            foreach(var pair in totals)
            {
                var app=apps[pair.Key];var total=pair.Value;
                if(total.Disk>0)
                {
                    app.DiskMiB=Math.Round(total.Disk/1048576d,2);
                    app.DiskTime=started.AddSeconds(total.Seconds.OrderByDescending(point=>point.Value.Disk).First().Key).ToLocalTime();
                }
                if(total.Network>0)
                {
                    app.NetworkMiB=Math.Round(total.Network/1048576d,2);
                    app.NetworkTime=started.AddSeconds(total.Seconds.OrderByDescending(point=>point.Value.Network).First().Key).ToLocalTime();
                }
            }
        }

        void ReleaseLogName()
        {
            var address=System.Threading.Interlocked.Exchange(ref logName,IntPtr.Zero);
            if(address!=IntPtr.Zero)Marshal.FreeHGlobal(address);
        }

        public void Dispose(){Stop();}
    }
}
