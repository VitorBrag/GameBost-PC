using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace GameBoost
{
    internal sealed class VisualEffect : ISetting
    {
        const uint SaveAndBroadcast=0x01|0x02;
        readonly uint readAction,writeAction;

        [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]
        static extern bool ReadParameter(uint action,uint parameter,out int value,uint flags);
        [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]
        static extern bool WriteParameter(uint action,uint parameter,IntPtr value,uint flags);

        public VisualEffect(uint readAction,uint writeAction)
        {
            this.readAction=readAction;
            this.writeAction=writeAction;
        }

        public string Read()
        {
            int value;
            if(!ReadParameter(readAction,0,out value,0))return "indisponível";
            return value==0?"0":"1";
        }

        public bool Accepts(string value){return value=="0"||value=="1";}

        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            if(!WriteParameter(writeAction,0,value=="1"?new IntPtr(1):IntPtr.Zero,SaveAndBroadcast))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    internal static partial class AdvancedSettings
    {
        internal const string NotificationReference="https://winhance.net/docs/features/optimizations/notifications.html";
        const string PrivacyReference="https://winhance.net/docs/features/optimizations/privacy-security.html";
        const string VisualReference="https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfow";

        static Option Visual(string id,string title,string description,string side,uint readAction,uint writeAction)
        {
            var setting=new VisualEffect(readAction,writeAction);
            var option=Make(id,"Efeitos visuais",title,description,"Remove a transição visual nos aplicativos que respeitam a preferência do Windows.",
                side,"Seguro","Windows 10/11 com sessão gráfica","Imediato em aplicativos compatíveis",VisualReference,setting,"0");
            option.Available=setting.Accepts(setting.Read());
            return option;
        }

        static Option BalancedTimeout(string id,string title,string description,string benefit,string side,string risk,
            string source,string group,string setting,string target)
        {
            var policy=new AcPolicy(group,setting);
            var option=Make(id,"Energia",title,description,benefit,side,risk,"Plano Equilibrado com a política disponível",
                "Imediato quando o plano Equilibrado estiver ativo",source,policy,target);
            option.Available=policy.Accepts(policy.Read());
            return option;
        }

        internal static IEnumerable<Option> ReferenceTweaks()
        {
            yield return Visual("visual.client","Desativar animações dentro das janelas","Altera a preferência de animação da área interna das janelas nesta conta.",
                "Transições de controles ficam mais abruptas.",0x1042,0x1043);
            yield return Visual("visual.menus","Desativar animação dos menus","Desativa a animação nativa de abertura dos menus.",
                "Menus compatíveis aparecem sem transição.",0x1002,0x1003);
            yield return Visual("visual.combo","Desativar animação das listas suspensas","Desativa o deslizamento de listas suspensas nativas.",
                "A lista compatível aparece sem a transição.",0x1004,0x1005);
            yield return Visual("visual.tooltips","Desativar animação das dicas flutuantes","Desativa a transição dos balões de ajuda dos controles do Windows.",
                "As dicas continuam aparecendo sem animação.",0x1016,0x1017);
            yield return Visual("visual.list-scroll","Desativar rolagem suave em listas clássicas","Altera a rolagem dos controles de lista clássicos.",
                "Listas compatíveis podem rolar aos saltos.",0x1006,0x1007);

            yield return BalancedTimeout("power.sleep.ac","Evitar suspensão automática na tomada","Define como Nunca o tempo de suspensão por ociosidade do plano Equilibrado em CA.",
                "Mantém o PC disponível em pausas longas quando ligado à tomada.","Aumenta o consumo enquanto o PC fica ocioso. A suspensão manual continua disponível.","Condicional",
                "https://learn.microsoft.com/windows-hardware/customize/power-settings/sleep-settings-sleep-idle-timeout",
                "238c9fa8-0aad-41ed-83f4-97be242c8f20","29f6c1db-86da-48c5-9fdb-f2b67b1f44da","0");
            yield return BalancedTimeout("power.display.ac","Apagar o monitor após 10 minutos na tomada","Define o tempo de desligamento do monitor em CA no plano Equilibrado.",
                "Reduz o consumo do monitor durante ociosidade.","A tela pode apagar se um aplicativo não solicitar que ela permaneça ligada.","Seguro",
                "https://winhance.net/docs/features/optimizations/power.html",
                "7516b95f-f776-4464-8c53-06167f40cc99","3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e","600");
            var throttling=Policy("power.throttling","Desativar Power Throttling do Windows",
                @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling","PowerThrottlingOff","1","Permite isolar o efeito da política de economia de energia em uma carga de fundo com lentidão reproduzível.",
                "Pode elevar o consumo e reduzir autonomia. Use após medir um problema com a política ativa.",
                "https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-power#powerthrottlingturnoff","0","1");
            throttling.Group="Energia";throttling.Risk="Experimental";throttling.Available=throttling.Available&&Environment.OSVersion.Version.Build>=19044;
            throttling.Compatibility="Windows 10 21H2 ou Windows 11 Pro, Enterprise ou Education";
            throttling.Restart="Reiniciar o Windows";
            yield return throttling;

            const string delivery=@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
            yield return User("notifications.suggestions","Notificações","Ocultar sugestões na central de notificações",delivery,
                "SystemPaneSuggestionsEnabled","0","Reduz dicas promocionais na central.","Os avisos dos apps e do sistema continuam ativos.",source:NotificationReference);
            yield return User("notifications.setup","Notificações","Ocultar lembretes para concluir a configuração",
                @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement","ScoobeSystemSettingEnabled","0",
                "Diminui a frequência das sugestões para configurar serviços opcionais.","O assistente deixa de sugerir etapas de configuração.",source:NotificationReference);
            yield return User("notifications.sound","Notificações","Silenciar sons das notificações do Windows",
                @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings","NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND","0",
                "Reduz interrupções sonoras durante jogos.","Os avisos visuais continuam ativos, mas seus sons são silenciados.","Condicional",source:NotificationReference);

            yield return User("privacy.language","Privacidade e segundo plano","Restringir acesso à lista de idiomas",
                @"Control Panel\International\User Profile","HttpAcceptLanguageOptOut","1",
                "Restringe o compartilhamento da lista de idiomas pelo Windows.","Sites podem exigir a seleção manual do idioma.",source:PrivacyReference);
            yield return User("privacy.launch-tracking","Privacidade e segundo plano","Desativar rastreamento de abertura de apps",
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","Start_TrackProgs","0",
                "Evita usar a frequência de abertura de apps para personalizar Iniciar e Pesquisa.",
                "Atalhos frequentes podem deixar de aparecer em destaque.",source:PrivacyReference);
            var cloud=Policy("search.cloud","Restringir resultados de pesquisa na nuvem",
                @"SOFTWARE\Policies\Microsoft\Windows\Windows Search","AllowCloudSearch","0","Mantém a busca do Windows focada nas fontes locais.",
                "Arquivos do OneDrive e do SharePoint podem deixar de aparecer nos resultados do Windows. A sincronização continua disponível.",
                "https://learn.microsoft.com/windows/client-management/mdm/policy-csp-search#allowcloudsearch","0","1");
            cloud.Available=cloud.Available&&Environment.OSVersion.Version.Build>=16299;
            yield return cloud;
            string edition=Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","EditionID",""));
            var consumer=Policy("privacy.consumer","Reduzir recomendações de aplicativos da Microsoft",
                @"SOFTWARE\Policies\Microsoft\Windows\CloudContent","DisableWindowsConsumerFeatures","1","Reduz sugestões de apps e experiências promocionais do Windows.",
                "Sugestões do menu Iniciar e telas de introdução podem mudar.",Experience+"#allowwindowsconsumerfeatures","0","1");
            consumer.Compatibility="Windows 10/11 Enterprise ou Education";
            consumer.Available=(edition.StartsWith("Enterprise",StringComparison.OrdinalIgnoreCase)||edition.StartsWith("Education",StringComparison.OrdinalIgnoreCase)||
                edition.StartsWith("IoTEnterprise",StringComparison.OrdinalIgnoreCase))&&Environment.OSVersion.Version.Build>=17134;
            yield return consumer;

            var updates=Policy("updates.delivery.http","Baixar atualizações sem compartilhamento entre PCs",
                @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization","DODownloadMode","0","Evita que o PC compartilhe pacotes de atualização com outros computadores.",
                "Computadores na mesma rede podem usar mais banda ao baixar seu próprio pacote. Windows Update e Microsoft Store continuam baixando conteúdo.",
                "https://learn.microsoft.com/windows/deployment/do/waas-delivery-optimization-reference#download-mode","0","1","2","3");
            updates.Group="Entrega de atualizações";
            updates.Restart="Novos downloads após a atualização da política";
            yield return updates;

            yield return User("audio.ducking","Áudio","Manter o volume do jogo durante chamadas",
                @"Software\Microsoft\Multimedia\Audio","UserDuckingPreference","3","Impede que o Windows reduza automaticamente o volume de outros apps durante comunicações.",
                "Pode ser necessário ajustar o volume do jogo ou da chamada no mixer.","Seguro",
                source:"https://winhance.net/docs/features/optimizations/sound.html",restart:"Na próxima sessão de áudio");

            const string gameBar=@"Software\Microsoft\GameBar";
            const string xboxReference="https://winhance.net/docs/features/optimizations/gaming-performance.html#xbox";
            var controller=User("gamebar.controller","Gaming","Evitar abrir a Game Bar pelo botão Xbox",gameBar,"UseNexusForGameBarEnabled","0",
                "Evita abrir a sobreposição por engano ao pressionar o botão Xbox no controle.",
                "O botão Xbox deixa de abrir a Game Bar no desktop. Win+G continua disponível.","Condicional",source:xboxReference,restart:"Reabrir a Game Bar");
            controller.Compatibility="Windows 10/11 com Xbox Game Bar e controle compatível";
            yield return controller;
            var tips=User("gamebar.tips","Gaming","Ocultar dicas de abertura da Game Bar",gameBar,"ShowStartupPanel","0",
                "Reduz as mensagens de introdução da sobreposição.","As dicas de introdução deixam de aparecer.",source:xboxReference,restart:"Reabrir a Game Bar");
            tips.Compatibility="Windows 10/11 com Xbox Game Bar";
            yield return tips;
        }
    }
}
