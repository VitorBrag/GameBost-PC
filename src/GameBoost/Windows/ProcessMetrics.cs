using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace GameBoost
{
    internal static class ProcessMetrics
    {
        [StructLayout(LayoutKind.Sequential)]
        struct IoCounters {public ulong Reads,Writes,Other,ReadBytes,WriteBytes,OtherBytes;}
        [DllImport("kernel32.dll")]static extern bool GetProcessIoCounters(IntPtr process,out IoCounters result);
        [DllImport("iphlpapi.dll")]static extern uint GetExtendedTcpTable(IntPtr buffer,ref int size,bool sort,int family,int kind,uint reserved);
        [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
        [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int size);

        internal static string ImagePath(int pid)
        {
            const uint QueryLimitedInformation=0x1000;
            var handle=OpenProcess(QueryLimitedInformation,false,pid);
            if(handle==IntPtr.Zero)return null;
            try
            {
                var path=new StringBuilder(1024);
                int size=path.Capacity;
                if(QueryFullProcessImageName(handle,0,path,ref size))return path.ToString();
                if(Marshal.GetLastWin32Error()!=122)return null;
                path.EnsureCapacity(32768);size=path.Capacity;
                return QueryFullProcessImageName(handle,0,path,ref size)?path.ToString():null;
            }
            finally{CloseHandle(handle);}
        }

        public static double? TransferBytes(IntPtr process)
        {
            IoCounters found;
            return GetProcessIoCounters(process,out found)?(double?)found.ReadBytes+found.WriteBytes:null;
        }
        public static Dictionary<int,int> Counts()
        {
            var result=new Dictionary<int,int>();
            bool ipv4=ReadTcp(result,2,24,0,20);
            bool ipv6=ReadTcp(result,23,56,48,52);
            return ipv4&&ipv6?result:null;
        }
        static bool ReadTcp(Dictionary<int,int> result,int family,int stride,int state,int pid)
        {
            const uint insufficientBuffer=122;
            const int ownerPidConnections=4;
            int size=0;
            GetExtendedTcpTable(IntPtr.Zero,ref size,false,family,ownerPidConnections,0);
            for(int attempt=0;attempt<3&&size>=4&&size<=16*1024*1024;attempt++)
            {
                int capacity=size;
                IntPtr data=Marshal.AllocHGlobal(capacity);
                try
                {
                    uint code=GetExtendedTcpTable(data,ref size,false,family,ownerPidConnections,0);
                    if(code==insufficientBuffer)continue;
                    if(code!=0)return false;
                    int count=Marshal.ReadInt32(data);
                    if(count<0||count>(capacity-4)/stride)return false;
                    for(int row=0;row<count;row++)
                    {
                        int start=4+row*stride;
                        if(Marshal.ReadInt32(data,start+state)!=5)continue;
                        int owner=Marshal.ReadInt32(data,start+pid), prior;
                        result.TryGetValue(owner,out prior);result[owner]=prior+1;
                    }
                    return true;
                }
                finally{Marshal.FreeHGlobal(data);}
            }
            return false;
        }
    }

    public sealed class ProcessGroup
    {
        public string Name {get;set;}
        public int Count {get;set;}
        public double? Cpu {get;set;}
        public double? Ram {get;set;}
        public string Category {get;set;}
        public string Key {get;set;}
        public static string Of(ProcessRow row){return row.Path??("nome:"+row.Name);}
        public static List<ProcessGroup> Build(IEnumerable<ProcessRow> rows)
        {
            return rows.GroupBy(Of,StringComparer.OrdinalIgnoreCase).Select(g=>new ProcessGroup{
                Key=g.Key,Name=g.First().Name,Count=g.Count(),Category=g.First().Category,
                Cpu=g.Any(r=>r.Cpu.HasValue)?(double?)Math.Round(g.Sum(r=>r.Cpu??0),1):null,
                Ram=g.Any(r=>r.Ram.HasValue)?(double?)Math.Round(g.Sum(r=>r.Ram??0),1):null})
                .OrderByDescending(g=>g.Ram).ToList();
        }
    }
}
