using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        static string PickExe()
        {
            var dialog=new OpenFileDialog {Title="Selecionar executável local",Filter="Aplicativos Windows (*.exe)|*.exe",CheckFileExists=true};
            if(dialog.ShowDialog()!=true)return null;
            if(!Trust.Local(dialog.FileName)){MessageBox.Show("Selecione um executável em disco local.");return null;}
            return Path.GetFullPath(dialog.FileName);
        }
        void ProcessesPage()
        {
            Heading("Gerenciador de processos","Inspecione o consumo, a identidade e a origem de cada processo.");
            processSummary=Design.Label("",12,Design.Muted);
            body.Children.Add(Toolbar(Design.Button(groupProcesses?"Ver processos individuais":"Agrupar por aplicativo",()=>{
                groupProcesses=!groupProcesses;Navigate("Processos");
            }),Design.Button("Ver detalhes e ícone",ProcessDetails),Design.Button("Medir impacto dos apps",()=>Navigate(ImpactRoute))));
            body.Children.Add(processSummary);Design.Gap(body,8);
            var controls=Design.Columns(-1,12,145,8,130);
            var search=new TextBox{Text=processFilter,Background=Design.Surface,Foreground=Design.Text,CaretBrush=Design.Text,Padding=new Thickness(8),
                BorderBrush=Design.Line,ToolTip="Filtrar por nome, fabricante, classificação ou PID"};
            search.TextChanged+=(s,e)=>{processFilter=search.Text;FilterProcesses();};
            Design.Put(controls,search,0);Design.Put(controls,Design.Button("Inspecionar arquivo",InspectProcess),2);
            Design.Put(controls,Design.Button("Pedir fechamento",CloseProcess),4);
            body.Children.Add(Design.Label("Filtrar processos",12,Design.Muted));Design.Gap(body,4);body.Children.Add(controls);Design.Gap(body,10);
            processGrid=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,
                HeadersVisibility=DataGridHeadersVisibility.Column,SelectionMode=DataGridSelectionMode.Single,
                Background=Design.Surface,RowBackground=Design.Surface,AlternatingRowBackground=Design.B("#1F2025"),Foreground=Design.Text,
                BorderBrush=Design.Line,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,HorizontalGridLinesBrush=Design.Line,RowHeight=31,
                EnableRowVirtualization=true,EnableColumnVirtualization=true,Height=Math.Max(320,ActualHeight-312)};
            var header=new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));
            header.Setters.Add(new Setter(Control.BackgroundProperty,Design.Soft));header.Setters.Add(new Setter(Control.ForegroundProperty,Design.Muted));
            header.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(5,8,5,8)));processGrid.ColumnHeaderStyle=header;
            AddColumn(groupProcesses?"Aplicativo":"Processo","Name",160);
            AddColumn(groupProcesses?"Qtd.":"PID",groupProcesses?"Count":"Pid",60);
            AddColumn("CPU %","Cpu",65);AddColumn("RAM MiB","Ram",82);AddColumn("Classificação","Category",153);
            if(!groupProcesses)
            {
                AddColumn("GPU %","Gpu",64);AddColumn("I/O MiB/s","IoMiB",85);AddColumn("TCP","Tcp",57);AddColumn("Threads","Threads",70);
                AddColumn("Prioridade","Priority",100);AddColumn("Afinidade","Affinity",105);
                AddColumn("Fabricante","Vendor",150);AddColumn("Executável","Path",320);
            }
            body.Children.Add(processGrid);FilterProcesses();
        }
        void AddColumn(string title,string field,double width)
        {processGrid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(field){TargetNullValue="—"},Width=width});}
        void FilterProcesses()
        {
            if(processGrid==null)return;
            var selected=processGrid.SelectedItem as ProcessRow;
            var selectedGroup=processGrid.SelectedItem as ProcessGroup;
            var list=rows.Where(r=>string.IsNullOrWhiteSpace(processFilter)||(r.Name+" "+r.Pid+" "+r.Category+" "+r.Vendor).IndexOf(processFilter,StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(r=>r.Ram).ToList();
            processSummary.Text=list.Count+" processos   ·   "+ProcessGroup.Build(list).Count+" grupos   ·   I/O total por processo   ·   TCP estabelecido";
            if(groupProcesses)
            {
                var groups=ProcessGroup.Build(list);processGrid.ItemsSource=groups;
                if(selectedGroup!=null)processGrid.SelectedItem=groups.FirstOrDefault(g=>g.Key==selectedGroup.Key);
                return;
            }
            processGrid.ItemsSource=list;if(selected!=null)processGrid.SelectedItem=list.FirstOrDefault(r=>r.Pid==selected.Pid&&r.Birth==selected.Birth);
        }
        void InspectProcess()
        {
            var row=processGrid.SelectedItem as ProcessRow;
            if(row==null||row.Path==null){MessageBox.Show("Selecione um processo com executável acessível.");return;}
            InspectFile(row.Path);
        }
        void CloseProcess()
        {
            var row=processGrid.SelectedItem as ProcessRow;
            if(row==null){Notify("Use processos individuais e selecione a janela do aplicativo.",true);return;}
            AskToCloseReviewedProcess(row);
        }
        void InspectFile(string path)
        {Work("Verificação local",async()=>{scanResult=await Task.Run(()=>Scanner.Inspect(path));Navigate("Segurança");});}
        void SecurityPage()
        {
            Heading("Segurança","Verifique arquivos, assinaturas e mecanismos de inicialização do Windows.");
            Feature("Executáveis em execução","Revisa caminhos temporários e divergências de assinatura. Arquivos sinalizados recebem um hash para investigação.","Analisar processos",()=>Work("Análise de executáveis",async()=>{scanResult=await Task.Run((Func<string>)Scanner.Running);Navigate(page);}));
            Feature("Inspeção de executável","Calcula SHA-256, valida a assinatura com a confiança local e sinaliza execução em pasta temporária.","Selecionar arquivo",()=>{var path=PickExe();if(path!=null)InspectFile(path);});
            Feature("Inicialização e persistência","Lista entradas Run e RunOnce, pastas de inicialização, serviços automáticos e ações de tarefas habilitadas.","Analisar sistema",()=>Work("Inventário de persistência",async()=>{scanResult=await Task.Run((Func<string>)Scanner.Persistence);Navigate(page);}));
            Feature("Microsoft Defender","Solicita uma varredura personalizada do arquivo com remediação desabilitada nesta verificação.","Verificar arquivo",()=>{
                var path=PickExe();if(path==null || !Confirm("Microsoft Defender","Verificar este arquivo?\n\n"+path))return;
                Work("Verificação pelo Defender",async()=>{scanResult=await Task.Run(()=>Scanner.Defender(path));if(string.IsNullOrWhiteSpace(scanResult))scanResult="Microsoft Defender concluiu a varredura com código 0.";Navigate(page);});
            });
            if(scanResult!="")
            {
                Sub("Resultado da análise");body.Children.Add(new TextBox{Text=scanResult,IsReadOnly=true,Background=Design.Surface,Foreground=Design.Text,
                    Padding=new Thickness(12),BorderBrush=Design.Line,TextWrapping=TextWrapping.Wrap,MaxHeight=340,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            }
        }
        void Feature(string title,string desc,string action,Action click)
        {
            var g=Design.Columns(-1,16,158);var p=Design.Stack();p.Children.Add(Design.Label(title,16,null,true));Design.Gap(p,3);
            p.Children.Add(Design.Label(desc,13,Design.Muted));Design.Put(g,p,0);var b=Design.Button(action,click);
            b.VerticalAlignment=VerticalAlignment.Center;b.HorizontalAlignment=HorizontalAlignment.Right;Design.Put(g,b,2);Card(g);
        }
        void BoosterPage()
        {
            Heading("Ultra Gaming","Associe um perfil de sessão ao executável de cada jogo.",Design.Button("Adicionar jogo",()=>RegisterGame(PickExe()),true));
            BoosterControls();
            GameLibraryPanel();
            var active=Design.Stack();active.Children.Add(Design.Label("JOGOS EM EXECUÇÃO",11,Design.Muted,true));Design.Gap(active,5);
            gameText=Design.Label(booster.Detected,18,null,true);active.Children.Add(gameText);Card(active);
            Sub("Perfis por jogo");
            if(prefs.Games.Count==0)Card(Design.Label("Adicione um jogo para configurar as ações da sessão. Jogos nas bibliotecas Steam e Epic também podem aparecer na detecção automática.",13,Design.Muted));
            foreach(var rule in prefs.Games)
            {
                var p=Design.Stack();p.Children.Add(Design.Label(Path.GetFileNameWithoutExtension(rule.Path),16,null,true));p.Children.Add(Design.Label(rule.Path,12,Design.Muted));
                Design.Gap(p,10);
                AddSessionProfile(p,rule);
                var check=new CheckBox{Content=Design.Label("Fechar o Mapa de Caracteres enquanto este jogo estiver aberto",13),IsChecked=rule.Enabled};
                check.Click+=(s,e)=>{
                    if(check.IsChecked==true&&!Confirm("Autorizar perfil automático","Ao detectar este executável, fechar o Mapa de Caracteres e reabri-lo depois do último jogo autorizado? A seleção de caracteres da janela pode ser perdida.")){check.IsChecked=false;return;}
                    rule.Enabled=check.IsChecked==true;store.Save("perfis.json",prefs);store.Log("Perfil de jogo • "+rule.Path+" • "+(rule.Enabled?"autorizado":"desativado"));
                };
                p.Children.Add(check);Design.Gap(p,8);
                var energy=new CheckBox{Content=Design.Label("Ativar temporariamente o plano de alto desempenho",13),IsChecked=rule.HighPower};
                energy.IsEnabled=rule.HighPower||catalog.Any(o=>o.Id=="power" && o.Group!="Ausente");
                if(!energy.IsEnabled)energy.ToolTip="O plano de alto desempenho está indisponível no Windows.";
                energy.Click+=(s,e)=>{
                    if(energy.IsChecked==true && !Confirm("Autorizar energia por jogo","Trocar o plano de energia durante este jogo? O consumo e a temperatura podem aumentar. O plano anterior será restaurado ao sair.")){energy.IsChecked=false;return;}
                    rule.HighPower=energy.IsChecked==true;store.Save("perfis.json",prefs);store.Log("Energia por jogo • "+rule.Path+" • "+(rule.HighPower?"autorizada":"desativada"));
                };
                p.Children.Add(energy);
                if(hw.Windows.StartsWith("Windows 11"))
                foreach(string candidate in MediaSessions.Paths().Where(File.Exists))
                {
                    string target=candidate;
                    if(rule.PauseMedia==null)rule.PauseMedia=new System.Collections.Generic.List<string>();
                    var toggle=new CheckBox{Content=Design.Label("Pausar "+Path.GetFileName(target)+" durante o jogo",13),IsChecked=rule.PauseMedia.Contains(target),ToolTip=target};
                    toggle.Click+=(s,e)=>{
                        if(toggle.IsChecked==true)
                        {
                            if(!Confirm("Autorizar pausa","Suspender o player abaixo enquanto este jogo estiver aberto? A reprodução e o áudio serão interrompidos temporariamente.\n\n"+target)){toggle.IsChecked=false;return;}
                            if(!rule.PauseMedia.Contains(target))rule.PauseMedia.Add(target);
                        }
                        else rule.PauseMedia.Remove(target);
                        store.Save("perfis.json",prefs);
                    };
                    Design.Gap(p,8);p.Children.Add(toggle);
                }
                if(GameScheduling.Eligible(rule.Path))AddSchedulingControls(p,rule);
                gameProfileCards[rule.Path]=p;
                Card(p);
            }
        }
    }
}
