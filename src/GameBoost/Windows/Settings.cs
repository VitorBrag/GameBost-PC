using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed class UserValue : ISetting
    {
        readonly string path, name;
        readonly RegistryValueKind kind;
        readonly string[] allowed;
        public UserValue(string key, string value, RegistryValueKind type, params string[] accepted)
        { path = key; name = value; kind = type; allowed = accepted; }
        public string Read()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(path))
            {
                if (key == null || !key.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase)) return "ausente";
                if (key.GetValueKind(name) != kind) return "incompatível";
                var raw = key.GetValue(name);
                return kind == RegistryValueKind.Binary ? Convert.ToBase64String((byte[])raw) : Convert.ToString(raw, CultureInfo.InvariantCulture);
            }
        }
        public bool Accepts(string value) { return value == "ausente" || allowed.Contains(value); }
        public void Write(string value)
        {
            if (!Accepts(value)) throw new InvalidDataException();
            if (value == "ausente")
            {
                using (var key = Registry.CurrentUser.OpenSubKey(path, true)) if (key != null) key.DeleteValue(name, false);
                return;
            }
            object raw = value;
            if (kind == RegistryValueKind.DWord) raw = int.Parse(value, CultureInfo.InvariantCulture);
            if (kind == RegistryValueKind.Binary) raw = Convert.FromBase64String(value);
            using (var key = Registry.CurrentUser.CreateSubKey(path)) key.SetValue(name, raw, kind);
        }
    }
    public sealed class PowerPlan : ISetting
    {
        public const string High = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public const string Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr guid);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid guid);
        [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr root,ref Guid scheme,IntPtr subgroup,IntPtr setting,IntPtr buffer,ref uint bytes);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        public static bool HighAvailable(){return Available(High);}
        public static bool Available(string value)
        {
            var id=new Guid(value);uint bytes=0;
            uint error=PowerReadFriendlyName(IntPtr.Zero,ref id,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,ref bytes);
            return (error==0||error==234)&&bytes>0;
        }
        public string Read()
        {
            IntPtr p;
            if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) throw new InvalidOperationException("Plano de energia indisponível.");
            try { return ((Guid)Marshal.PtrToStructure(p, typeof(Guid))).ToString(); } finally { LocalFree(p); }
        }
        public bool Accepts(string value) { Guid guid; return Guid.TryParseExact(value, "D", out guid); }
        public void Write(string value)
        {
            var guid = Guid.ParseExact(value, "D");
            if (PowerSetActiveScheme(IntPtr.Zero, ref guid) != 0) throw new InvalidOperationException("O plano solicitado não está disponível neste computador.");
        }
    }
    public sealed class OptionalWindowsComponent : ISetting
    {
        readonly bool service;
        public OptionalWindowsComponent(bool isService) { service = isService; }
        public string Read()
        {
            if (!service) return Commands.ReadPS("(Get-ScheduledTask -TaskPath '\\Microsoft\\Windows\\Maps\\' -TaskName MapsUpdateTask).Settings.Enabled");
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WMPNetworkSvc"))
                return key == null ? "indisponível" : Convert.ToString(key.GetValue("Start"));
        }
        public bool Accepts(string value) { return service ? new[] { "3", "4" }.Contains(value) : value == "True" || value == "False"; }
        public void Write(string value)
        {
            if (!Accepts(value)) throw new InvalidDataException();
            if (service) Commands.Admin("Set-Service -Name WMPNetworkSvc -StartupType " + (value == "3" ? "Manual" : "Disabled"));
            else Commands.Admin((value == "True" ? "Enable" : "Disable") + "-ScheduledTask -TaskPath '\\Microsoft\\Windows\\Maps\\' -TaskName MapsUpdateTask | Out-Null");
        }
    }
    public static class Catalog
    {
        static Option Item(string id, string group, string title, string description, string risk, ISetting setting, string target)
        { return new Option { Id=id, Group=group, Title=title, Description=description, Risk=risk, Setting=setting, Target=target }; }
        static UserValue Bit(string path, string name)
        { return new UserValue(path, name, RegistryValueKind.DWord, "0", "1"); }
        public static List<Option> Create(Preferences prefs, bool discreteGraphics)
        {
            var result = new List<Option> {
                Item("power", PowerPlan.HighAvailable()?"Windows":"Ausente", "Plano de alto desempenho", "Seleciona o plano existente do Windows. Pode aumentar o consumo e a temperatura, sobretudo em notebooks.", "Moderado", new PowerPlan(), PowerPlan.High),
                Item("animation", "Windows", "Reduzir animações de janelas", "Desativa a animação de minimizar e maximizar. A mudança pode exigir uma nova sessão.", "Baixo", new UserValue(@"Control Panel\Desktop\WindowMetrics", "MinAnimate", RegistryValueKind.String, "0", "1"), "0"),
                Item("media", "Windows", "Compartilhamento de mídia", "Impede a próxima inicialização do serviço opcional do Windows Media Player. Afeta streaming DLNA. Requer administrador.", "Moderado", new OptionalWindowsComponent(true), "4"),
                Item("maps", "Windows", "Atualização de mapas offline", "Pausa a tarefa MapsUpdateTask quando instalada. Mapas baixados deixam de receber atualização automática. Requer administrador.", "Moderado", new OptionalWindowsComponent(false), "False"),
                Item("mode", "Gaming", "Modo de Jogo do Windows", "Ativa a preferência do usuário para o agendamento de recursos durante os jogos.", "Baixo", Bit(@"Software\Microsoft\GameBar", "AutoGameModeEnabled"), "1"),
                Item("capture", "Gaming", "Desativar captura em segundo plano", "Interrompe a gravação retroativa da Xbox Game Bar. Clipes dos últimos segundos deixam de estar disponíveis.", "Baixo", Bit(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled"), "0")
            };
            int caps=GraphicsScheduling.Capabilities();
            result.Add(Item("hags",caps>=0 && (caps&1)!=0?"Gaming":"Ausente","Agendamento de GPU por hardware (HAGS)",
                "Transfere parte do agendamento gráfico para a GPU compatível. O resultado varia por jogo e driver. Exige administrador e reinicialização manual.", "Moderado",new GraphicsScheduling(),"2"));
            const string approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
            const string run = @"Software\Microsoft\Windows\CurrentVersion\Run";
            using (var key = RegistryReads.Open(Registry.CurrentUser,run))
            foreach (var name in new[] { "Spotify", "OneDrive", "Microsoft Teams", "com.squirrel.Teams.Teams" })
            {
                // Keep known entries in the catalog so older backups can still be restored.
                string on = Convert.ToBase64String(new byte[] {2,0,0,0,0,0,0,0,0,0,0,0});
                string off = Convert.ToBase64String(new byte[] {3,0,0,0,0,0,0,0,0,0,0,0});
                var item = Item("startup." + name, "Debloat", name + " na inicialização", "Desativa a abertura automática no login. Sincronização e notificações dependerão de abrir o aplicativo.", "Moderado", new UserValue(approved, name, RegistryValueKind.Binary, on, off), off);
                if (key == null || key.GetValue(name) == null) item.Group = "Ausente";
                result.Add(item);
            }
            foreach (var game in prefs.Games)
            {
                var item = Item("gpu." + game.Path, discreteGraphics ? "Gaming" : "Ausente", "GPU de alto desempenho • " + Path.GetFileNameWithoutExtension(game.Path),
                    "Solicita o adaptador de alto desempenho para este executável. O driver decide qual GPU usar no próximo início.", "Baixo",
                    new GraphicsPreference(game.Path,false), "GpuPreference=2;");
                result.Add(item);
            }
            foreach(var key in new[]{PowerPlan.Balanced,PowerPlan.Ultimate})
                result.Add(Item(key==PowerPlan.Balanced?"power.balanced":"power.ultimate",PowerPlan.Available(key)?"Energia":"Ausente",
                    key==PowerPlan.Balanced?"Plano Equilibrado":"Plano Desempenho Máximo","Seleciona o plano existente nesta instalação do Windows. O consumo e a resposta variam por máquina.",
                    "Condicional",new PowerPlan(),key));
            result.AddRange(AdvancedSettings.Build(prefs));
            foreach(var item in result.Where(o=>o.Setting is PowerPlan))
            {
                item.Resource="energia";item.Source=AdvancedSettings.Power;item.Restart="Imediato";
                item.Benefit="Seleciona a política de energia do Windows para a carga atual.";
                item.Effects="Planos de desempenho podem aumentar consumo, ruído e temperatura.";
            }
            foreach(var item in result.Where(o=>o.Source==null))
            {
                item.Source=item.Id=="hags"?"https://devblogs.microsoft.com/directx/hardware-accelerated-gpu-scheduling/":
                    item.Id=="maps"?"https://learn.microsoft.com/powershell/module/scheduledtasks/disable-scheduledtask":
                    item.Id=="media"?"https://learn.microsoft.com/powershell/module/microsoft.powershell.management/set-service":
                    item.Id.StartsWith("startup.")?"https://support.microsoft.com/windows/configure-startup-applications-in-windows-115a420a-0bff-4a6f-90e0-1934c844e473":
                    item.Id.StartsWith("gpu.")?AdvancedSettings.Graphics:
                    item.Id=="animation"?"https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfow":
                    "https://support.xbox.com/help/games-apps/game-setup-and-play/use-game-mode-gaming-on-pc";
                item.Restart=item.Id=="hags"?"Reiniciar o Windows":item.Id=="animation"||item.Id.StartsWith("startup.")?"Próxima sessão":"Ao reabrir o aplicativo ou jogo";
            }
            foreach(var item in result)
            {
                item.RequiresAdmin=item.Setting is MachineValue||item.Setting is StartupService||item.Setting is OptionalWindowsComponent||
                    item.Setting is MemoryAgent||item.Setting is GraphicsScheduling||item.Setting is NetworkPowerSetting;
                if(item.RequiresAdmin)item.Prerequisites="Consentimento do Windows para a operação administrativa.";
                else if(item.Setting is PowerPlan||item.Setting is AcPolicy)item.Prerequisites="Plano e política de energia disponíveis neste Windows.";
            }
            return result;
        }
    }
}
