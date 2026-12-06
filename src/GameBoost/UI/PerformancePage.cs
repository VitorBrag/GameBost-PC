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
                Design.Button("Abrir Gerenciador de Tarefas",()=>RunTool("Taskmgr.exe")),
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
        void BenchmarkPage()
        {
            Heading("Benchmark","Compare capturas reais do mesmo jogo e cenário. Selecione uma fase para importar ou capturar.");
            var phase=new ComboBox{ItemsSource=new[]{"Antes","Depois"},SelectedIndex=0,Width=180,HorizontalAlignment=HorizontalAlignment.Left};
            body.Children.Add(phase);Design.Gap(body,9);
            var input=SearchBox("PID do jogo mostrado no Gerenciador de Processos");
            var grid=Design.Columns(115,-1);Design.Put(grid,Design.Label("PID do jogo",12,Design.Muted),0);Design.Put(grid,input,1);body.Children.Add(grid);Design.Gap(body,7);
            body.Children.Add(Toolbar(
                Design.Button("Importar CSV do PresentMon",()=>{
                    var dialog=new OpenFileDialog{Filter="Capturas CSV (*.csv)|*.csv",CheckFileExists=true};
                    if(dialog.ShowDialog()!=true)return;
                    string label=(string)phase.SelectedItem;
                    Work("Importar captura",async()=>{var parsed=await Task.Run(()=>FrameCapture.Parse(dialog.FileName,label));SaveBenchmark(parsed);});
                },true),
                Design.Button("Capturar 20 segundos",()=>{
                    int pid;
                    if(!int.TryParse(input.Text,out pid)||pid<=0){MessageBox.Show("Informe o PID do jogo em execução.");return;}
                    var tool=PickExe();if(tool==null)return;
                    string label=(string)phase.SelectedItem;
                    Work("Capturar com PresentMon",async()=>{var captured=await Task.Run(()=>FrameCapture.Capture(tool,pid,label));SaveBenchmark(captured);});
                })));
            var before=store.Read<FrameResult>("benchmark-antes.json",()=>null);
            var after=store.Read<FrameResult>("benchmark-depois.json",()=>null);
            if(before!=null)Card(Design.Label(before.ToString()));
            if(after!=null)Card(Design.Label(after.ToString()));
            if(before!=null&&after!=null)
                Card(Design.Label("Variação do FPS médio   "+((after.Average/before.Average)-1).ToString("+0.0%;−0.0%;0.0%")+
                    "\nVariação de frametime P99   "+(after.P99-before.P99).ToString("+0.00;−0.00;0.00")+" ms",15));
            if(before==null&&after==null)Card(Design.Label("Nenhuma captura salva. O CSV deve conter FrameTime ou MsBetweenPresents. A interface usa o fluxo com mais amostras e calcula os lows pela média dos frames mais lentos.",13,Design.Muted));
        }
        void SaveBenchmark(FrameResult result)
        {store.Save(result.Label=="Antes"?"benchmark-antes.json":"benchmark-depois.json",result);Navigate("Benchmark");}
    }
}
