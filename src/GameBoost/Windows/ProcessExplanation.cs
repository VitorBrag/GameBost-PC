using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GameBoost
{
    public static class ProcessExplanation
    {
        static readonly string Windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static readonly string Roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        static readonly HashSet<string> ProtectedNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
            "svchost","lsass","csrss","services","wininit","winlogon","smss","System","Registry","Memory Compression",
            "MsMpEng","NisSrv","explorer","dwm","msedgewebview2","steam","steamwebhelper","Codex","GameBoost"};
        static readonly Dictionary<string,string> Purposes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"svchost","Hospeda serviços do Windows. Consulte o Svchost Analyzer para ver os serviços associados ao PID."},
            {"MsMpEng","Executa a proteção antimalware em tempo real do Microsoft Defender."},
            {"NisSrv","Executa inspeção de rede do Microsoft Defender."},
            {"Memory Compression","Componente do Windows que comprime páginas de memória em RAM."},
            {"explorer","Exibe a área de trabalho, a barra de tarefas e o Explorador de Arquivos."},
            {"dwm","Compõe as janelas exibidas na tela."},
            {"msedgewebview2","Exibe conteúdo web dentro de aplicativos que usam o runtime WebView2."},
            {"steamwebhelper","Exibe partes da interface do Steam e pode servir à sobreposição de jogos."},
            {"steam","Cliente do Steam. Pode manter jogos, downloads e sessões ativos."},
            {"Discord","Aplicativo de mensagens, chamadas e sobreposição. Fechar a janela pode interromper uma chamada ou só minimizar para a bandeja."},
            {"Spotify","Reproduz áudio do Spotify. Fechar a janela pode parar a reprodução ou minimizar para a bandeja."},
            {"OBS64","Captura e transmite vídeo. Fechar pela interface interrompe gravações e transmissões."},
            {"charmap","Utilitário para consultar e copiar caracteres especiais."},
            {"mspaint","Editor de imagens Paint."},
            {"notepad","Editor de texto Bloco de Notas."},
            {"snippingtool","Ferramenta de captura de tela do Windows."},
            {"VLC","Reprodutor local de áudio e vídeo."},
            {"wmplayer","Reprodutor clássico de mídia do Windows."}};

        internal static string NameOf(ProcessRow row)
        {
            return string.IsNullOrWhiteSpace(row.Path)?row.Name??"":Path.GetFileNameWithoutExtension(row.Path);
        }

        public static bool IsServiceHost(ProcessRow row)
        {
            return string.Equals(row.Name,"svchost",StringComparison.OrdinalIgnoreCase)||
                string.Equals(NameOf(row),"svchost",StringComparison.OrdinalIgnoreCase);
        }

        public static bool HasStandardHostPath(string path)
        {
            return !string.IsNullOrEmpty(Windows)&&new[]{"System32","SysWOW64"}.Any(folder=>
                string.Equals(path,Path.Combine(Windows,folder,"svchost.exe"),StringComparison.OrdinalIgnoreCase));
        }

        public static string Finding(ProcessRow row)
        {
            if(string.IsNullOrWhiteSpace(row.Path))return null;
            if(IsServiceHost(row)&&!HasStandardHostPath(row.Path))return "Nome svchost fora do local esperado.";
            if(Trust.Temporary(row.Path))return "Executável em pasta temporária.";
            return null;
        }

        public static bool IsUserApp(string path)
        {
            if(BrowserReview.IsBrowser(path))return true;
            if(string.IsNullOrEmpty(path))return false;
            if(!string.IsNullOrEmpty(Roaming)&&string.Equals(path,Path.Combine(Roaming,"Spotify","Spotify.exe"),StringComparison.OrdinalIgnoreCase))
                return true;
            if(string.IsNullOrEmpty(Local)||!string.Equals(Path.GetFileName(path),"Discord.exe",StringComparison.OrdinalIgnoreCase))return false;
            var install=Path.GetDirectoryName(path);
            var versionFolder=Path.GetFileName(install);
            Version version;
            return !string.IsNullOrEmpty(versionFolder)&&versionFolder.StartsWith("app-",StringComparison.OrdinalIgnoreCase)&&
                Version.TryParse(versionFolder.Substring(4),out version)&&
                string.Equals(Path.GetDirectoryName(install),Path.Combine(Local,"Discord"),StringComparison.OrdinalIgnoreCase);
        }

        public static bool CanOfferClose(string path)
        {
            if(string.IsNullOrWhiteSpace(path)||ProtectedNames.Contains(Path.GetFileNameWithoutExtension(path)))return false;
            return ProcessService.IsOptional(path)||IsUserApp(path);
        }

        public static string Purpose(ProcessRow row)
        {
            string purpose;
            if(BrowserReview.IsBrowser(row.Path))return "Navegador. O PID selecionado pode manter abas, extensões ou a janela principal.";
            if(Purposes.TryGetValue(NameOf(row),out purpose))return purpose;
            if(ProtectedNames.Contains(NameOf(row)))return "Componente do sistema ou ferramenta protegida nesta sessão.";
            return "Função não confirmada. Consulte o fabricante, o caminho e a assinatura digital.";
        }

        public static string Action(ProcessRow row)
        {
            if(IsServiceHost(row)||ProtectedNames.Contains(NameOf(row)))return "Fechamento bloqueado no GameBoost.";
            if(Finding(row)!=null)return "Revise a origem do processo em Segurança.";
            if(!CanOfferClose(row.Path))return "Use os controles do próprio aplicativo para fechar, se souber que pode interrompê-lo.";
            if(!row.CanAskToClose)return "Nenhuma janela elegível foi localizada nesta sessão.";
            return "O GameBoost pode pedir o fechamento normal da janela após sua confirmação.";
        }
    }
}
