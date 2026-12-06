using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace GameBoost
{
    internal sealed class GpuTemperature : IDisposable
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Lifecycle();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int DeviceCount(out uint count);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetDevice(uint index,out IntPtr device);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ReadTemperature(IntPtr device,uint sensor,out uint celsius);
        IntPtr library;
        Lifecycle shutdown;
        DeviceCount count;
        GetDevice get;
        ReadTemperature read;
        bool attempted,ready;
        DateTime next;
        double? cached;
        T Export<T>(string name) where T:class
        { return (T)(object)Marshal.GetDelegateForFunctionPointer(NativeLibrary.GetExport(library,name),typeof(T)); }
        void Open()
        {
            attempted=true;
            var paths=new[]{Path.Combine(Environment.SystemDirectory,"nvml.dll"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\NVSMI\nvml.dll")};
            string path=paths.FirstOrDefault(File.Exists);
            if(path==null || !NativeLibrary.TryLoad(path,out library))return;
            try
            {
                var init=Export<Lifecycle>("nvmlInit_v2");
                shutdown=Export<Lifecycle>("nvmlShutdown");count=Export<DeviceCount>("nvmlDeviceGetCount_v2");
                get=Export<GetDevice>("nvmlDeviceGetHandleByIndex_v2");read=Export<ReadTemperature>("nvmlDeviceGetTemperature");
                ready=init()==0;
            }catch(EntryPointNotFoundException){Dispose();}
        }
        public double? Read()
        {
            if(!attempted)Open();
            if(!ready || DateTime.UtcNow<next)return cached;
            next=DateTime.UtcNow.AddSeconds(10);cached=null;uint devices;
            if(count(out devices)!=0)return null;
            for(uint i=0;i<devices;i++)
            {
                IntPtr device;uint celsius;
                if(get(i,out device)==0 && read(device,0,out celsius)==0 && celsius<=150)
                    cached=Math.Max(cached.GetValueOrDefault(),celsius);
            }
            return cached;
        }
        public void Dispose()
        {
            if(ready){shutdown();ready=false;}
            if(library!=IntPtr.Zero){NativeLibrary.Free(library);library=IntPtr.Zero;}
        }
    }
}
