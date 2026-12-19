using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GameBoost
{
    public sealed class OptimizationReading
    {
        public DateTime Time {get;set;}
        public double? Cpu {get;set;}
        public double? Ram {get;set;}
        public double? Gpu {get;set;}
        public double? Disk {get;set;}
        public int Processes {get;set;}

        internal static OptimizationReading From(Sample sample)
        {
            return new OptimizationReading{Time=sample.Time,Cpu=sample.Cpu,Ram=sample.Ram,Gpu=sample.Gpu,Disk=sample.Disk,Processes=sample.Processes};
        }
    }

    public sealed class OptimizationComparison
    {
        public string Report {get;set;}
        public OptimizationReading Before {get;set;}
        public OptimizationReading After {get;set;}
    }

    public sealed partial class MainWindow
    {
        OptimizationComparison latestComparison;

        void ShowOptimizationReport()
        {
            ShowResult("Relatório de otimização",report,latestComparison==null?null:ComparisonCard(latestComparison));
        }

        void AddLatestOptimization()
        {
            if(string.IsNullOrEmpty(report))return;
            Sub("Última execução");
            if(latestComparison!=null){body.Children.Add(ComparisonCard(latestComparison));Design.Gap(body,10);}
            body.Children.Add(Design.Button("Ver relatório completo",ShowOptimizationReport));
        }

        static FrameworkElement ComparisonCard(OptimizationComparison comparison)
        {
            var before=comparison.Before;var after=comparison.After;
            var content=Design.Stack();
            content.Children.Add(Design.Label("Antes e depois",19,null,true));Design.Gap(content,3);
            content.Children.Add(Design.Label("Amostras pontuais dos sensores do Windows",12,Design.Muted));Design.Gap(content,10);
            if(before==null || after==null)return Design.Box(content,new Thickness(16));
            var legend=Design.Row();
            legend.Children.Add(Design.Label("Antes  "+before.Time.ToString("HH:mm:ss"),11,Design.Muted));Design.Gap(legend,16);
            legend.Children.Add(Design.Label("Depois  "+after.Time.ToString("HH:mm:ss"),11,Design.Red));
            content.Children.Add(legend);Design.Gap(content,9);
            AddComparison(content,"CPU",before.Cpu,after.Cpu,100,true);
            AddComparison(content,"RAM",before.Ram,after.Ram,100,true);
            AddComparison(content,"GPU",before.Gpu,after.Gpu,100,true);
            AddComparison(content,"Disco",before.Disk,after.Disk,100,true);
            AddComparison(content,"Processos",before.Processes,after.Processes,Math.Max(1,Math.Max(before.Processes,after.Processes)),false);
            return Design.Box(content,new Thickness(16));
        }

        static void AddComparison(Panel parent,string label,double? before,double? after,double scale,bool percent)
        {
            var row=Design.Columns(78,-1,12,-1);
            Design.Put(row,Design.Label(label,12,null,true),0);
            Design.Put(row,ReadingBar(before,scale,percent,Design.Muted,"Antes"),1);
            Design.Put(row,ReadingBar(after,scale,percent,Design.Red,"Depois"),3);
            row.Margin=new Thickness(0,0,0,6);parent.Children.Add(row);
        }

        static Grid ReadingBar(double? value,double scale,bool percent,Brush color,string period)
        {
            var row=Design.Columns(-1,49);
            string text=value.HasValue?value.Value.ToString(percent?"0.#'%'":"0"):"—";
            if(value.HasValue)Design.Put(row,new ProgressBar{Height=6,Maximum=scale,Value=Math.Max(0,Math.Min(scale,value.Value)),
                Foreground=color,VerticalAlignment=VerticalAlignment.Center,ToolTip=period+"  "+text},0);
            var caption=Design.Label(text,11,color,true);caption.HorizontalAlignment=HorizontalAlignment.Right;
            Design.Put(row,caption,1);return row;
        }
    }
}
