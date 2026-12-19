using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        CancellationTokenSource captureCancellation;
        sealed class CaptureTarget
        {
            public int Pid;
            public long Start;
            public string Caption {get;set;}
        }
        static List<CaptureTarget> CaptureTargets()
        {
            var found=new List<CaptureTarget>();
            foreach(var p in Process.GetProcesses())
            using(p)
            try
            {
                if(p.MainWindowHandle!=IntPtr.Zero)
                    found.Add(new CaptureTarget{Pid=p.Id,Start=p.StartTime.ToUniversalTime().Ticks,Caption=p.ProcessName+"  ·  PID "+p.Id});
            }catch(SystemException){}
            return found.OrderBy(p=>p.Caption).ToList();
        }
        List<FrameResult> BenchmarkHistory()
        {
            return store.Read("benchmark-historico.json",()=>{
                return new[]{store.Read<FrameResult>("benchmark-antes.json",()=>null),
                    store.Read<FrameResult>("benchmark-depois.json",()=>null)}.Where(r=>r!=null).ToList();
            });
        }
        void BenchmarkPage()
        {
            Heading("Benchmark","Capture dados do PresentMon ou importe um CSV. Use o mesmo cenário para comparar.");
            var phase=new ComboBox{ItemsSource=new[]{"Antes","Depois"},SelectedIndex=0,Width=140,ToolTip="Fase da comparação"};
            var duration=new ComboBox{ItemsSource=new[]{10,20,30,60,120,180},SelectedItem=20,Width=75,ToolTip="Duração em segundos"};
            var targets=new ComboBox{DisplayMemberPath="Caption",Width=255,ToolTip="Janela do jogo em execução"};
            var controls=Design.Row();
            controls.Children.Add(phase);Design.Gap(controls,8);controls.Children.Add(targets);Design.Gap(controls,8);
            controls.Children.Add(duration);Design.Gap(controls,5);controls.Children.Add(Design.Label("segundos",12,Design.Muted));
            body.Children.Add(controls);Design.Gap(body,8);
            body.Children.Add(Toolbar(
                Design.Button("Buscar jogos em execução",()=>Work("Localizar janelas",async()=>{targets.ItemsSource=await Task.Run((Func<List<CaptureTarget>>)CaptureTargets);targets.SelectedIndex=0;})),
                Design.Button("Importar CSV",()=>{
                    var dialog=new OpenFileDialog{Filter="Capturas CSV (*.csv)|*.csv",CheckFileExists=true};
                    if(dialog.ShowDialog(this)!=true)return;
                    var label=(string)phase.SelectedItem;
                    Work("Importar captura",async()=>SaveBenchmark(await Task.Run(()=>FrameCapture.Parse(dialog.FileName,label))));
                }),
                Design.Button("Iniciar captura",()=>{
                    var target=targets.SelectedItem as CaptureTarget;
                    if(target==null){MessageBox.Show(this,"Busque as janelas e selecione o jogo.","Benchmark");return;}
                    string tool=PickExe();
                    if(tool!=null)StartCapture(tool,target,(string)phase.SelectedItem,(int)duration.SelectedItem);
                },true)));
            var results=BenchmarkHistory();
            if(results.Count==0){Card(Design.Label("Importe uma captura com FrameTime ou MsBetweenPresents para preencher o histórico.",13,Design.Muted));return;}
            var before=new ComboBox{ItemsSource=results,DisplayMemberPath="Stream",MinWidth=320};
            var after=new ComboBox{ItemsSource=results,DisplayMemberPath="Stream",MinWidth=320};
            before.SelectedItem=results.LastOrDefault(r=>r.Label=="Antes")??results[0];
            after.SelectedItem=results.LastOrDefault(r=>r.Label=="Depois");
            var labels=Design.Columns(-1,12,-1);
            var first=Design.Stack();first.Children.Add(Design.Label("Referência",12,Design.Muted));first.Children.Add(before);
            var second=Design.Stack();second.Children.Add(Design.Label("Comparar com",12,Design.Muted));second.Children.Add(after);
            Design.Put(labels,first,0);Design.Put(labels,second,2);body.Children.Add(labels);Design.Gap(body,9);
            var plots=Design.Stack();
            Action render=()=>{
                plots.Children.Clear();
                var original=before.SelectedItem as FrameResult;
                var candidate=after.SelectedItem as FrameResult;
                if(original!=null)plots.Children.Add(CaptureCard(original));
                if(candidate!=null&&candidate!=original)plots.Children.Add(CaptureCard(candidate));
                if(original!=null&&candidate!=null&&candidate!=original)
                {
                    if(!original.Comparable(candidate))
                        plots.Children.Add(Design.Label("Selecione capturas do mesmo executável e da mesma métrica de frametime.",13,Design.Muted));
                    else
                    {
                        var delta=(candidate.Average/original.Average)-1;
                        var tail=candidate.P99-original.P99;
                        plots.Children.Add(Design.Label("FPS médio "+delta.ToString("+0.0%;−0.0%;0.0%")+
                            "   ·   Δ P99 "+tail.ToString("+0.00;−0.00;0.00")+" ms"+
                            (delta<0||tail>0?"   ·   Piora observada nesta comparação.":""),
                            14,Design.Muted));
                    }
                }
            };
            before.SelectionChanged+=(s,e)=>render();after.SelectionChanged+=(s,e)=>render();
            body.Children.Add(Toolbar(Design.Button("Exportar histórico",()=>ExportBenchmarks(results))));
            body.Children.Add(plots);render();
        }
        void StartCapture(string tool,CaptureTarget target,string label,int seconds)
        {
            Work("Capturar com PresentMon",async()=>{
                using(var cancellation=new CancellationTokenSource())
                {
                    captureCancellation=cancellation;
                    var panel=Design.Stack();
                    panel.Children.Add(Design.Label(target.Caption,17,null,true));Design.Gap(panel,12);
                    var progressBar=new ProgressBar{Height=12,Minimum=0,Maximum=seconds,Foreground=Design.Red};
                    panel.Children.Add(progressBar);Design.Gap(panel,12);
                    var stop=Design.Button("Parar captura",()=>cancellation.Cancel());
                    panel.Children.Add(stop);
                    bool finished=false;
                    var dialog=new Window{Owner=this,Title="Captura PresentMon",Width=430,Height=180,ResizeMode=ResizeMode.NoResize,
                        Background=Design.Bg,Content=Design.Box(panel,new Thickness(16)),WindowStartupLocation=WindowStartupLocation.CenterOwner};
                    dialog.Closing+=(s,e)=>{if(!finished){e.Cancel=true;cancellation.Cancel();stop.IsEnabled=false;}};
                    dialog.Show();
                    try
                    {
                        var progress=new Progress<int>(value=>progressBar.Value=value);
                        var result=await Task.Run(()=>{
                            using(var process=Process.GetProcessById(target.Pid))
                                if(process.StartTime.ToUniversalTime().Ticks!=target.Start)throw new InvalidOperationException("O processo do jogo mudou. Atualize a lista.");
                            return FrameCapture.Capture(tool,target.Pid,label,seconds,cancellation.Token,progress);
                        });
                        SaveBenchmark(result);
                    }
                    finally{finished=true;dialog.Close();captureCancellation=null;}
                }
            });
        }
        FrameworkElement CaptureCard(FrameResult result)
        {
            var panel=Design.Stack();
            panel.Children.Add(Design.Label((result.Captured==default(DateTime)?"Captura anterior":result.Captured.ToString("g"))+"\n"+result,13));
            if(result.Series!=null&&result.Series.Count>1)
            {
                double max=Math.Max(1,result.Series.Max());
                var graph=new Polyline{Stroke=Design.Red,StrokeThickness=1.8,Stretch=Stretch.Fill,Height=65,Margin=new Thickness(0,10,0,4)};
                for(int i=0;i<result.Series.Count;i++)graph.Points.Add(new Point(i,1-result.Series[i]/max));
                panel.Children.Add(graph);
                panel.Children.Add(Design.Label("Frametime por bloco   ·   pico "+max.ToString("0.00")+" ms",11,Design.Muted));
            }
            var card=Design.Box(panel,new Thickness(12));card.Margin=new Thickness(0,0,0,8);return card;
        }
        void SaveBenchmark(FrameResult result)
        {
            var history=BenchmarkHistory();history.Add(result);
            store.Save("benchmark-historico.json",history.Skip(Math.Max(0,history.Count-50)).ToList());
            if(page=="Benchmark")Navigate("Benchmark");
        }
        static string CsvCell(string value)
        {
            if(!string.IsNullOrEmpty(value)&&"=+-@\t\r".IndexOf(value[0])>=0)value="'"+value;
            return "\""+(value??"").Replace("\"","\"\"")+"\"";
        }
        void ExportBenchmarks(List<FrameResult> results)
        {
            var dialog=new SaveFileDialog{Filter="Relatório CSV (*.csv)|*.csv|Histórico JSON (*.json)|*.json",FileName="gameboost-benchmark",AddExtension=true};
            if(dialog.ShowDialog(this)!=true)return;
            if(dialog.FilterIndex==2)
            {
                using(var stream=File.Create(dialog.FileName))
                    new DataContractJsonSerializer(typeof(List<FrameResult>)).WriteObject(stream,results);
                return;
            }
            using(var output=new StreamWriter(dialog.FileName))
            {
                output.WriteLine("data,fase,aplicativo,amostras,fps_medio,low1,low01,p99_ms,gpu_busy_ms");
                foreach(var result in results)
                    output.WriteLine(string.Join(",",CsvCell(result.Captured.ToString("o")),CsvCell(result.Label),CsvCell(result.Application),result.Frames.ToString(),
                        result.Average.ToString("F2",CultureInfo.InvariantCulture),result.Low1.ToString("F2",CultureInfo.InvariantCulture),
                        result.Low01.ToString("F2",CultureInfo.InvariantCulture),result.P99.ToString("F2",CultureInfo.InvariantCulture),
                        result.GpuBusyMs.HasValue?result.GpuBusyMs.Value.ToString("F2",CultureInfo.InvariantCulture):""));
            }
        }
    }
}
