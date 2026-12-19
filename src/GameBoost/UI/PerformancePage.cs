using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        string diagnostics="";
        string idlePing="",loadedPing="",pingHost="";
        void PerformancePage()
        {
            Heading("Diagnósticos de desempenho","Consulte medições e configurações reais antes de escolher um ajuste.");
            body.Children.Add(Toolbar(
                Design.Button("CPU e energia",()=>Diagnostic("CPU e energia",()=>Performance.Cpu(hw))),
                Design.Button("GPU e monitor",()=>Diagnostic("GPU e monitor",()=>Performance.Gpu(hw))),
                Design.Button("Memória",()=>Diagnostic("Memória",Performance.Ram)),
                Design.Button("Armazenamento",()=>Diagnostic("Armazenamento",Performance.Storage)),
                Design.Button("Rede",()=>Diagnostic("Rede",Performance.Network)),
                Design.Button("Serviços e dependências",()=>Diagnostic("Serviços",Performance.Services))));
            Sub("Latência e perda de pacotes");
            var host=SearchBox("Endereço IP do gateway ou destino autorizado");host.Text=pingHost;
            Card(host);
            Action<bool> ping=loaded=>{
                string target=host.Text.Trim();
                Work("Medir ping",async()=>{
                    if(pingHost!=target){idlePing="";loadedPing="";}pingHost=target;
                    var result=await Task.Run(()=>Performance.PingRun(target));
                    if(loaded)loadedPing=result;else idlePing=result;
                    diagnostics="Comparação de latência no mesmo destino\n\nEm repouso   "+(idlePing==""?"Aguardando":idlePing)+
                        "\nSob carga   "+(loadedPing==""?"Aguardando":loadedPing)+
                        "\n\nRepita sob uma carga de upload ou download que você controle. Aumento sustentado de latência pode indicar bufferbloat.";
                    Navigate("Diagnósticos");
                });
            };
            body.Children.Add(Toolbar(Design.Button("Medir em repouso",()=>ping(false)),Design.Button("Medir sob carga",()=>ping(true)),
                Design.Button("Configurações de rede e DNS",()=>OpenSettings("ms-settings:network-status"))));
            Sub("Controles do Windows e do driver");
            body.Children.Add(Toolbar(
                Design.Button("Taxa de atualização",()=>OpenSettings("ms-settings:display-advanced")),
                Design.Button("Rede e disco por processo",()=>RunTool("resmon.exe")),
                Design.Button("Adaptadores de rede",()=>RunTool("ncpa.cpl")),
                Design.Button("Otimização de unidades",()=>RunTool("dfrgui.exe")),
                Design.Button("Temporários e cache",()=>OpenSettings("ms-settings:storagesense")),
                Design.Button("Diagnóstico e comentários",()=>OpenSettings("ms-settings:privacy-feedback")),
                Design.Button("Estado e opções de energia",()=>RunTool("powercfg.cpl")),
                Design.Button("Power Throttling por aplicativo",()=>Diagnostic("Power Throttling",()=>Commands.Run(Path.Combine(Environment.SystemDirectory,"powercfg.exe"),"/powerthrottling list",12000))),
                Design.Button("Disponibilidade de hibernação",()=>Diagnostic("Hibernação",()=>Commands.Run(Path.Combine(Environment.SystemDirectory,"powercfg.exe"),"/a",12000))),
                Design.Button("Mouse",()=>OpenSettings("ms-settings:mousetouchpad"))));
            if(hw.Gpu.IndexOf("NVIDIA",StringComparison.OrdinalIgnoreCase)>=0)
                Card(Design.Label("Consulte Gerenciar configurações 3D → Configurações de programa no Painel NVIDIA para o perfil do jogo. Em Informações do sistema, verifique Resizable BAR. Ative Reflex no próprio jogo quando disponível.",13,Design.Muted));
            Sub("Manutenção sob confirmação");
            body.Children.Add(Toolbar(
                Design.Button("Verificar arquivos do Windows",()=>Maintenance("Verificar arquivos","sfc.exe","/verifyonly",false)),
                Design.Button("Reparar arquivos do Windows",()=>Maintenance("Reparar arquivos","sfc.exe","/scannow",true)),
                Design.Button("Reiniciar Explorer pelo Gerenciador de Tarefas",()=>RunTool("Taskmgr.exe")),
                Design.Button("Reiniciar Windows",()=>{
                    if(Confirm("Reiniciar Windows","Salve seu trabalho. Solicitar reinicialização do computador agora?"))
                        Work("Agendar reinicialização",async()=>{
                            await Task.Run((Action)booster.Restore);
                            store.Log("Reinicialização solicitada.");
                            await Task.Run(()=>Commands.Run(Path.Combine(Environment.SystemDirectory,"shutdown.exe"),"/r /t 0",12000));
                        });
                })));
            if(!string.IsNullOrEmpty(diagnostics)){Sub("Relatório");body.Children.Add(ResultBox(diagnostics));}
        }
        static void RunTool(string file)
        {using(var process=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,file)){UseShellExecute=true})){} }
        void Diagnostic(string title,Func<string> read)
        {Work(title,async()=>{diagnostics=await Task.Run(read);Navigate("Diagnósticos");});}
        void Maintenance(string title,string tool,string arguments,bool repairs)
        {
            if(!Confirm(title,repairs?"O Windows pode substituir arquivos protegidos durante o reparo. Deseja continuar?":"Solicitar verificação de integridade, em modo somente leitura?"))return;
            Work(title,async()=>{
                await Task.Run(()=>Commands.Admin("& '"+Path.Combine(Environment.SystemDirectory,tool)+"' "+arguments+"; if($LASTEXITCODE){exit $LASTEXITCODE}"));
                diagnostics=title+" • comando concluído. O Windows registra os detalhes em %WINDIR%\\Logs\\CBS\\CBS.log.";
                store.Log(diagnostics);Navigate("Diagnósticos");
            });
        }
        static TextBox ResultBox(string text)
        {
            return new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(12),
                Background=Design.Surface,Foreground=Design.Text,BorderBrush=Design.Line,MaxHeight=500,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        }
    }
}
