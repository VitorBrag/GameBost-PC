using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        const string SvchostRoute="Svchost Analyzer";

        void SvchostPage()
        {
            Heading("Svchost Analyzer","Veja os serviços e o consumo de cada processo anfitrião do Windows.",
                Design.Button("Atualizar análise",()=>ReadServiceSnapshot(SvchostRoute),true));
            body.Children.Add(Toolbar(Design.Button("Todos os serviços",()=>{servicePidFilter=0;Navigate(ServicesRoute);})));
            if(reviewedServices==null){Card(Design.Label("Atualize a análise para consultar o Windows.",13,Design.Muted));return;}
            var groups=SvchostAnalysis.Build(serviceProcesses,reviewedServices);
            if(groups.Count==0)
            {
                Card(Design.Label("O Windows não disponibilizou processos svchost identificáveis nesta leitura.",13,Design.Muted));
                return;
            }
            var grid=ReviewGrid();
            ReviewColumn(grid,"PID","Pid",76);ReviewColumn(grid,"Serviços visíveis","Count",116);
            ReviewColumn(grid,"CPU %","Cpu",88);ReviewColumn(grid,"RAM MiB","Ram",92);ReviewColumn(grid,"Identidade","Identity",-1);
            var findings=new CheckBox{Content=Design.Label("Exibir somente divergências de caminho",13)};
            findings.Margin=new Thickness(0,1,0,9);body.Children.Add(findings);
            grid.ItemsSource=groups;body.Children.Add(grid);Design.Gap(body,9);
            findings.Click+=(s,e)=>{
                grid.ItemsSource=findings.IsChecked==true?groups.Where(group=>!string.IsNullOrEmpty(group.Path)&&
                    !ProcessExplanation.HasStandardHostPath(group.Path)).ToList():groups;
                grid.SelectedIndex=grid.Items.Count>0?0:-1;
            };
            body.Children.Add(Design.Label("CPU e RAM são medidos por PID. Quando há vários serviços no mesmo processo, o consumo é compartilhado.",12,Design.Muted));
            Design.Gap(body,10);
            var detail=Design.Stack();var identity=Design.Label("",13,null,true);detail.Children.Add(identity);
            var services=Design.Label("",13,Design.Muted);Design.Gap(detail,7);detail.Children.Add(services);Design.Gap(detail,8);
            var open=Design.Button("Revisar serviços deste PID",()=>{
                var selection=grid.SelectedItem as SvchostGroup;
                if(selection==null||selection.Count==0)return;
                servicePidFilter=selection.Pid;Navigate(ServicesRoute);
            });
            var inspect=Design.Button("Verificar arquivo em Segurança",()=>{
                var selection=grid.SelectedItem as SvchostGroup;
                if(selection!=null&&!string.IsNullOrEmpty(selection.Path))InspectFile(selection.Path);
            });
            detail.Children.Add(Toolbar(open,inspect));Card(detail);
            Action show=()=>{
                var selection=grid.SelectedItem as SvchostGroup;
                open.IsEnabled=selection!=null&&selection.Count>0;
                inspect.IsEnabled=selection!=null&&!string.IsNullOrEmpty(selection.Path);
                identity.Text=selection==null?"Selecione um PID":selection.Identity+"   ·   "+(selection.Path??"Caminho indisponível");
                services.Text=selection==null?"":selection.Count==0?
                    "Nenhum serviço pôde ser atribuído a este PID com as permissões atuais.":
                    string.Join("\n",selection.Services.Select(item=>item.Display+" ("+item.Name+")  ·  "+item.Review+"\n"+item.Purpose));
            };
            grid.SelectionChanged+=(s,e)=>show();grid.SelectedIndex=0;show();
        }
    }
}
