using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System.Text.RegularExpressions;

namespace GameBoost
{
    public static class Commands
    {
        public static readonly string SystemDir = Environment.SystemDirectory;
        public static readonly string PowerShell = Path.Combine(SystemDir, @"WindowsPowerShell\v1.0\powershell.exe");
        static string Args(string script)
        {
            return "-NoLogo -NoProfile -NonInteractive -OutputFormat Text -EncodedCommand " +
                Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';$env:PSModulePath=$PSHOME+'\\Modules';[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false);\n" + script));
        }
        public static string ReadPS(string script) { return Run(PowerShell, Args(script), 45000); }
        public static string Run(string file, string arguments, int timeout,CancellationToken cancellation=default(CancellationToken))
        {
            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo(file, arguments) { UseShellExecute = false,
                    RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
                cancellation.ThrowIfCancellationRequested();
                process.Start();
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                var watch=Stopwatch.StartNew();
                while(!process.WaitForExit(100))
                {
                    if(!cancellation.IsCancellationRequested&&watch.ElapsedMilliseconds<timeout)continue;
                    try{process.Kill();}catch(InvalidOperationException){}
                    cancellation.ThrowIfCancellationRequested();
                    throw new TimeoutException("O comando excedeu o tempo limite.");
                }
                Task.WaitAll(output, error);
                if (process.ExitCode != 0) throw new InvalidOperationException(
                    (output.Result + " " + ReadableError(error.Result)).Trim().SubstringSafe(900) + " (código " + process.ExitCode + ")");
                return output.Result.Trim();
            }
        }
        static string ReadableError(string message)
        {
            if(!message.StartsWith("#< CLIXML",StringComparison.Ordinal))return message;
            var first=Regex.Match(message,"<S S=\"Error\">([^<]*)</S>",RegexOptions.CultureInvariant);
            return first.Success?System.Net.WebUtility.HtmlDecode(first.Groups[1].Value)
                .Replace("_x000D_","").Replace("_x000A_"," ").Trim():"O comando PowerShell retornou um erro.";
        }
        public static string SubstringSafe(this string value, int size) { return value.Length <= size ? value : value.Substring(0, size); }
        internal static Process BeginAdmin(string script)
        {
            var info = new ProcessStartInfo(PowerShell, Args("try { " + script + " } catch { exit 1 }")) {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
            var process=Process.Start(info);
            if(process==null)throw new InvalidOperationException("O Windows não iniciou a operação administrativa.");
            return process;
        }
        public static void Admin(string script)
        {
            using (var process = BeginAdmin(script))
            {
                process.WaitForExit();
                if (process.ExitCode != 0) throw new InvalidOperationException("O Windows recusou a operação administrativa. Verifique se o recurso está disponível.");
            }
        }
    }
}
