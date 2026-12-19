using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        const string ImpactRoute="Impacto dos apps",ServicesRoute="Serviços";
        ImpactSession impact;
        List<ReviewedService> reviewedServices;
        List<ProcessRow> serviceProcesses=new List<ProcessRow>();
        int servicePidFilter;
        CancellationTokenSource impactCancellation;
        bool advancedCapture;
        string impactFilter="";

        static DataGrid ReviewGrid()
        {
            return new DataGrid{Height=325,AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,
                CanUserDeleteRows=false,SelectionMode=DataGridSelectionMode.Single,HeadersVisibility=DataGridHeadersVisibility.Column,
                EnableRowVirtualization=true,EnableColumnVirtualization=true,RowHeight=31};
        }

        static void ReviewColumn(DataGrid grid,string title,string field,double width)
        {
            grid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(field){TargetNullValue="—"},
                Width=width<0?new DataGridLength(-width,DataGridLengthUnitType.Star):new DataGridLength(width),MinWidth=56});
        }

        void ImpactPage()
        {
            var duration=new ComboBox{ItemsSource=new[]{12,30,60},SelectedIndex=0,Width=70};
            var etw=new CheckBox{IsChecked=advancedCapture,Content=Design.Label("Capturar disco e rede por aplicativo (ETW)",13)};
            etw.Click+=(s,e)=>advancedCapture=etw.IsChecked==true;
            Heading("Smart Bloatware Scanner","Identifique os aplicativos e navegadores que mais ocupam recursos.",
                Design.Button("Medir agora",()=>RunImpactCapture((int)duration.SelectedItem,advancedCapture),true));
            var config=Design.Stack();
            var line=new WrapPanel();
            var interval=Design.Label("Duração em segundos",13,Design.Muted);interval.Margin=new Thickness(0,0,8,0);
            line.Children.Add(interval);line.Children.Add(duration);
            etw.Margin=new Thickness(15,4,0,4);line.Children.Add(etw);config.Children.Add(line);
            Design.Gap(config,8);
            config.Children.Add(Design.Label("A medição mantém todos os processos em execução. A captura ETW é opcional e depende da permissão da conta.",12,Design.Muted));
            Card(config);
            if(impact==null){Card(Design.Label("Comece uma medição e use o PC normalmente durante a coleta.",13,Design.Muted));return;}
            int target=prefs.ProcessTarget>=40&&prefs.ProcessTarget<=1000?prefs.ProcessTarget:90;
            var goal=SearchBox("Meta de processos entre 40 e 1000");
            goal.Width=76;goal.MinWidth=76;goal.Text=target.ToString();
            var summary=Design.Label("",14,null,true);
            summary.Text=impact.LastCount+" processos visíveis na última amostra  ·  "+impact.PeakCount+" no pico  ·  "+impact.Samples+" amostras";
            var overview=Design.Stack();overview.Children.Add(summary);Design.Gap(overview,8);
            var goalRow=Design.Row();
            goalRow.Children.Add(Design.Label("Meta de referência",12,Design.Muted));Design.Gap(goalRow,8);
            goalRow.Children.Add(goal);Design.Gap(goalRow,7);
            var goalStatus=Design.Label("",12,Design.Muted);
            Action updateGoal=()=>{
                int difference=impact.LastCount-target;
                goalStatus.Text=impact.LimitedVisibility?"Visibilidade limitada":difference>0?difference+" acima da meta":
                    difference==0?"Na meta":(-difference)+" abaixo da meta";
            };
            goalRow.Children.Add(Design.Button("Salvar",()=>{
                int value;
                if(!int.TryParse(goal.Text,out value)||value<40||value>1000){Notify("Use uma meta entre 40 e 1000.",true);return;}
                target=value;prefs.ProcessTarget=value;store.Save("perfis.json",prefs);updateGoal();
            }));
            Design.Gap(goalRow,10);goalRow.Children.Add(goalStatus);updateGoal();overview.Children.Add(goalRow);Design.Gap(overview,7);
            overview.Children.Add(Design.Label("Use a meta como referência. A quantidade, sozinha, não indica perda de desempenho.",12,Design.Muted));
            Card(overview);

            var search=SearchBox("Nome do aplicativo ou do navegador");search.Text=impactFilter;
            var filter=new ComboBox{ItemsSource=new[]{"Todos","Navegadores","Pode pedir fechamento","Em execução","Sinais para revisar"},SelectedIndex=0};
            var controls=Design.Columns(-1,10,192);
            Design.Put(controls,search,0);Design.Put(controls,filter,2);body.Children.Add(controls);Design.Gap(body,9);
            var grid=ReviewGrid();
            ReviewColumn(grid,"Aplicativo","Name",-1);ReviewColumn(grid,"Agora","Now",66);ReviewColumn(grid,"Pico de processos","PeakCount",104);
            ReviewColumn(grid,"CPU pico %","PeakCpu",78);ReviewColumn(grid,"RAM pico MiB","PeakRam",91);
            ReviewColumn(grid,"I/O geral MiB/s","PeakIo",102);ReviewColumn(grid,"TCP conexões","PeakTcp",104);
            if(impact.TraceStatus!=null){ReviewColumn(grid,"Disco MiB","DiskMiB",87);ReviewColumn(grid,"Rede MiB","NetworkMiB",87);}
            ReviewColumn(grid,"Revisão","Advice",234);
            body.Children.Add(grid);Design.Gap(body,8);
            body.Children.Add(Design.Label(impact.TraceStatus??"I/O geral reúne leituras e escritas. TCP mostra conexões simultâneas. Ative ETW para medir disco e rede em MiB.",
                12,Design.Muted));
            Design.Gap(body,11);
            var details=Design.Stack();var description=Design.Label("Selecione um aplicativo para ver a origem e o horário dos picos.",13,Design.Muted);
            details.Children.Add(description);Design.Gap(details,8);
            var closingTargets=new ComboBox{MinWidth=106,DisplayMemberPath="Pid"};
            var close=Design.Button("Pedir fechamento da janela",()=>AskToCloseReviewedProcess(closingTargets.SelectedItem as ProcessRow));
            var explain=Design.Button("O que este processo faz?",()=>ShowProcessExplanation(closingTargets.SelectedItem as ProcessRow));
            var actions=new WrapPanel();
            var pidLabel=Design.Label("PID da janela",12,Design.Muted);pidLabel.Margin=new Thickness(0,0,8,0);
            actions.Children.Add(pidLabel);actions.Children.Add(closingTargets);explain.Margin=new Thickness(8,0,0,0);actions.Children.Add(explain);
            close.Margin=new Thickness(8,0,0,0);actions.Children.Add(close);
            closingTargets.SelectionChanged+=(s,e)=>{
                var process=closingTargets.SelectedItem as ProcessRow;
                close.IsEnabled=process!=null&&process.CanAskToClose;
            };
            var background=Design.Button("Revisar ajustes de execução em segundo plano",()=>OpenTweakCategory("Privacidade e segundo plano"));
            background.Margin=new Thickness(0,7,0,0);
            details.Children.Add(actions);details.Children.Add(background);Card(details);
            Action refreshSelection=()=>{
                var item=grid.SelectedItem as AppImpact;
                var candidates=item==null?new List<ProcessRow>():item.Current.OrderByDescending(process=>process.CanAskToClose).ToList();
                closingTargets.ItemsSource=candidates;closingTargets.SelectedIndex=candidates.Count==0?-1:0;
                actions.Visibility=candidates.Count==0?Visibility.Collapsed:Visibility.Visible;
                background.Visibility=item!=null&&item.Browser?Visibility.Visible:Visibility.Collapsed;
                if(item==null){description.Text="Selecione um aplicativo para ver a origem e o horário dos picos.";return;}
                var row=item.Current.FirstOrDefault();
                description.Text=item.Name+"  ·  "+item.Advice+"\n"+(row==null?item.Key:row.Path??"Caminho inacessível")+
                    "\n"+string.Join("   ·   ",new[]{Peak("CPU",item.CpuTime),Peak("RAM",item.RamTime),Peak("I/O geral",item.IoTime),
                        Peak("Disco",item.DiskTime),Peak("Rede",item.NetworkTime)}.Where(value=>value!=null));
            };
            grid.SelectionChanged+=(s,e)=>refreshSelection();
            Action filterApps=()=>{
                impactFilter=search.Text;
                grid.ItemsSource=impact.Apps.Where(app=>(app.Name+" "+app.Key).IndexOf(impactFilter.Trim(),StringComparison.OrdinalIgnoreCase)>=0&&
                    (filter.SelectedIndex==0||filter.SelectedIndex==1&&app.Browser||filter.SelectedIndex==2&&app.Current.Any(row=>row.CanAskToClose)||
                        filter.SelectedIndex==3&&app.Now>0||filter.SelectedIndex==4&&app.Current.Any(row=>ProcessExplanation.Finding(row)!=null))).ToList();
                grid.SelectedIndex=grid.Items.Count>0?0:-1;
                refreshSelection();
            };
            search.TextChanged+=(s,e)=>filterApps();filter.SelectionChanged+=(s,e)=>filterApps();filterApps();
        }

        static string Peak(string name,DateTime? time)
        {
            return time.HasValue?name+" "+time.Value.ToString("HH:mm:ss"):null;
        }

        void RunImpactCapture(int seconds,bool trace)
        {
            Work("Medição de aplicativos",async()=>{
                using(var cancellation=new CancellationTokenSource())
                {
                    impactCancellation=cancellation;
                    var panel=Design.Stack();panel.Margin=new Thickness(20);
                    panel.Children.Add(Design.Label("Medindo por até "+seconds+" segundos",18,null,true));Design.Gap(panel,9);
                    panel.Children.Add(Design.Label("Você pode usar outros aplicativos enquanto a captura está em andamento.",13,Design.Muted));Design.Gap(panel,11);
                    panel.Children.Add(Design.Button("Cancelar medição",()=>cancellation.Cancel()));
                    var dialog=Design.Dialog(this,"Captura de consumo",panel,465);
                    bool finished=false;
                    dialog.Closing+=(s,e)=>{if(!finished){e.Cancel=true;cancellation.Cancel();}};
                    dialog.Show();
                    try
                    {
                        impact=await Task.Run(()=>ImpactSession.Capture(seconds,trace,cancellation.Token));
                        Navigate(ImpactRoute);
                    }
                    finally{finished=true;impactCancellation=null;dialog.Close();}
                }
            });
        }

        void AskToCloseReviewedProcess(ProcessRow row)
        {
            if(row==null)return;
            if(!row.CanAskToClose){Notify(ProcessExplanation.Action(row),true);return;}
            if(!Confirm("Pedir fechamento de "+row.Name,
                ProcessExplanation.Purpose(row)+"\n\nPID "+row.Pid+"  ·  "+row.Path+
                "\n\nO aplicativo poderá pedir para salvar dados ou ficar na bandeja. Deseja enviar o pedido de fechamento da janela?"))return;
            var destination=page;
            Work("Fechamento autorizado",async()=>{
                var result=await Task.Run(()=>{
                    var snapshot=System.Diagnostics.Process.GetProcesses();
                    int count=snapshot.Count(process=>process.Id>0);
                    foreach(var process in snapshot)process.Dispose();
                    return Tuple.Create(count,ProcessService.Close(row,true));
                });
                impact=await Task.Run(()=>ImpactSession.Capture(2,false,CancellationToken.None));
                Navigate(destination);
                ShowResult("Pedido de fechamento",(result.Item2?"O processo selecionado foi encerrado.":"Pedido enviado. O aplicativo pode estar aguardando confirmação ou na bandeja.")+
                    "\n\nProcessos observados  "+result.Item1+" → "+impact.LastCount);
            });
        }

        void ReadServiceSnapshot(string destination)
        {
            Work("Consulta de serviços",async()=>{
                var snapshot=await Task.Run(()=>{
                    var processes=new ProcessService();
                    processes.Read();Thread.Sleep(1100);
                    var sample=processes.Read();
                    return Tuple.Create(sample,ServiceReview.Read(sample));
                });
                serviceProcesses=snapshot.Item1;
                reviewedServices=snapshot.Item2;
                Navigate(destination);
            });
        }

        void ServicesPage()
        {
            Heading("Gerenciador de serviços","Veja o estado, as dependências e o consumo do processo que hospeda cada serviço.",
                Design.Button("Consultar serviços",()=>ReadServiceSnapshot(ServicesRoute),true));
            body.Children.Add(Toolbar(Design.Button("Svchost Analyzer",()=>{
                if(reviewedServices==null)ReadServiceSnapshot(SvchostRoute);
                else Navigate(SvchostRoute);
            })));
            if(runningServiceTrials.Count>0)
                Card(Design.Label(runningServiceTrials.Count+" teste(s) temporário(s) em andamento. A restauração fica disponível no histórico.",13,Design.Gold));
            if(reviewedServices==null){Card(Design.Label("Consulte o inventário para começar. A leitura não altera serviços.",13,Design.Muted));return;}
            if(reviewedServices.Count==0 || reviewedServices.All(service=>service.State=="Não consultado"))
                Card(Design.Label("O Windows restringiu a leitura ao vivo. O inventário mostra somente configurações disponíveis no Registro.",13,Design.Gold));
            var search=SearchBox("Nome ou serviço");var filters=new ComboBox{ItemsSource=new[]{"Todos","Em execução","Opções reversíveis"},SelectedIndex=0};
            var controls=Design.Columns(-1,10,188);
            Design.Put(controls,search,0);Design.Put(controls,filters,2);body.Children.Add(controls);Design.Gap(body,9);
            var pidScope=Design.Row();
            var scope=Design.Label("",12,Design.Muted);pidScope.Children.Add(scope);Design.Gap(pidScope,8);
            Action filter=null;
            pidScope.Children.Add(Design.Button("Mostrar todos os PIDs",()=>{servicePidFilter=0;filter();}));
            body.Children.Add(pidScope);
            var grid=ReviewGrid();
            ReviewColumn(grid,"Serviço","Display",-1);ReviewColumn(grid,"Estado","State",96);ReviewColumn(grid,"Inicialização","Startup",104);
            ReviewColumn(grid,"PID","Pid",66);ReviewColumn(grid,"Visíveis no PID","Hosted",94);
            ReviewColumn(grid,"CPU do PID %","HostCpu",94);ReviewColumn(grid,"RAM do PID MiB","HostRam",99);
            ReviewColumn(grid,"Revisão","Review",155);
            body.Children.Add(grid);Design.Gap(body,8);
            body.Children.Add(Design.Label("Serviços no mesmo PID exibem o consumo do grupo. Some cada PID apenas uma vez.",12,Design.Muted));
            var details=Design.Label("",13);
            var disable=Design.Button("Desativar inicialização",()=>{
                var selected=grid.SelectedItem as ReviewedService;
                if(selected==null||!selected.CanDisable)return;
                var option=catalog.FirstOrDefault(item=>string.Equals(item.Id,"service."+selected.Name,StringComparison.OrdinalIgnoreCase)&&item.Severity=="Condicional");
                if(option==null){Notify("O ajuste ficou indisponível.",true);return;}
                if(Confirm("Desativar "+selected.Display,selected.Effect+
                    "\n\nA mudança vale para próximas inicializações. O serviço atual permanece na sessão e o valor anterior será registrado em Restauração."))
                    ApplyOptions(new List<Option>{option},false,ServicesRoute,()=>{reviewedServices=null;Navigate(ServicesRoute);});
            });
            var restore=Design.Button("Restaurar inicialização",()=>{
                var selected=grid.SelectedItem as ReviewedService;
                if(selected==null)return;
                var backup=engine.Journal.LastOrDefault(change=>change.Status!="Restaurado"&&
                    string.Equals(change.Id,"service."+selected.Name,StringComparison.OrdinalIgnoreCase));
                if(backup!=null)Undo(new List<Change>{backup},false,()=>{reviewedServices=null;Navigate(ServicesRoute);});
            });
            var temporary=Design.Button("Testar por "+ServiceTrial.Minutes+" min",()=>{
                var selected=grid.SelectedItem as ReviewedService;
                if(selected==null||!selected.CanDisable)return;
                var option=catalog.FirstOrDefault(item=>string.Equals(item.Id,"service."+selected.Name,StringComparison.OrdinalIgnoreCase)&&item.Severity=="Condicional");
                if(option!=null)BeginServiceTrial(selected,option);
            });
            var serviceCard=Design.Stack();serviceCard.Children.Add(details);Design.Gap(serviceCard,8);serviceCard.Children.Add(Toolbar(disable,temporary,restore));
            Card(serviceCard);
            Action show=()=>{
                var service=grid.SelectedItem as ReviewedService;
                string id=service==null?null:"service."+service.Name;
                details.Text=service==null?"Selecione um serviço para consultar as dependências.":
                    service.Display+"  ·  "+service.Name+"\n"+service.Purpose+"\nRequer  "+service.Requires+"\nDependentes  "+service.Dependents+"\n"+service.Effect;
                restore.IsEnabled=service!=null&&engine.Journal.Any(change=>change.Status!="Restaurado"&&
                    string.Equals(change.Id,id,StringComparison.OrdinalIgnoreCase));
                temporary.IsEnabled=disable.IsEnabled=service!=null&&service.CanDisable&&!restore.IsEnabled;
            };
            grid.SelectionChanged+=(s,e)=>show();
            filter=()=>{
                scope.Text="Serviços do PID "+servicePidFilter;
                pidScope.Visibility=servicePidFilter!=0?Visibility.Visible:Visibility.Collapsed;
                grid.ItemsSource=reviewedServices.Where(item=>(item.Name+" "+item.Display).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0&&
                    (servicePidFilter==0||item.Pid==servicePidFilter)&&
                    (filters.SelectedIndex==0||filters.SelectedIndex==1&&item.State=="Em execução"||filters.SelectedIndex==2&&item.CanDisable)).ToList();
                grid.SelectedIndex=grid.Items.Count>0?0:-1;
                show();
            };
            search.TextChanged+=(s,e)=>filter();filters.SelectionChanged+=(s,e)=>filter();filter();
        }
    }
}
