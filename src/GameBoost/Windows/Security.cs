using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace GameBoost
{
    public static class Trust
    {
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct FileInfoNative
        { public uint Size; [MarshalAs(UnmanagedType.LPWStr)] public string Path; public IntPtr Handle, Subject; }
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct Data
        {
            public uint Size; public IntPtr Policy, Sip; public uint UI, Revocation, Choice; public IntPtr File;
            public uint Action; public IntPtr State, Url; public uint Flags, Context; public IntPtr SignatureSettings;
        }
        [DllImport("wintrust.dll", ExactSpelling=true)] static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref Data data);
        public static bool Local(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length < 3 || path[1] != ':' || !Path.IsPathRooted(path)) return false;
            return new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Fixed;
        }
        public static int Verify(string path)
        {
            if (!Local(path)) throw new IOException("Selecione um arquivo em disco local.");
            var info = new FileInfoNative { Size=(uint)Marshal.SizeOf(typeof(FileInfoNative)), Path=path };
            var ptr = Marshal.AllocHGlobal((int)info.Size);
            Marshal.StructureToPtr(info,ptr,false);
            var data = new Data { Size=(uint)Marshal.SizeOf(typeof(Data)), UI=2, Choice=1, File=ptr, Flags=0x1000, Action=1 };
            var id = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            try { return WinVerifyTrust(new IntPtr(-1), ref id, ref data); }
            finally
            {
                data.Action=2; WinVerifyTrust(new IntPtr(-1),ref id,ref data);
                Marshal.DestroyStructure(ptr,typeof(FileInfoNative)); Marshal.FreeHGlobal(ptr);
            }
        }
        public static string Signature(string path)
        {
            int code=Verify(path);
            if (code==0) return "Válida • confiança local";
            if (code==unchecked((int)0x800B0100)) return "Sem assinatura incorporada verificável";
            return "Confiança não confirmada (0x" + code.ToString("X8") + ")";
        }
        public static bool Temporary(string path)
        { return path != null && path.StartsWith(Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase); }
    }

    public static class Scanner
    {
        public static string Running()
        {
            var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var findings=new List<string>();
            int restricted=0,unverified=0,checkedCount=0;
            foreach(var process in System.Diagnostics.Process.GetProcesses())
            using(process)
            {
                string path;
                try{path=process.MainModule.FileName;}catch(SystemException){restricted++;continue;}
                if(!unique.Add(path)||!Trust.Local(path))continue;
                try
                {
                    int signature=Trust.Verify(path);checkedCount++;
                    if(signature!=0)unverified++;
                    var reason=Trust.Temporary(path)?"Executável em pasta temporária":
                        signature==unchecked((int)0x80096010)?"Assinatura com resumo divergente":null;
                    if(reason!=null)findings.Add(reason+"\r\n"+Inspect(path));
                }catch(SystemException ex){findings.Add("Inspeção incompleta • "+path+"\r\n"+ex.Message);}
            }
            string summary=checkedCount+" executáveis locais verificados. "+restricted+" processos com caminho inacessível. "+
                unverified+" arquivos sem assinatura incorporada confirmada.\r\n";
            return summary+(findings.Count==0?"Nenhum indicador encontrado pelos critérios desta análise.":string.Join("\r\n\r\n",findings));
        }
        public static string Inspect(string path)
        {
            if (!Trust.Local(path)) throw new IOException("O arquivo precisa estar em disco local.");
            using (var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            using (var sha=SHA256.Create())
            {
                string signature=Trust.Signature(path);
                var builder=new StringBuilder(path);
                builder.AppendLine().AppendLine().AppendLine("Assinatura   " + signature);
                builder.AppendLine("Fabricante declarado   " + (System.Diagnostics.FileVersionInfo.GetVersionInfo(path).CompanyName ?? "Não informado"));
                builder.AppendLine("SHA-256   " + BitConverter.ToString(sha.ComputeHash(file)).Replace("-",""));
                if (Trust.Temporary(path)) builder.AppendLine("Revisar • executável em pasta temporária.");
                return builder.ToString();
            }
        }
        public static string Persistence()
        {
            var output=new StringBuilder("INICIALIZAÇÃO NO REGISTRO\r\n");
            foreach (var hive in new[]{RegistryHive.CurrentUser, RegistryHive.LocalMachine})
            foreach (var view in new[]{RegistryView.Registry64, RegistryView.Registry32})
            foreach (string name in new[]{"Run","RunOnce"})
            {
                using (var root=RegistryKey.OpenBaseKey(hive,view))
                using (var key=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\"+name))
                {
                    if(key==null) continue;
                    foreach(var item in key.GetValueNames())
                    {
                        var command=Convert.ToString(key.GetValue(item));
                        bool review=command.IndexOf(@"\Temp\",StringComparison.OrdinalIgnoreCase)>=0;
                        output.AppendLine((review?"[Revisar] ":"") + hive+" / "+view+" / "+name+" • "+item+"   "+command);
                    }
                }
            }
            output.AppendLine("\r\nPASTAS DE INICIALIZAÇÃO");
            foreach(var folder in new[]{Environment.SpecialFolder.Startup,Environment.SpecialFolder.CommonStartup})
            {
                var path=Environment.GetFolderPath(folder);
                if(Directory.Exists(path)) foreach(var file in Directory.EnumerateFiles(path)) output.AppendLine(file);
            }
            output.AppendLine("\r\nSERVIÇOS AUTOMÁTICOS E AÇÕES DE TAREFAS HABILITADAS");
            try
            {
                output.AppendLine(Commands.ReadPS("Get-CimInstance Win32_Service -Filter \"StartMode='Auto'\" | ForEach-Object { $_.Name+'   '+$_.PathName }; Get-ScheduledTask | Where-Object {$_.Settings.Enabled} | ForEach-Object { $t=$_; $_.Actions | ForEach-Object { $t.TaskPath+$t.TaskName+'   '+$_.Execute+' '+$_.Arguments } }"));
            } catch(Exception ex) {output.AppendLine("Inventário parcial • "+ex.Message);}
            return output.ToString();
        }
        public static string Defender(string file)
        {
            if(!Trust.Local(file) || !File.Exists(file) || file.Contains("\"")) throw new IOException("Arquivo local inválido.");
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Windows Defender\MpCmdRun.exe");
            var platform=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Microsoft\Windows Defender\Platform");
            if(Directory.Exists(platform)) path=Directory.GetDirectories(platform).OrderByDescending(Directory.GetLastWriteTimeUtc)
                .Select(d=>Path.Combine(d,"MpCmdRun.exe")).FirstOrDefault(File.Exists) ?? path;
            if(!File.Exists(path) || Trust.Verify(path)!=0) throw new IOException("Microsoft Defender indisponível ou confiança local não confirmada.");
            return Commands.Run(path,"-Scan -ScanType 3 -File \""+file+"\" -DisableRemediation",300000);
        }
    }
}
