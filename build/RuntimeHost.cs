// Test-only host for a locally available .NET 10 runtime when the SDK is absent.
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

public static class RuntimeHost
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr LoadLibrary(string file);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]static extern IntPtr GetProcAddress(IntPtr module,string name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)]
    delegate int Init(int argc,IntPtr argv,ref Parameters parameters,out IntPtr handle);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Run(IntPtr handle);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Close(IntPtr handle);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Parameters{public IntPtr Size;public string HostPath,DotnetRoot;}
    static T Export<T>(IntPtr module,string name) where T:class
    {return (T)(object)Marshal.GetDelegateForFunctionPointer(GetProcAddress(module,name),typeof(T));}
    [STAThread]public static int Main(string[] args)
    {
        if(args.Length<3){Console.Error.WriteLine("RuntimeHost <hostfxr.dll> <dotnet root> <app.dll> [args]");return 2;}
        IntPtr module=LoadLibrary(Path.GetFullPath(args[0]));
        var init=Export<Init>(module,"hostfxr_initialize_for_dotnet_command_line");
        var run=Export<Run>(module,"hostfxr_run_app");var close=Export<Close>(module,"hostfxr_close");
        var p=new Parameters{Size=new IntPtr(Marshal.SizeOf(typeof(Parameters))),DotnetRoot=Path.GetFullPath(args[1]),HostPath=typeof(RuntimeHost).Assembly.Location};
        var arguments=args.Skip(2).Select(Marshal.StringToHGlobalUni).ToArray();
        IntPtr vector=Marshal.AllocHGlobal(arguments.Length*IntPtr.Size);
        try
        {
            Marshal.Copy(arguments,0,vector,arguments.Length);IntPtr handle;
            int rc=init(arguments.Length,vector,ref p,out handle);if(rc<0)return rc;
            try{return run(handle);}finally{close(handle);}
        }finally{foreach(var ptr in arguments)Marshal.FreeHGlobal(ptr);Marshal.FreeHGlobal(vector);}
    }
}
