using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GameBoost
{
    internal sealed class EcoMode
    {
        [StructLayout(LayoutKind.Sequential)]
        struct PowerState { public uint Version, ControlMask, StateMask; }

        const int PowerThrottling=4;
        const uint ExecutionSpeed=1;
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetProcessInformation(IntPtr process,int informationClass,ref PowerState state,uint size);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool SetProcessInformation(IntPtr process,int informationClass,ref PowerState state,uint size);
        PowerState? original;

        public bool Enable()
        {
            if(original.HasValue)return true;
            using(var process=Process.GetCurrentProcess())
            {
                uint size=(uint)Marshal.SizeOf(typeof(PowerState));
                var before=new PowerState{Version=1};
                if(!GetProcessInformation(process.Handle,PowerThrottling,ref before,size))return false;
                var next=new PowerState{Version=1,ControlMask=ExecutionSpeed,StateMask=ExecutionSpeed};
                if(!SetProcessInformation(process.Handle,PowerThrottling,ref next,size))return false;
                original=before;
                return true;
            }
        }
        public void Restore()
        {
            if(!original.HasValue)return;
            using(var process=Process.GetCurrentProcess())
            {
                var state=new PowerState{Version=1,ControlMask=original.Value.ControlMask,StateMask=original.Value.StateMask};
                if(SetProcessInformation(process.Handle,PowerThrottling,ref state,(uint)Marshal.SizeOf(typeof(PowerState))))original=null;
            }
        }
    }
}
