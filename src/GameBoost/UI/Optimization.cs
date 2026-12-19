using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        readonly Dictionary<string,string> tweakStates=new Dictionary<string,string>();
        readonly HashSet<string> markedTweaks=new HashSet<string>(StringComparer.Ordinal);
        string requestedTweakCategory;
        void OpenTweakCategory(string category){requestedTweakCategory=category;Navigate("Windows Tweaks");}
        static bool IsGamingOption(Option option)
        {
            return option.Group=="Gaming"||option.Group=="Entrada"||option.Id=="capture"||
                option.Id=="hags"||option.Id.StartsWith("gpu.",StringComparison.Ordinal);
        }
        void OptionsPage(string name)
        {
            bool gaming=name=="Gaming Tweaks";
            Action render=null;
            var review=Design.Button("Revisar marcações",()=>ReviewMarkedTweaks(render),true);
            Heading(gaming?"Desempenho em jogos":"Ajustes do Windows","Marque os ajustes desejados e revise a lista antes de aplicar.",review);
            var options=catalog.Where(o=>IsGamingOption(o)==gaming).ToList();
            var search=SearchBox("Nome, função ou identificador");
            var categories=new ComboBox{ItemsSource=new[]{"Todas as categorias"}.Concat(options.Select(o=>o.Group=="Ausente"?"Indisponíveis":o.Group).Distinct().OrderBy(s=>s)),SelectedIndex=0};
            if(requestedTweakCategory!=null)
            {
                string requested=requestedTweakCategory;requestedTweakCategory=null;
                if(categories.Items.Contains(requested))categories.SelectedItem=requested;
            }
            var risks=new ComboBox{ItemsSource=new[]{"Todos os riscos","Seguro","Condicional","Experimental","Incompatível"},SelectedIndex=0};
            var filters=Design.Columns(-1,8,170,8,155);Design.Put(filters,search,0);Design.Put(filters,categories,2);Design.Put(filters,risks,4);
            body.Children.Add(Design.Label("Pesquisar ajustes",12,Design.Muted));Design.Gap(body,5);
            body.Children.Add(filters);Design.Gap(body,10);
            var count=Design.Label("",12,Design.Muted);var cards=Design.Stack();
            int visibleCount=0;
            Action showSelection=()=>{
                int selected=GetMarkedTweaks().Count, restoring=GetMarkedRestorations().Count;
                count.Text=visibleCount+" no filtro   ·   "+selected+" para aplicar   ·   "+restoring+" para restaurar";
                selected+=restoring;
                review.Content=selected==0?"Revisar marcações":"Revisar "+selected+(selected==1?" ajuste":" ajustes");
                review.IsEnabled=selected>0;
            };
            Func<List<Option>> filtered=()=>options.Where(o=>(categories.SelectedIndex==0||Equals(categories.SelectedItem,o.Group=="Ausente"?"Indisponíveis":o.Group))
                &&(risks.SelectedIndex==0||Equals(risks.SelectedItem,o.Severity))
                &&(o.Title+" "+o.Description+" "+o.Id).IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
            render=()=>{
                cards.Children.Clear();
                var list=filtered();
                foreach(var group in list.GroupBy(o=>o.Group=="Ausente"?"Indisponíveis":o.Group).OrderBy(g=>g.Key=="Indisponíveis").ThenBy(g=>g.Key))
                {
                    var heading=Design.Label(group.Key,14,null,true);heading.Margin=new Thickness(0,11,0,7);cards.Children.Add(heading);
                    foreach(var entry in group)
                    {
                        var box=Design.Box(BuildOption(entry,showSelection),new Thickness(12,10,12,10));
                        box.Margin=new Thickness(0,0,0,5);cards.Children.Add(box);
                    }
                }
                if(list.Count==0)cards.Children.Add(Design.Label("Nenhum ajuste corresponde à busca.",13,Design.Muted));
                visibleCount=list.Count;
                showSelection();
            };
            search.TextChanged+=(s,e)=>render();categories.SelectionChanged+=(s,e)=>render();risks.SelectionChanged+=(s,e)=>render();
            body.Children.Add(Toolbar(
                Design.Button("Consultar estados",()=>Work("Leitura de ajustes",async()=>{
                    var subset=filtered();
                    var result=await Task.Run(()=>subset.ToDictionary(o=>o.Id,o=>ReadOption(o)));
                    foreach(var pair in result)tweakStates[pair.Key]=pair.Value;render();
                })),
                Design.Button("Limpar marcações",()=>{markedTweaks.Clear();markedRestorations.Clear();render();}),
                gaming?Design.MenuButton("Abrir no Windows",
                    Tuple.Create("Gráficos por aplicativo",(Action)(()=>OpenSettings("ms-settings:display-advancedgraphics"))),
                    Tuple.Create("Xbox Game Bar",(Action)(()=>OpenSettings("ms-settings:gaming-gamebar"))),
                    Tuple.Create("Notificações",(Action)(()=>OpenSettings("ms-settings:notifications")))):null));
            body.Children.Add(count);Design.Gap(body,8);body.Children.Add(cards);render();
        }
        static string ReadOption(Option option)
        {
            try{return option.Severity=="Incompatível"?"indisponível":option.Setting.Read();}
            catch(System.Security.SecurityException){return "sem acesso para consultar";}
            catch(UnauthorizedAccessException){return "sem acesso para consultar";}
            catch(Exception ex){return "não consultado • "+ex.Message.SubstringSafe(125);}
        }
        void OptionCard(Option op){Card(BuildOption(op));}
        StackPanel BuildOption(Option op,Action selectionChanged=null)
        {
            var p=Design.Stack();
            var head=Design.Columns(-1,9,100,9,76);
            var title=Design.Stack();
            title.Children.Add(Design.Label(op.Title,14,null,true));
            title.Children.Add(Design.Label(op.Benefit??op.Description,12,Design.Muted));
            Design.Put(head,title,0);
            var backup=engine.Journal.LastOrDefault(c=>c.Id==op.Id&&c.Status!="Restaurado");
            string current;
            if(!tweakStates.TryGetValue(op.Id,out current) &&
                (op.Setting is UserValue || op.Setting is MachineValue || op.Setting is PowerPlan || op.Setting is MouseAcceleration || op.Setting is AcPolicy ||
                    op.Setting is GraphicsPreference || op.Setting is VisualEffect))
            {
                current=ReadOption(op);tweakStates[op.Id]=current;
            }
            Action refreshMark=null;
            var flags=Design.Stack();
            flags.VerticalAlignment=VerticalAlignment.Center;
            var check=new CheckBox{Content=Design.Label("No perfil",11),IsChecked=prefs.Current.Approved.Contains(op.Id),
                IsEnabled=op.Severity!="Incompatível" && op.Severity!="Experimental" &&
                    (prefs.Selected!=UltraPower.Name || UltraPower.Eligible(op)),VerticalContentAlignment=VerticalAlignment.Center};
            System.Windows.Automation.AutomationProperties.SetName(check,"Incluir "+op.Title+" no perfil");
            check.ToolTip="Inclui este ajuste na seleção do perfil. O Windows só é alterado ao aplicar.";
            check.Click+=(s,e)=>{
                var approved=prefs.Current.Approved;
                if(check.IsChecked==true && !approved.Contains(op.Id))approved.Add(op.Id);
                else if(check.IsChecked!=true)approved.Remove(op.Id);
                store.Save("perfis.json",prefs);status.Text="Aprovações salvas • "+prefs.Selected;
            };
            flags.Children.Add(Design.Label(op.Severity,11,op.Severity=="Seguro"?Design.Green:op.Severity=="Incompatível"?Design.Muted:Design.B("#F3B878")));
            if(selectionChanged==null)flags.Children.Add(check);
            else
            {
                var mark=new CheckBox{VerticalContentAlignment=VerticalAlignment.Center};
                mark.SetResourceReference(FrameworkElement.StyleProperty,Design.TweakCheckStyle);
                ToolTipService.SetShowOnDisabled(mark,true);
                System.Windows.Automation.AutomationProperties.SetAutomationId(mark,"tweak."+op.Id);
                refreshMark=()=>{
                    string confirmed=ConfirmedTweakLabel(op,backup,current);
                    if(confirmed!=null)markedTweaks.Remove(op.Id);
                    bool restoring=backup!=null && backup.Status=="Aplicado" && markedRestorations.Contains(op.Id);
                    bool canMark=CanMarkTweak(op) && confirmed==null;
                    mark.Tag=confirmed=="Aplicado"?"Applied":null;
                    mark.Content=Design.Label(restoring?"Restaurar":confirmed??"Marcar",11,
                        restoring?Design.Gold:confirmed==null?null:Design.Green);
                    mark.IsChecked=!restoring && (confirmed!=null || markedTweaks.Contains(op.Id));
                    mark.IsEnabled=canMark || confirmed=="Aplicado" || restoring;
                    mark.ToolTip=restoring?"Marque para cancelar a restauração.":"Aplicado".Equals(confirmed)?
                        "Desmarque para incluir a restauração na revisão.":
                        confirmed=="Configurado"?"O Windows já estava com o valor escolhido.":canMark?"Inclui este ajuste na próxima revisão.":
                        op.Severity=="Experimental"?"Abra Detalhes para revisar este ajuste individualmente.":"Ajuste indisponível neste computador.";
                    System.Windows.Automation.AutomationProperties.SetName(mark,restoring?op.Title+" • Restaurar":confirmed==null?"Marcar "+op.Title:op.Title+" • "+confirmed);
                };
                refreshMark();
                mark.Click+=(s,e)=>{
                    if(markedRestorations.Contains(op.Id))markedRestorations.Remove(op.Id);
                    else if(ConfirmedTweakLabel(op,backup,current)=="Aplicado" && mark.IsChecked==false)
                        markedRestorations.Add(op.Id);
                    else if(mark.IsChecked==true)markedTweaks.Add(op.Id);
                    else markedTweaks.Remove(op.Id);
                    refreshMark();
                    Design.AnimateTweakCheck(mark);
                    selectionChanged();
                };
                flags.Children.Add(mark);
            }
            Design.Put(head,flags,2);
            p.Children.Add(head);
            var details=Design.Stack();details.Visibility=Visibility.Collapsed;details.Margin=new Thickness(0,9,0,0);
            if(op.Benefit!=null)details.Children.Add(Design.Label(op.Description,12,Design.Muted));
            if(op.Effects!=null)details.Children.Add(Design.Label("Efeitos   "+op.Effects,12,Design.Muted));
            details.Children.Add(Design.Label((op.Compatibility??"Windows 10/11, se disponível")+"  ·  "+op.Restart,11,Design.Muted));
            if(op.Prerequisites!=null)details.Children.Add(Design.Label(op.Prerequisites,11,Design.Muted));
            if(selectionChanged!=null && CanMarkTweak(op))
            {
                check.Margin=new Thickness(0,5,0,0);
                details.Children.Add(check);
            }
            var state=Design.Label(StateLabel(op,current),11,Design.Muted);
            state.Margin=new Thickness(0,4,0,0);title.Children.Add(state);
            var actions=Toolbar(Design.Button("Consultar",()=>Work("Consultar ajuste",async()=>{
                current=await Task.Run(()=>ReadOption(op));tweakStates[op.Id]=current;state.Text=StateLabel(op,current);
                if(refreshMark!=null){refreshMark();selectionChanged();}
            })));
            if(op.Severity!="Incompatível"&&(selectionChanged==null||op.Severity=="Experimental"))
                actions.Children.Add(Design.Button("Aplicar só este",()=>{
                    if(Confirm("Autorizar ajuste",op.Title+"\n\n"+op.Description+"\n"+op.Effects+
                        (op.Severity=="Experimental"?"\n\nAjuste experimental. Prossiga somente para testar um problema já medido.":"")))
                        ApplyOptions(new List<Option>{op},false);
                }));
            if(backup!=null)actions.Children.Add(Design.Button("Restaurar",()=>Undo(new List<Change>{backup})));
            if(op.Source!=null)actions.Children.Add(Design.Button("Fonte técnica",()=>OpenSettings(op.Source)));
            foreach(Button button in actions.Children)button.Margin=new Thickness(0,0,7,4);
            Design.Gap(details,7);details.Children.Add(actions);p.Children.Add(details);
            var toggle=Design.Button("Detalhes",()=>{details.Visibility=details.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;});
            toggle.Click+=(s,e)=>toggle.Content=details.Visibility==Visibility.Visible?"Fechar":"Detalhes";
            toggle.Padding=new Thickness(9,5,9,5);toggle.MinHeight=29;
            toggle.VerticalAlignment=VerticalAlignment.Center;toggle.HorizontalAlignment=HorizontalAlignment.Stretch;
            System.Windows.Automation.AutomationProperties.SetName(toggle,"Detalhes de "+op.Title);
            Design.Put(head,toggle,4);
            return p;
        }
        static string StateLabel(Option option,string state)
        {
            if(option.Severity=="Incompatível")return "Estado   Indisponível nesta configuração";
            if(state==option.Target)return "Estado   Já configurado";
            if(state=="ausente")return "Estado   Sem ajuste explícito";
            return "Estado   "+(state??"Consulte o estado do Windows");
        }
        void ProfilesPage()
        {
            Heading("Perfis de otimização","As aprovações são independentes para cada perfil.",Design.Button("⚡  Otimizar agora",ApplyApproved,true));
            string[] descriptions={"Uso diário e referência para comparações.","Preferências de jogo com baixo impacto.","Ajustes de jogos e gerenciamento de recursos.","Ajustes autorizados de Windows, recursos e jogos.","Preferências para partidas competitivas.","Sua seleção individual de ajustes.","Seleção dedicada para jogos, captura e atividade em segundo plano."};
            for(int i=0;i<prefs.Profiles.Count;i++)
            {
                var pr=prefs.Profiles[i];var g=Design.Columns(-1,120);var p=Design.Stack();
                p.Children.Add(Design.Label(pr.Name,17,null,true));p.Children.Add(Design.Label((i<descriptions.Length?descriptions[i]:"Perfil personalizado")+"   ·   "+pr.Approved.Count+" aprovados",12,Design.Muted));Design.Put(g,p,0);
                var b=Design.Button(pr.Name==prefs.Selected?"Selecionado":"Usar perfil",()=>{prefs.Selected=pr.Name;store.Save("perfis.json",prefs);Navigate(page);},pr.Name==prefs.Selected);
                b.HorizontalAlignment=HorizontalAlignment.Right;Design.Put(g,b,1);Card(g);
            }
            Sub("Perfis personalizados");ProfileTransferPanel();
            var deviceProfiles=HardwareProfiles.Match(hw,history.LastOrDefault(),
                System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus!=System.Windows.Forms.BatteryChargeStatus.NoSystemBattery&&
                System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus!=System.Windows.Forms.BatteryChargeStatus.Unknown);
            if(deviceProfiles.Count>0)
            {
                Sub("Sugestões para o hardware");
                foreach(var suggestion in deviceProfiles)
                {
                    var panel=Design.Stack();panel.Children.Add(Design.Label(suggestion.Name,15,null,true));
                    panel.Children.Add(Design.Label(suggestion.Explanation,12,Design.Muted));Design.Gap(panel,7);
                    panel.Children.Add(Design.Button("Revisar "+suggestion.Name,()=>{
                        body.Children.Clear();Heading(suggestion.Name,suggestion.Explanation,Design.Button("Voltar",()=>Navigate("Perfis")));
                        foreach(var option in catalog.Where(o=>suggestion.Options.Contains(o.Id)&&o.Severity!="Incompatível"))OptionCard(option);
                    }));
                    Card(panel);
                }
            }
            Sub("Aprovar ajustes");var r=Design.Row();foreach(string name in new[]{"Windows Tweaks","Gaming Tweaks","Debloat"})
            {string n=name;r.Children.Add(Design.Button(n,()=>Navigate(n)));Design.Gap(r,7);}body.Children.Add(r);
            string[] suggestions=prefs.Selected=="Gaming Balanced"?new[]{"mode","capture","power.balanced"}:
                prefs.Selected=="Gaming Performance"?new[]{"mode","capture","hags","animation"}:
                prefs.Selected=="Competitive Gaming"?new[]{"mode","capture","mouse.acceleration","animation"}:
                prefs.Selected=="Full Performance"?new[]{"mode","capture","animation","edge.background","edge.boost","transparency","start.recent","hags"}:new string[0];
            if(suggestions.Length>0)
            {
                Sub("Sugestões para "+prefs.Selected);
                foreach(var option in catalog.Where(o=>o.Group!="Ausente" && suggestions.Contains(o.Id)))OptionCard(option);
            }
            if(prefs.Selected==UltraPower.Name)
                Card(Design.Button("Revisar ULTRA POWER",()=>Navigate(UltraPower.Name),true));
            AddLatestOptimization();
        }
        void ApplyApproved()
        {
            if(prefs.Selected==UltraPower.Name){Navigate(UltraPower.Name);return;}
            var approved=prefs.Current.Approved.ToArray();
            var options=catalog.Where(o=>approved.Contains(o.Id)&&o.Severity!="Incompatível"&&o.Severity!="Experimental").ToList();
            if(options.Count==0){MessageBox.Show(this,"Selecione os ajustes desejados para o perfil "+prefs.Selected+".","Aprovações do perfil");Navigate("Perfis");return;}
            ApplyOptions(options,true);
        }
        void ApplyOptions(List<Option> options,bool profile,string origin=null,Action refresh=null,List<Change> restorations=null,
            IProgress<int> progress=null)
        {
            if(options.Count(o=>o.Resource=="energia")>1){MessageBox.Show("Selecione somente um plano de energia por execução.");return;}
            if(booster.PowerBackup && options.Any(o=>o.Resource=="energia")){Notify("Encerre a configuração temporária de energia do Game Booster primeiro.",true);return;}
            restorations=restorations??new List<Change>();
            var approved=options.Select(o=>o.Id).ToArray();
            var destination=profile?"Perfis":page;
            var completed=new List<string>();
            var restored=new List<string>();
            var comparison=new OptimizationComparison();
            Work("Aplicação de ajustes",async()=>{
                report=await Task.Run(()=>{
                    var lines=new StringBuilder();
                    var total=options.Count+restorations.Count;int processed=0;
                    telemetry.Read();System.Threading.Thread.Sleep(1100);var before=telemetry.Read();
                    comparison.Before=OptimizationReading.From(before);
                    foreach(var change in restorations)
                    {
                        try
                        {
                            if(booster.OwnsTweak(change.Id) || (booster.PowerBackup && catalog.Any(o=>o.Id==change.Id && o.Resource=="energia")))
                                throw new InvalidOperationException("Este ajuste pertence à sessão temporária de jogo.");
                            lines.AppendLine(change.Title+"  ·  "+RestoreChange(change));
                            restored.Add(change.Id);
                        }
                        catch(Exception ex){lines.AppendLine(change.Title+"  ·  "+ex.Message);store.Log("Restauração • "+ex.Message);}
                        processed++;if(progress!=null)progress.Report(processed*100/total);
                    }
                    foreach(var op in options)
                    {
                        try{
                            if(booster.OwnsTweak(op.Id))throw new InvalidOperationException("Este ajuste pertence à sessão temporária de jogo.");
                            if(op.Resource=="energia"&&booster.PowerBackup)throw new InvalidOperationException("Perfil temporário de energia ativo.");
                            if(origin==ServicesRoute && !ServiceReview.Read(new ProcessRow[0]).Any(service=>service.CanDisable &&
                                string.Equals("service."+service.Name,op.Id,StringComparison.OrdinalIgnoreCase)))
                                throw new InvalidOperationException("A configuração ou as dependências do serviço mudaram.");
                            var result=engine.Apply(op.Id,approved,origin);
                            completed.Add(op.Id);
                            lines.AppendLine(op.Title+"  ·  "+result);
                        }
                        catch(Exception ex){lines.AppendLine(op.Title+"  ·  "+ex.Message);store.Log("Falha • "+op.Title+" • "+ex.Message);}
                        processed++;if(progress!=null)progress.Report(processed*100/total);
                    }
                    telemetry.Read();System.Threading.Thread.Sleep(1100);var after=telemetry.Read();
                    comparison.After=OptimizationReading.From(after);
                    return lines.ToString();
                });
                var changed=catalog.Where(o=>approved.Contains(o.Id)||restorations.Any(c=>c.Id==o.Id)).ToList();
                foreach(var pair in await Task.Run(()=>changed.ToDictionary(o=>o.Id,o=>ReadOption(o))))tweakStates[pair.Key]=pair.Value;
                CompleteTweakSelection(completed);
                markedRestorations.ExceptWith(restored);verifiedTweaks.ExceptWith(restored);
                comparison.Report=report;
                latestComparison=comparison;
                store.Save("comparacao.json",comparison);
                if(refresh!=null)refresh();
                else Navigate(destination);
                ShowOptimizationReport();
            });
        }
        void BackupPage()
        {
            Heading("Backup e restauração","Revise o histórico e restaure o valor original de cada ajuste.");
            var bar=Design.Row();bar.Children.Add(Design.Button("Restaurar configurações originais",()=>Undo(engine.Journal.Where(c=>c.Status!="Restaurado").Reverse().ToList(),true),true));Design.Gap(bar,8);
            bar.Children.Add(Design.Button("Criar ponto de restauração",()=>{
                if(Confirm("Ponto de restauração","Criar um ponto de restauração do Windows? A Proteção do Sistema deve estar ativa. O Windows pedirá permissão administrativa."))
                    Work("Ponto de restauração",async()=>{await Task.Run(()=>Commands.Admin(
                        "$stamp=Get-Date; Checkpoint-Computer -Description 'GameBoost PC' -RestorePointType MODIFY_SETTINGS; $point=Get-ComputerRestorePoint | Sort-Object SequenceNumber -Descending | Select-Object -First 1; if (!$point -or $point.Description -ne 'GameBoost PC' -or [Management.ManagementDateTimeConverter]::ToDateTime($point.CreationTime) -lt $stamp.AddSeconds(-2)) {throw 'Indisponivel'}"));store.Log("Ponto de restauração criado");});
            }));body.Children.Add(bar);Design.Gap(body,8);BackupTransferPanel();Sub("Histórico de alterações");
            if(booster.PowerBackup)Feature("Plano de energia da sessão","O Game Booster guardou o plano original antes da ação temporária.","Restaurar plano",()=>{
                if(Confirm("Restaurar energia","Restaurar agora o plano anterior à sessão?"))
                    Work("Restaurar energia",async()=>{await Task.Run((Action)booster.RestorePower);Navigate(page);});
            });
            if(engine.Journal.Count==0)Card(Design.Label("O histórico estará disponível após a primeira alteração permanente do perfil.",13,Design.Muted));
            foreach(var change in engine.Journal.AsEnumerable().Reverse())
            {
                var g=Design.Columns(-1,105);var p=Design.Stack();p.Children.Add(Design.Label(change.Title,15,null,true));
                p.Children.Add(Design.Label(change.Time.ToString("g")+"   ·   "+change.Status+
                    (string.IsNullOrEmpty(change.Origin)?"":"   ·   "+change.Origin),12,Design.Muted));
                p.Children.Add(Design.Label("Original   "+change.Before+"     →     Ajuste   "+change.After,12,Design.Muted));Design.Put(g,p,0);
                if(change.Status!="Restaurado")Design.Put(g,Design.Button("Desfazer",()=>Undo(new List<Change>{change})),1);Card(g);
            }
        }
        void Undo(List<Change> list,bool includeSession=false,Action refresh=null)
        {
            bool session=includeSession && (booster.PowerBackup || booster.Pending || booster.MediaActive || booster.SchedulingPending || booster.SessionPending);
            if(list.Count==0 && !session){MessageBox.Show("Nenhuma alteração para restaurar.","GameBoost PC");return;}
            if(!Confirm("Restaurar configurações","Restaurar "+list.Count+" ajuste(s) do perfil"+(session?" e a sessão temporária do Game Booster":"")+"?"))return;
            Work("Restaurar configurações",async()=>{
                var result=await Task.Run(()=>{
                    string sessionReport="";
                    if(session){
                        try{booster.RestoreUntilExit();sessionReport="Sessão restaurada\n";}catch(Exception ex){sessionReport="Sessão • "+ex.Message+"\n";store.Log(sessionReport);}
                    }
                    return sessionReport+string.Join("\n",list.Select(c=>{
                    try{return c.Title+" • "+RestoreChange(c);}catch(Exception ex){store.Log("Restauração • "+ex.Message);return c.Title+" • "+ex.Message;}
                }));});
                foreach(var c in list)
                {
                    tweakStates.Remove(c.Id);
                    if(c.Status=="Restaurado"){markedRestorations.Remove(c.Id);verifiedTweaks.Remove(c.Id);}
                }
                if(refresh!=null)refresh();
                else Navigate(page);
                ShowResult("Restauração",result);
            });
        }
    }
}
