using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GameBoost
{
    internal sealed class MachineValue : ISetting
    {
        readonly string path,name;
        readonly string[] values;
        public MachineValue(string path,string name,params string[] values){this.path=path;this.name=name;this.values=values;}
        public string Read()
        {
            var value=Registry.GetValue(@"HKEY_LOCAL_MACHINE\"+path,name,null);
            return value==null?"ausente":value is int?value.ToString():"incompatível";
        }
        public bool Accepts(string value){return value=="ausente"||values.Contains(value);}
        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            var key="'HKLM:\\"+path+"'";
            if(value=="ausente")Commands.Admin("Remove-ItemProperty -LiteralPath "+key+" -Name '"+name+"'");
            else Commands.Admin("New-Item -Path "+key+" -Force | Out-Null; New-ItemProperty -LiteralPath "+key+" -Name '"+name+"' -Value "+value+" -PropertyType DWord -Force | Out-Null");
        }
    }

    internal sealed class StartupService : ISetting
    {
        internal static readonly string[] Allowed={"Fax","MapsBroker","XblAuthManager","XblGameSave","XboxGipSvc","XboxNetApiSvc","WSearch","SysMain","Spooler"};
        readonly string name;
        public StartupService(string name){if(!Allowed.Contains(name))throw new ArgumentException("name");this.name=name;}
        string Key {get{return @"SYSTEM\CurrentControlSet\Services\"+name;}}
        public string Read()
        {
            using(var service=Registry.LocalMachine.OpenSubKey(Key))
            {
                if(service==null)return "indisponível";
                string start=Convert.ToString(service.GetValue("Start"));
                return start=="2" && Equals(service.GetValue("DelayedAutoStart"),1)?"2d":start;
            }
        }
        void ValidateDisable()
        {
            using(var service=Registry.LocalMachine.OpenSubKey(Key))
            using(var services=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
            {
                if(service==null||services==null)throw new InvalidOperationException("Configuração do serviço indisponível.");
                string group=service.GetValue("Group") as string;
                foreach(var key in services.GetSubKeyNames())
                using(var candidate=services.OpenSubKey(key))
                {
                    if(candidate==null || Equals(candidate.GetValue("Start"),4))continue;
                    var dependencies=candidate.GetValue("DependOnService") as string[];
                    var groups=candidate.GetValue("DependOnGroup") as string[];
                    if((dependencies!=null&&dependencies.Contains(name,StringComparer.OrdinalIgnoreCase))||
                        (!string.IsNullOrEmpty(group)&&groups!=null&&groups.Contains(group,StringComparer.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Serviço com dependente habilitado • "+key);
                }
            }
        }
        public bool Accepts(string value){return new[]{"2","2d","3","4"}.Contains(value);}
        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            if(value=="4")ValidateDisable();
            string mode=value[0]=='2'?(value=="2d"?"delayed-auto":"auto"):value[0]=='3'?"demand":"disabled";
            Commands.Admin("& '"+System.IO.Path.Combine(Environment.SystemDirectory,"sc.exe")+"' config '"+name+"' start= "+mode+
                " | Out-Null; if($LASTEXITCODE){throw 'Falha ao configurar serviço'}");
        }
    }

    internal sealed class MouseAcceleration : ISetting
    {
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool SystemParametersInfo(uint action,uint parameter,[In,Out]int[] values,uint flags);
        public string Read()
        {
            var values=new int[3];
            if(!SystemParametersInfo(3,0,values,0))return "indisponível";
            return string.Join(",",values);
        }
        public bool Accepts(string value)
        {
            int result;
            return value!=null && value.Split(',').Length==3 && value.Split(',').All(v=>int.TryParse(v,out result)&&result>=0&&result<=32767);
        }
        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            if(!SystemParametersInfo(4,0,value.Split(',').Select(int.Parse).ToArray(),3))throw new InvalidOperationException("O Windows recusou a alteração do mouse.");
        }
    }

    internal sealed class FullscreenSetting : ISetting
    {
        readonly string path;
        static readonly string Key=@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        public FullscreenSetting(string path){this.path=path;}
        public string Read()
        {
            using(var key=Registry.CurrentUser.OpenSubKey(Key))
            {
                if(key==null||!key.GetValueNames().Contains(path,StringComparer.OrdinalIgnoreCase))return "ausente";
                var value=key.GetValue(path) as string;
                return value=="~ DISABLEDXMAXIMIZEDWINDOWEDMODE"?value:"outros sinalizadores de compatibilidade";
            }
        }
        public bool Accepts(string value){return value=="ausente"||value=="~ DISABLEDXMAXIMIZEDWINDOWEDMODE";}
        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            if(value=="ausente"){using(var key=Registry.CurrentUser.OpenSubKey(Key,true))if(key!=null)key.DeleteValue(path,false);}
            else using(var key=Registry.CurrentUser.CreateSubKey(Key))key.SetValue(path,value,RegistryValueKind.String);
        }
    }

    internal static partial class AdvancedSettings
    {
        internal const string Experience="https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience";
        internal const string Power="https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options";
        internal const string Taskbar="https://learn.microsoft.com/windows/configuration/supported-csp-taskbar-windows";
        internal const string Graphics="https://support.microsoft.com/windows/hardware/display-graphics/optimizations-for-windowed-games-in-windows-11";
        static Option Make(string id,string category,string title,string effect,string benefit,string side,string risk,string compatibility,string restart,string source,ISetting setting,string target)
        {
            return new Option {Id=id,Group=category,Title=title,Description=effect,Benefit=benefit,Effects=side,Risk=risk,Compatibility=compatibility,
                Restart=restart,Source=source,Setting=setting,Target=target,Available=true};
        }
        static Option User(string id,string category,string title,string key,string name,string value,string benefit,string side,string risk="Seguro",bool win11=false,string source=Experience,string restart="Próxima sessão")
        {
            return Make(id,category,title,"Define a preferência desta conta em "+name+".",benefit,side,risk,win11?"Windows 11":"Windows 10/11",restart,source,
                new UserValue(key,name,RegistryValueKind.DWord,"0","1","2","3"),value);
        }
        static bool ProEdition()
        {
            var edition=Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","EditionID",""));
            return !string.IsNullOrWhiteSpace(edition) && !edition.StartsWith("Core",StringComparison.OrdinalIgnoreCase);
        }
        static Option Policy(string id,string title,string path,string name,string target,string benefit,string side,string source,params string[] values)
        {
            var option=Make(id,"Privacidade e segundo plano",title,"Configura a política administrativa "+name+".",benefit,side,"Condicional",
                "Windows 10/11 Pro, Enterprise ou Education","Reabrir aplicativos ou reiniciar a sessão",source,new MachineValue(path,name,values),target);
            option.Available=ProEdition();return option;
        }
        public static IEnumerable<Option> Build(Preferences prefs)
        {
            const string personalize=@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            const string explorer=@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
            const string delivery=@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
            const string experience=@"Software\Microsoft\Windows\CurrentVersion\Privacy";
            var list=new List<Option>{
                User("transparency","Aparência e Iniciar","Desativar transparência",personalize,"EnableTransparency","0","Reduz composição/transparência na interface do Windows.","A interface ficará opaca.",source:"https://support.microsoft.com/windows/change-colors-in-windows-d26ef4d6-760a-b018-72bb-8e1a374d51bd"),
                User("taskbar.animation","Aparência e Iniciar","Desativar animações da barra de tarefas",explorer,"TaskbarAnimations","0","Elimina animações da barra.","Transições mais abruptas."),
                User("thumbnails","Aparência e Iniciar","Usar ícones em vez de miniaturas",explorer,"IconsOnly","1","Evita renderizar miniaturas durante a navegação.","Pré-visualizações de imagens e vídeos deixam de aparecer."),
                User("start.recent","Aparência e Iniciar","Ocultar itens recentes",explorer,"Start_TrackDocs","0","Reduz a exposição do histórico recente no Iniciar e nas listas de atalhos.","Arquivos recentes deixam de aparecer."),
                User("suggestions","Aparência e Iniciar","Ocultar sugestões do Windows",delivery,"SubscribedContent-338389Enabled","0","Reduz conteúdo promocional nas sugestões do sistema.","Dicas do Windows deixam de aparecer."),
                User("ads","Privacidade e segundo plano","Desativar ID de publicidade", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo","Enabled","0","Impede que aplicativos usem o ID de publicidade desta conta.","A publicidade exibida pode ficar menos personalizada."),
                User("tailored","Privacidade e segundo plano","Desativar experiências personalizadas",experience,"TailoredExperiencesWithDiagnosticDataEnabled","0","Reduz o uso de diagnóstico para personalizar sugestões.","Sugestões podem ficar menos relevantes."),
                User("widgets","Aparência e Iniciar","Ocultar Widgets da barra de tarefas",explorer,"TaskbarDa","0","Remove o botão de Widgets da barra de tarefas.","Acesso pelo botão deixa de aparecer.",win11:true,source:Taskbar),
                User("news","Aparência e Iniciar","Ocultar Notícias e interesses",@"Software\Microsoft\Windows\CurrentVersion\Feeds","ShellFeedsTaskbarViewMode","2","Remove o conteúdo de notícias da barra.","Clima e notícias deixam de aparecer na barra.",source:Taskbar),
                User("edge.background","Privacidade e segundo plano","Encerrar Edge em segundo plano",@"Software\Policies\Microsoft\Edge","BackgroundModeEnabled","0","Impede persistência do Edge após fechar a última janela.","Extensões em segundo plano deixam de executar.",source:"https://learn.microsoft.com/deployedge/microsoft-edge-policies/backgroundmodeenabled",restart:"Reabrir Edge"),
                User("edge.boost","Privacidade e segundo plano","Desativar inicialização rápida do Edge",@"Software\Policies\Microsoft\Edge","StartupBoostEnabled","0","Evita pré-carregar processos do Edge.","Primeira abertura pode levar mais tempo.",source:"https://learn.microsoft.com/deployedge/microsoft-edge-policies/startupboostenabled",restart:"Reabrir Edge"),
                User("chrome.background","Privacidade e segundo plano","Encerrar Chrome em segundo plano",@"Software\Policies\Google\Chrome","BackgroundModeEnabled","0",
                    "Evita manter o Chrome em execução após fechar a última janela quando o modo em segundo plano está ativo.",
                    "Extensões e apps do Chrome em segundo plano podem parar.","Condicional",source:"https://chromeenterprise.google/policies/background-mode-enabled/",restart:"Depois de fechar as janelas do Chrome"),
                User("phone.background","Privacidade e segundo plano","Restringir Vincular ao Celular em segundo plano",@"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications\Microsoft.YourPhone_8wekyb3d8bbwe","DisabledByUser","1","Limita atividade de fundo do aplicativo.","Pode interromper sincronização e notificações.","Condicional"),
                User("teams.background","Privacidade e segundo plano","Restringir Microsoft Teams em segundo plano",@"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications\MSTeams_8wekyb3d8bbwe","DisabledByUser","1",
                    "Limita a atividade em segundo plano concedida ao pacote Teams.","Pode atrasar notificações e chamadas. A preferência depende da edição do Teams.","Condicional",win11:true,
                    source:"https://support.microsoft.com/windows/manage-background-activity-for-apps-in-windows-4f32dffe-b97c-4e7d-9dc5-7c9b45508e29"),
                User("suggestions.finish","Aparência e Iniciar","Ocultar boas-vindas após atualizações",delivery,"SubscribedContent-310093Enabled","0",
                    "Oculta a apresentação de novidades e sugestões após atualizações.","As sugestões de boas-vindas deixam de aparecer.",source:NotificationReference),
                User("suggestions.lock","Aparência e Iniciar","Ocultar recomendações na tela de bloqueio",delivery,"RotatingLockScreenOverlayEnabled","0",
                    "Reduz dicas sobrepostas à tela de bloqueio.","A opção depende do tema e da política de bloqueio."),
                User("gamebar.capture","Gaming","Desativar captura da Game Bar",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","AppCaptureEnabled","0",
                    "Impede novas capturas pelo recurso de jogo do Windows.","Capturas e clipes deixam de ficar disponíveis pela Game Bar.","Condicional",source:"https://support.xbox.com/help/games-apps/game-setup-and-play/get-to-know-game-bar-on-windows",restart:"Reabrir o jogo"),
                Make("gpu.windowed","Gaming","Ativar otimizações para jogos em janela","Ativa o modelo de apresentação otimizado do Windows 11 para jogos DX10/DX11 em modo janela.",
                    "Pode reduzir a latência de apresentação e habilitar recursos de vídeo compatíveis.","Alguns jogos podem apresentar incompatibilidade com o novo modo.",
                    "Condicional","Windows 11","Reabrir o jogo",Graphics,new GraphicsPreference("DirectXUserGlobalSettings",true),"SwapEffectUpgradeEnable=1;"),
                Make("ram.compression","Memória","Desativar compressão de memória","Envia ao gerenciador de memória a opção de desativar compressão.",
                    "Permite isolar custo de CPU do compressor em um teste controlado.","Pode aumentar paginação e piorar desempenho, especialmente com 16 GB.","Experimental",
                    "Windows 10/11 com MMAgent","Reiniciar o Windows","https://learn.microsoft.com/powershell/module/mmagent/disable-mmagent",new MemoryAgent(true),"False"),
                Make("ram.prefetch","Memória","Desativar prefetch de aplicativos","Desativa o prefetch de inicialização de aplicativos pelo MMAgent.",
                    "Permite testar uma carga com I/O de prefetch identificado.","Aplicativos podem iniciar mais lentamente.","Experimental",
                    "Windows 10/11 com MMAgent","Reiniciar o Windows","https://learn.microsoft.com/powershell/module/mmagent/disable-mmagent",new MemoryAgent(false),"False"),
                Make("power.usb.ac","Energia","Desativar suspensão seletiva USB ao usar tomada","Altera a política USB em CA do plano Equilibrado.",
                    "Pode contornar desconexões comprovadas por retomada de USB.","Aumenta o consumo e pode impedir suspensão mais profunda.","Condicional",
                    "Plano Equilibrado com opção USB","Imediato quando o plano estiver ativo",Power,
                    new AcPolicy("2a737441-1930-4402-8d77-b2bebba308a3","48e6b7a6-50f5-4782-a5d4-53bb8f07e226","0","1"),"0"),
                Make("power.pcie.ac","Energia","Desativar economia do link PCIe ao usar tomada","Altera a política ASPM em CA do plano Equilibrado.",
                    "Permite testar retomadas de link em dispositivos com latência comprovada.","Pode elevar consumo e temperatura em repouso.","Condicional",
                    "Plano Equilibrado com opção PCIe","Imediato quando o plano estiver ativo","https://learn.microsoft.com/windows-hardware/customize/power-settings/pci-express-settings",
                    new AcPolicy("501a4d13-42af-4429-9fd1-a8218c268e20","ee12f906-d277-404b-b6da-e5fa1a576df5","0","1","2"),"0"),
                Make("power.hibernate.timeout","Energia","Evitar hibernação por inatividade na tomada","Altera a política de hibernação em CA do plano Equilibrado.",
                    "Evita hibernação automática durante pausas longas.","O PC pode consumir energia por mais tempo. A hibernação manual permanece disponível.",
                    "Condicional","Plano Equilibrado com política de hibernação","Imediato quando o plano estiver ativo",Power,
                    new AcPolicy("238c9fa8-0aad-41ed-83f4-97be242c8f20","9d7815a6-7ee4-497e-8888-515a05f02364"),"0"),
                Policy("background.policy","Restringir aplicativos de fundo",@"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy","LetAppsRunInBackground","2","Reduz atividade de fundo de aplicativos Windows.","Sincronização e notificações de aplicativos podem parar.","https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy","0","1","2"),
                Policy("onedrive.sync","Bloquear sincronização do OneDrive",@"SOFTWARE\Policies\Microsoft\Windows\OneDrive","DisableFileSyncNGSC","1",
                    "Impede a sincronização pelo cliente OneDrive nesta máquina.","Arquivos disponíveis apenas online podem deixar de ser acessíveis. Evite em pastas redirecionadas.",
                    "https://learn.microsoft.com/windows/client-management/mdm/policy-csp-system","0","1"),
                Policy("cortana.search","Desativar Cortana na pesquisa",@"SOFTWARE\Policies\Microsoft\Windows\Windows Search","AllowCortana","0",
                    "Remove a integração da assistente em versões que ainda a incluem.","Comandos por voz da Cortana deixam de funcionar.",
                    "https://learn.microsoft.com/windows/client-management/mdm/policy-csp-search","0","1"),
                Policy("telemetry.required","Limitar diagnóstico ao nível necessário",@"SOFTWARE\Policies\Microsoft\Windows\DataCollection","AllowTelemetry","1","Reduz o envio de diagnósticos opcionais.","Ferramentas de suporte podem receber menos informações.","https://learn.microsoft.com/windows/privacy/configure-windows-diagnostic-data-in-your-organization","0","1","2","3"),
                Policy("wer","Desativar relatórios de erros do Windows",@"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting","Disabled","1","Evita relatórios WER após falhas.","Reduz informações para diagnóstico de travamentos.","https://learn.microsoft.com/windows/win32/wer/wer-settings","0","1"),
                Make("mouse.acceleration","Entrada","Desativar aceleração do mouse","Desativa a aceleração do ponteiro para esta conta.","Mantém uma relação linear para aplicativos que usam o ponteiro do Windows.","Pode exigir adaptação muscular. Jogos com Raw Input usam seus próprios dados.","Condicional","Windows 10/11","Imediato","https://learn.microsoft.com/windows/win32/inputdev/about-mouse-input",new MouseAcceleration(),"0,0,0")
            };
            foreach(var option in list)
            {
                if(option.Compatibility=="Windows 11")option.Available=Environment.OSVersion.Version.Build>=(option.Id=="gpu.windowed"?22621:22000);
                if(option.Id=="news"){option.Available=Environment.OSVersion.Version.Build<22000;option.Compatibility="Windows 10";}
                if(option.Id=="cortana.search"){option.Available=option.Available && Environment.OSVersion.Version.Build<22000;option.Compatibility="Windows 10 Pro, Enterprise ou Education";}
                if(option.Id=="chrome.background"){option.Available=BrowserReview.IsInstalled("chrome.exe");option.Compatibility="Windows 10/11 com Google Chrome instalado";}
                if(option.Setting is AcPolicy)option.Available=option.Setting.Accepts(option.Setting.Read());
                yield return option;
            }
            foreach(var option in ReferenceTweaks())yield return option;
            foreach(var name in StartupService.Allowed)
            {
                string title,side;
                switch(name)
                {
                    case "Fax":title="Fax";side="Envio e recebimento de fax ficam indisponíveis.";break;
                    case "MapsBroker":title="Gerenciador de mapas";side="Aplicativos podem perder acesso a mapas offline.";break;
                    case "Spooler":title="Fila de impressão";side="Impressoras e impressão em PDF podem deixar de funcionar.";break;
                    case "WSearch":title="Indexação de pesquisa";side="Pesquisa no Explorer e no Outlook pode ficar mais lenta ou incompleta.";break;
                    case "SysMain":title="SysMain / Superfetch";side="Abertura de aplicativos pode ficar mais lenta. Avalie somente após medir I/O excessivo.";break;
                    default:title=name;side="Pode afetar Game Pass, login Xbox, sincronização de saves ou acessórios Xbox.";break;
                }
                var service=Make("service."+name,"Serviços opcionais",title,"Altera o tipo de inicialização deste serviço, após verificar dependentes.",
                    "Evita o início futuro de um serviço sem uso.",side,name=="SysMain"?"Experimental":"Condicional","Windows 10/11, se instalado",
                    "Após parar ou reiniciar o serviço","https://learn.microsoft.com/windows-server/administration/windows-commands/sc-config",new StartupService(name),"4");
                using(var key=RegistryReads.Open(Registry.LocalMachine,@"SYSTEM\CurrentControlSet\Services\"+name))
                    service.Available=key!=null&&key.GetValue("Start")!=null;
                yield return service;
            }
            foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                Guid id;
                if((adapter.NetworkInterfaceType!=NetworkInterfaceType.Ethernet &&
                    adapter.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211) || !Guid.TryParse(adapter.Id,out id))continue;
                yield return Make("net.suspend."+id.ToString("D"),"Rede","Desativar suspensão seletiva • "+adapter.Name,
                    "Altera a suspensão seletiva NDIS somente no adaptador físico identificado.",
                    "Pode contornar quedas de conexão após períodos ociosos quando esse comportamento já foi observado.",
                    "Pode elevar o consumo. A mudança depende do suporte do driver.","Condicional","Windows 10/11 e adaptador físico compatível",
                    "Na próxima reinicialização do adaptador ou do Windows",
                    "https://learn.microsoft.com/powershell/module/netadapter/set-netadapterpowermanagement",new NetworkPowerSetting(id),"Disabled");
            }
            foreach(var game in prefs.Games)
                yield return Make("fso."+game.Path,"Gaming","Desativar otimizações de tela cheia • "+Path.GetFileNameWithoutExtension(game.Path),
                    "Grava um sinalizador de compatibilidade do Windows para este executável.","Permite comparar modo de apresentação em um título com problema reproduzível.",
                    "Pode afetar alternância de janela, overlays e latência. Use benchmark antes e depois.","Experimental","Windows 10/11","Reabrir o jogo",
                    "https://devblogs.microsoft.com/directx/demystifying-full-screen-optimizations/",new FullscreenSetting(game.Path),"~ DISABLEDXMAXIMIZEDWINDOWEDMODE");
        }
    }
}
