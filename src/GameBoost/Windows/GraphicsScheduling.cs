using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed class GraphicsScheduling : ISetting
    {
        [StructLayout(LayoutKind.Sequential)] struct Adapter { public IntPtr Dc; public uint Handle, Low; public int High; public uint Source; }
        [StructLayout(LayoutKind.Sequential)] struct Query { public uint Handle, Type; public IntPtr Data; public uint Size; }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
        [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromHdc(ref Adapter adapter);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref Query query);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint handle);
        public static int Capabilities()
        {
            var a=new Adapter{Dc=GetDC(IntPtr.Zero)};
            try
            {
                if(a.Dc==IntPtr.Zero || D3DKMTOpenAdapterFromHdc(ref a)!=0)return -1;
                var ptr=Marshal.AllocHGlobal(4);
                try
                {
                    var q=new Query{Handle=a.Handle,Type=70,Data=ptr,Size=4};
                    return D3DKMTQueryAdapterInfo(ref q)==0?Marshal.ReadInt32(ptr):-1;
                }finally{Marshal.FreeHGlobal(ptr);D3DKMTCloseAdapter(ref a.Handle);}
            }catch(EntryPointNotFoundException){return -1;}
            finally{if(a.Dc!=IntPtr.Zero)ReleaseDC(IntPtr.Zero,a.Dc);}
        }
        public string Read()
        {
            using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers"))
            {
                if(key==null)return "incompatível";
                var raw=key.GetValue("HwSchMode");return raw==null?"ausente":raw is int?raw.ToString():"incompatível";
            }
        }
        public bool Accepts(string value){return value=="ausente"||value=="1"||value=="2"||value=="0";}
        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            const string key=@"'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers'";
            if(value=="ausente")Commands.Admin("Remove-ItemProperty -LiteralPath "+key+" -Name HwSchMode");
            else Commands.Admin("New-ItemProperty -LiteralPath "+key+" -Name HwSchMode -PropertyType DWord -Force -Value "+value+" | Out-Null");
        }
    }
}
