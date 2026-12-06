// GUI entry point for the framework-dependent offline-compiler distribution.
using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Win32;

class Launcher
{
    [STAThread]static void Main()
    {
        try
        {
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime");
            if(!File.Exists(Path.Combine(root,"dotnet.exe")))
            {
                root=Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\dotnet\Setup\InstalledVersions\x64","InstallLocation",null));
                if(string.IsNullOrWhiteSpace(root))root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet");
            }
            var desktop=Path.Combine(root,@"shared\Microsoft.WindowsDesktop.App");
            if(!Directory.Exists(desktop)||Directory.GetDirectories(desktop,"10.*").Length==0)
                throw new InvalidOperationException("Esta distribuição requer o .NET Desktop Runtime 10 x64 da Microsoft. Instale o runtime e abra o GameBoost PC novamente.");
            var app=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GameBoost.dll");
            using(var child=Process.Start(new ProcessStartInfo(Path.Combine(root,"dotnet.exe"),"\""+app+"\"") {UseShellExecute=false,CreateNoWindow=true})){}
        }catch(Exception e){MessageBox.Show(e.Message,"GameBoost PC",MessageBoxButtons.OK,MessageBoxIcon.Information);}
    }
}
