using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        readonly Dictionary<string,string> optimizerReports=new Dictionary<string,string>();
        void OptimizerPage(string module)
        {
            var commands=new Dictionary<string,Func<string>>{
                {"CPU Optimizer",()=>Performance.Cpu(hw)},{"GPU Optimizer",()=>Performance.Gpu(hw)},
                {"RAM Optimizer",Performance.Ram},{"Network Optimizer",Performance.Network},
                {"Storage Optimizer",Performance.Storage},{"Latency Optimizer",Performance.Latency}
            };
            Heading(module,"Use os dados do Windows antes de escolher ajustes.",
                Design.Button("Coletar diagnóstico",()=>RunOptimizerReport(module,commands[module]),true));
            if(module=="Network Optimizer")
            {
                var target=SearchBox("IP para ping ou nome do host para DNS");
                body.Children.Add(target);Design.Gap(body,6);
                body.Children.Add(Toolbar(
                    Design.Button("Medir ping e jitter",()=>{var host=target.Text;RunOptimizerReport(module,()=>Performance.PingRun(host));}),
                    Design.Button("Testar DNS",()=>{var host=target.Text;RunOptimizerReport(module,()=>Performance.DnsLookup(host));}),
                    Design.Button("Comparar sob carga",()=>Navigate("Diagnósticos")),
                    Design.Button("Monitor de Recursos",()=>RunTool("resmon.exe"))));
            }
            if(module=="GPU Optimizer")
                body.Children.Add(Toolbar(
                    Design.Button("Preferências gráficas e VRR",()=>OpenSettings("ms-settings:display-advancedgraphics")),
                    Design.Button("Taxa de atualização",()=>OpenSettings("ms-settings:display-advanced")),
                    Design.Button("HAGS, captura e Modo de Jogo",()=>Navigate("Gaming Tweaks"))));
            if(module=="Storage Optimizer")
                body.Children.Add(Toolbar(
                    Design.Button("Revisar arquivos temporários",()=>OpenSettings("ms-settings:storagesense")),
                    Design.Button("Otimizar Unidades do Windows",()=>RunTool("dfrgui.exe")),
                    Design.Button("Localizar arquivos grandes",()=>{
                        var folder=new Microsoft.Win32.OpenFolderDialog{Title="Escolher a pasta para analisar"};
                        if(folder.ShowDialog(this)==true)
                        {
                            string selected=folder.FolderName;
                            RunOptimizerReport(module,()=>StorageInventory.LargeFiles(selected,30000));
                        }
                    }),
                    Design.Button("Discos dos jogos cadastrados",()=>{
                        string[] games=prefs.Games.Select(g=>g.Path).ToArray();
                        RunOptimizerReport(module,()=>GameDisks(games));
                    })));
            if(module=="CPU Optimizer")body.Children.Add(Toolbar(Design.Button("Planos de energia",()=>RunTool("powercfg.cpl")),
                Design.Button("Prioridade e afinidade por jogo",()=>Navigate("Game Booster"))));
            if(module=="Latency Optimizer")
                body.Children.Add(Toolbar(Design.Button("Medir frametime",()=>Navigate("Benchmark")),
                    Design.Button("Medições de rede",()=>Navigate("Network Optimizer"))));
            string result;
            if(optimizerReports.TryGetValue(module,out result))body.Children.Add(ResultBox(result));
        }
        static string GameDisks(IEnumerable<string> files)
        {
            var rows=new List<string>();
            foreach(var path in files)
            {
                try
                {
                    var root=Path.GetPathRoot(path);
                    var drive=new DriveInfo(root);
                    if(!drive.IsReady)continue;
                    rows.Add(Path.GetFileNameWithoutExtension(path)+" • "+root+" • "+Performance.Numeric(drive.AvailableFreeSpace/1073741824d)+" GiB disponíveis");
                }
                catch(Exception){}
            }
            return rows.Count==0?"Nenhum volume de jogo cadastrado foi encontrado.":string.Join("\n",rows);
        }
        void RunOptimizerReport(string module,Func<string> read)
        {
            Work("Diagnóstico local",async()=>{optimizerReports[module]=await Task.Run(read);Navigate(module);});
        }

        void SmartPcPage()
        {
            Heading("Diagnóstico do PC","Verifique o hardware e as condições de uso deste computador.",
                Design.Button("Analisar PC",()=>RunOptimizerReport("Diagnóstico do PC",()=>Performance.Overview(hw)),true));
            var summary=Design.Stack();
            HardwareLine(summary,"CPU",hw.Cpu);HardwareLine(summary,"GPU",hw.Gpu);HardwareLine(summary,"OS",hw.Windows);
            Card(summary);
            string report;
            if(optimizerReports.TryGetValue("Diagnóstico do PC",out report))body.Children.Add(ResultBox(report));
            Sub("Detalhes por componente");
            body.Children.Add(Toolbar(Design.Button("CPU",()=>Navigate("CPU Optimizer")),Design.Button("GPU",()=>Navigate("GPU Optimizer")),
                Design.Button("RAM",()=>Navigate("RAM Optimizer")),Design.Button("Armazenamento",()=>Navigate("Storage Optimizer")),
                Design.Button("Drivers e comparações de rede",()=>Navigate("Diagnósticos")),Design.Button("Serviços e inicialização",()=>Navigate("Startup Manager"))));
        }
        void HistoryPage()
        {
            Heading("Histórico","Consulte as alterações e os resultados registrados neste computador.");
            if(engine.Journal.Count==0){Card(Design.Label("Nenhum ajuste registrado."));return;}
            body.Children.Add(ResultBox(string.Join("\n",engine.Journal.AsEnumerable().Reverse().Take(250).Select(
                c=>c.Time.ToString("g")+"   ·   "+c.Title+"   ·   "+c.Status+(c.Origin==null?"":"   ·   "+c.Origin)))));
            body.Children.Add(Design.Button("Gerenciar restauração",()=>Navigate("Restauração")));
        }
    }
}
