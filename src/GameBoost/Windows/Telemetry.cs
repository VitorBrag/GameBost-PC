using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Text;

namespace GameBoost
{
    public sealed class Sample
    {
        public DateTime Time;
        public double? Cpu, Ram, Gpu, Disk, Thermal, GpuCelsius, GpuHotspot, GpuWatts;
        public int Processes;
        public double UsedGB, TotalGB;
        public double? CommittedGB, CommitLimitGB;
        public List<AdapterMemory> GraphicsMemory=new List<AdapterMemory>();
        public Dictionary<int,double> ProcessGpu;
    }
    public sealed class Hardware
    {
        public string Cpu, Gpu, Windows, Vendor;
        public bool GamingGpu;
        [StructLayout(LayoutKind.Sequential)] struct DeviceInfo {public uint Size;public Guid ClassId;public uint Instance;public IntPtr Reserved;}
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid,string enumerator,IntPtr parent,uint flags);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr devices,uint index,ref DeviceInfo item);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern bool SetupDiGetDeviceRegistryProperty(IntPtr devices,ref DeviceInfo item,uint property,out uint type,byte[] value,uint size,out uint required);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr devices);
        static List<string> DisplayAdapters()
        {
            var names=new List<string>();var displayClass=new Guid("4d36e968-e325-11ce-bfc1-08002be10318");
            var devices=SetupDiGetClassDevs(ref displayClass,null,IntPtr.Zero,2);
            if(devices==new IntPtr(-1))return names;
            try
            {
                var item=new DeviceInfo{Size=(uint)Marshal.SizeOf(typeof(DeviceInfo))};
                var bytes=new byte[4096];
                for(uint i=0;SetupDiEnumDeviceInfo(devices,i,ref item);i++)
                {
                    uint type,required;
                    if(SetupDiGetDeviceRegistryProperty(devices,ref item,0,out type,bytes,(uint)bytes.Length,out required) && type==1)
                        names.Add(Encoding.Unicode.GetString(bytes,0,(int)required).TrimEnd('\0'));
                }
            }finally{SetupDiDestroyDeviceInfoList(devices);}
            return names;
        }
        public static Hardware Detect()
        {
            const string cpuKey = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0";
            var cpu = Convert.ToString(Registry.GetValue(cpuKey, "ProcessorNameString", "Não identificado")).Trim();
            var vendor = Convert.ToString(Registry.GetValue(cpuKey, "VendorIdentifier", ""));
            var names = DisplayAdapters();
            string build = Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", ""));
            int number; int.TryParse(build, out number);
            string list = string.Join(" / ", names.Distinct());
            return new Hardware { Cpu = cpu, Vendor = vendor == "AuthenticAMD" ? "AMD" : vendor == "GenuineIntel" ? "Intel" : vendor,
                Gpu = names.Count > 0 ? list : "Adaptador não identificado", Windows = (number >= 22000 ? "Windows 11" : "Windows") + " · Build " + build,
                GamingGpu = names.Distinct(StringComparer.OrdinalIgnoreCase).Count()>1 };
        }
    }
    public sealed class Telemetry : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Memory
        {
            public uint Length, Load;
            public ulong Total, Available, Page, FreePage, Virtual, FreeVirtual, Extended;
        }
        [StructLayout(LayoutKind.Sequential)] struct CounterValue { public uint Status; public double Number; }
        [StructLayout(LayoutKind.Sequential)] struct PerformanceMemory
        {
            public uint Size;
            public UIntPtr CommitTotal,CommitLimit,CommitPeak,PhysicalTotal,PhysicalAvailable,SystemCache,KernelTotal,KernelPaged,KernelNonPaged,PageSize;
            public uint Handles,Processes,Threads;
        }
        [DllImport("psapi.dll")] static extern bool GetPerformanceInfo(ref PerformanceMemory info,uint size);
        [StructLayout(LayoutKind.Sequential)] struct CounterItem { public IntPtr Name; public CounterValue Value; }
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory mem);
        [DllImport("pdh.dll", CharSet=CharSet.Unicode)] static extern uint PdhOpenQuery(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", CharSet=CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bytes, out uint count, IntPtr buffer);
        [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out CounterValue value);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
        readonly IntPtr query, gpu, disk, temp, dedicatedMemory, sharedMemory;
        List<AdapterMemory> graphicsAdapters;
        readonly GpuTemperature gpuSensor=new GpuTemperature();
        long previousIdle, previousTotal;
        public Telemetry()
        {
            if (PdhOpenQuery(null, IntPtr.Zero, out query) == 0)
            {
                PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out gpu);
                PdhAddEnglishCounter(query, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out dedicatedMemory);
                PdhAddEnglishCounter(query, @"\GPU Adapter Memory(*)\Shared Usage", IntPtr.Zero, out sharedMemory);
                PdhAddEnglishCounter(query, @"\PhysicalDisk(_Total)\% Idle Time", IntPtr.Zero, out disk);
                PdhAddEnglishCounter(query, @"\Thermal Zone Information(*)\Temperature", IntPtr.Zero, out temp);
                PdhCollectQueryData(query);
            }
        }
        static IEnumerable<KeyValuePair<string,double>> Values(IntPtr counter)
        {
            var values = new List<KeyValuePair<string,double>>();
            uint bytes=0, count;
            if (counter == IntPtr.Zero) return values;
            PdhGetFormattedCounterArray(counter, 0x200, ref bytes, out count, IntPtr.Zero);
            if (bytes == 0 || bytes > 8388608) return values;
            var ptr = Marshal.AllocHGlobal((int)bytes);
            try
            {
                if (PdhGetFormattedCounterArray(counter, 0x200, ref bytes, out count, ptr) != 0) return values;
                int size = Marshal.SizeOf(typeof(CounterItem));
                for (int i=0; i<count; i++)
                {
                    var item = (CounterItem)Marshal.PtrToStructure(IntPtr.Add(ptr, i*size), typeof(CounterItem));
                    if (item.Value.Status <= 1 && !double.IsNaN(item.Value.Number))
                        values.Add(new KeyValuePair<string,double>(Marshal.PtrToStringUni(item.Name), item.Value.Number));
                }
            } finally { Marshal.FreeHGlobal(ptr); }
            return values;
        }
        public static double? CpuDelta(long idle, long total)
        { return total > 0 && idle >= 0 && idle <= total ? (double?)(100.0 * (total-idle)/total) : null; }
        public Sample Read(bool processGpu=false)
        {
            var s = new Sample { Time=DateTime.Now };
            if(graphicsAdapters==null)graphicsAdapters=GpuMemory.Detect();
            s.GraphicsMemory=graphicsAdapters.Where(a=>!a.IsSoftware).ToList();
            long idle, kernel, user;
            if (GetSystemTimes(out idle, out kernel, out user))
            {
                long total = kernel + user;
                if (previousTotal > 0) s.Cpu = CpuDelta(idle-previousIdle, total-previousTotal);
                previousIdle=idle; previousTotal=total;
            }
            var mem = new Memory { Length = (uint)Marshal.SizeOf(typeof(Memory)) };
            if (GlobalMemoryStatusEx(ref mem) && mem.Total > 0)
            {
                s.TotalGB = mem.Total / 1073741824d; s.UsedGB = (mem.Total-mem.Available)/1073741824d;
                s.Ram = 100*s.UsedGB/s.TotalGB;
            }
            var info=new PerformanceMemory{Size=(uint)Marshal.SizeOf(typeof(PerformanceMemory))};
            if(GetPerformanceInfo(ref info,info.Size))
            {
                s.CommittedGB=info.CommitTotal.ToUInt64()*info.PageSize.ToUInt64()/1073741824d;
                s.CommitLimitGB=info.CommitLimit.ToUInt64()*info.PageSize.ToUInt64()/1073741824d;
                s.Processes=(int)info.Processes;
            }
            else
            {
                var processes = Process.GetProcesses();
                s.Processes = processes.Length;
                foreach (var p in processes) p.Dispose();
            }
            if (query != IntPtr.Zero && PdhCollectQueryData(query) == 0)
            {
                CounterValue v;
                if (disk != IntPtr.Zero && PdhGetFormattedCounterValue(disk, 0x200, IntPtr.Zero, out v)==0 && v.Status<=1)
                    s.Disk = Math.Max(0,Math.Min(100,100-v.Number));
                var engines=Values(gpu).Where(k=>k.Key!=null&&k.Key.IndexOf("luid_",StringComparison.OrdinalIgnoreCase)>=0).ToList();
                s.Gpu = engines
                    .GroupBy(k=>k.Key.Substring(k.Key.IndexOf("luid_",StringComparison.OrdinalIgnoreCase)).Split('#')[0])
                    .Select(g=>(double?)Math.Min(100,g.Sum(k=>k.Value))).DefaultIfEmpty(null).Max();
                if(processGpu&&engines.Count>0)
                {
                    s.ProcessGpu=new Dictionary<int,double>();
                    foreach(var counter in engines)
                    {
                        int end=counter.Key.IndexOf('_',4), pid;
                        if(end<5||!counter.Key.StartsWith("pid_",StringComparison.OrdinalIgnoreCase)||
                           !int.TryParse(counter.Key.Substring(4,end-4),out pid))continue;
                        double current;
                        s.ProcessGpu.TryGetValue(pid,out current);
                        s.ProcessGpu[pid]=Math.Round(Math.Max(current,Math.Min(100,Math.Max(0,counter.Value))),1);
                    }
                }
                s.Thermal = Values(temp).Select(k=>k.Value-273.15).Where(t=>t>=-20 && t<=150).Select(t=>(double?)t).DefaultIfEmpty(null).Max();
                s.GraphicsMemory=GpuMemory.Merge(graphicsAdapters,Values(dedicatedMemory),Values(sharedMemory));
            }
            s.GpuCelsius=gpuSensor.Read();
            s.GpuHotspot=gpuSensor.Hotspot;
            s.GpuWatts=gpuSensor.Watts;
            return s;
        }
        public void Dispose() { gpuSensor.Dispose();if(query != IntPtr.Zero) PdhCloseQuery(query); }
    }
}
