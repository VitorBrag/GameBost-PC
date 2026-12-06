using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GameBoost
{
    public static class Commands
    {
        public static readonly string SystemDir = Environment.SystemDirectory;
        public static readonly string PowerShell = Path.Combine(SystemDir, @"WindowsPowerShell\v1.0\powershell.exe");
        static string Args(string script)
        {
            return "-NoLogo -NoProfile -NonInteractive -EncodedCommand " +
                Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference='Stop';$env:PSModulePath=$PSHOME+'\\Modules';[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false);\n" + script));
        }
        public static string ReadPS(string script) { return Run(PowerShell, Args(script), 45000); }
        public static string Run(string file, string arguments, int timeout)
        {
            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo(file, arguments) { UseShellExecute = false,
                    RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
                process.Start();
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(timeout))
                {
                    process.Kill();
                    throw new TimeoutException("O comando excedeu o tempo limite.");
                }
                Task.WaitAll(output, error);
                if (process.ExitCode != 0) throw new InvalidOperationException(
                    (output.Result + " " + error.Result).Trim().SubstringSafe(900) + " (código " + process.ExitCode + ")");
                return output.Result.Trim();
            }
        }
        public static string SubstringSafe(this string value, int size) { return value.Length <= size ? value : value.Substring(0, size); }
        public static void Admin(string script)
        {
            var info = new ProcessStartInfo(PowerShell, Args("try { " + script + " } catch { exit 1 }")) {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
            using (var process = Process.Start(info))
            {
                process.WaitForExit();
                if (process.ExitCode != 0) throw new InvalidOperationException("O Windows recusou a operação administrativa. Verifique se o recurso está disponível.");
            }
        }
    }
}
