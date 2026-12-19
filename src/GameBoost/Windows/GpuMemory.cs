using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace GameBoost
{
    public sealed class AdapterMemory
    {
        public string Luid { get; set; }
        public string Name { get; set; }
        public ulong? DedicatedCapacity { get; set; }
        public ulong? SharedLimit { get; set; }
        public ulong? DedicatedUsed { get; set; }
        public ulong? SharedUsed { get; set; }
        public bool IsSoftware { get; set; }

        public static string Format(ulong? used, ulong? capacity)
        {
            if(!used.HasValue && !capacity.HasValue)return "Indisponível";
            return (used.HasValue ? ToGiB(used.Value) : "—") +
                (capacity.HasValue ? " / " + ToGiB(capacity.Value) : "");
        }
        static string ToGiB(ulong bytes)
        {
            return bytes<1073741824 ? (bytes/1048576d).ToString("0.0")+" MiB" :
                (bytes/1073741824d).ToString("0.00")+" GiB";
        }
    }

    public static class GpuMemory
    {
        static readonly Regex AdapterInstance = new Regex(
            @"^luid_0x([0-9a-f]{1,8})_0x([0-9a-f]{1,8})_phys_([0-9]+)(?:#[0-9]+)?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static string Key(uint high,uint low){ return high.ToString("x8")+"_"+low.ToString("x8"); }
        static Dictionary<string,ulong> Counters(IEnumerable<KeyValuePair<string,double>> source)
        {
            var result=new Dictionary<string,Dictionary<string,ulong>>();
            foreach(var item in source)
            {
                var match=AdapterInstance.Match(item.Key??"");
                if(!match.Success || double.IsNaN(item.Value) || item.Value<0 || item.Value>=ulong.MaxValue)continue;
                string key=Key(uint.Parse(match.Groups[1].Value,NumberStyles.HexNumber,CultureInfo.InvariantCulture),
                    uint.Parse(match.Groups[2].Value,NumberStyles.HexNumber,CultureInfo.InvariantCulture));
                string physical=match.Groups[3].Value;
                Dictionary<string,ulong> values;
                if(!result.TryGetValue(key,out values))result[key]=values=new Dictionary<string,ulong>();
                ulong bytes=(ulong)item.Value,previous;
                if(!values.TryGetValue(physical,out previous)||bytes>previous)values[physical]=bytes;
            }
            return result.ToDictionary(p=>p.Key,p=>p.Value.Values.Aggregate(0UL,(sum,next)=>sum+next));
        }
        public static List<AdapterMemory> Merge(IEnumerable<AdapterMemory> adapters,
            IEnumerable<KeyValuePair<string,double>> dedicated, IEnumerable<KeyValuePair<string,double>> shared)
        {
            var usedDedicated=Counters(dedicated);
            var usedShared=Counters(shared);
            var known=adapters.GroupBy(a=>a.Luid).ToDictionary(g=>g.Key,g=>g.First());
            var ids=known.Keys.Union(usedDedicated.Keys).Union(usedShared.Keys);
            var result=new List<AdapterMemory>();
            foreach(var id in ids)
            {
                AdapterMemory adapter;
                known.TryGetValue(id,out adapter);
                if(adapter!=null && adapter.IsSoftware)continue;
                ulong bytes;
                result.Add(new AdapterMemory
                {
                    Luid=id,Name=adapter==null?"Adaptador "+id:adapter.Name,
                    DedicatedCapacity=adapter==null?null:adapter.DedicatedCapacity,
                    SharedLimit=adapter==null?null:adapter.SharedLimit,
                    DedicatedUsed=usedDedicated.TryGetValue(id,out bytes)?(ulong?)bytes:null,
                    SharedUsed=usedShared.TryGetValue(id,out bytes)?(ulong?)bytes:null
                });
            }
            return result.OrderByDescending(a=>a.DedicatedCapacity.GetValueOrDefault()).ThenBy(a=>a.Name).ToList();
        }

        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct AdapterDescription
        {
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Name;
            public uint Vendor,Device,SubSystem,Revision;
            public UIntPtr DedicatedVideo,DedicatedSystem,SharedSystem;
            public uint LuidLow,LuidHigh,Flags;
        }
        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int EnumAdapters(IntPtr factory,uint i,out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int GetDescription(IntPtr adapter,out AdapterDescription description);
        static IntPtr Method(IntPtr instance,int slot)
        {return Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size);}

        public static List<AdapterMemory> Detect()
        {
            var adapters=new List<AdapterMemory>();
            var iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            IntPtr factory;
            if(CreateDXGIFactory1(ref iid,out factory)<0||factory==IntPtr.Zero)return adapters;
            try
            {
                var next=(EnumAdapters)Marshal.GetDelegateForFunctionPointer(Method(factory,12),typeof(EnumAdapters));
                for(uint i=0;i<64;i++)
                {
                    IntPtr adapter;
                    if(next(factory,i,out adapter)<0||adapter==IntPtr.Zero)break;
                    try
                    {
                        var describe=(GetDescription)Marshal.GetDelegateForFunctionPointer(Method(adapter,10),typeof(GetDescription));
                        AdapterDescription info;
                        if(describe(adapter,out info)>=0)
                            adapters.Add(new AdapterMemory{Name=info.Name,Luid=Key(info.LuidHigh,info.LuidLow),
                                IsSoftware=(info.Flags&2)!=0,DedicatedCapacity=info.DedicatedVideo.ToUInt64(),SharedLimit=info.SharedSystem.ToUInt64()});
                    }
                    finally{Marshal.Release(adapter);}
                }
            }
            finally{Marshal.Release(factory);}
            return adapters;
        }
    }
}
