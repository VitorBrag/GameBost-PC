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
        void OptionsPage(string name)
        {
            bool gaming=name=="Gaming Tweaks";
            Heading(name,"Filtre o catálogo e revise o efeito de cada ajuste.",Design.Button("Aplicar perfil",ApplyApproved,true));
            var options=catalog.Where(o=>!gaming || o.Group=="Gaming" || o.Id=="capture" || o.Id=="hags" || o.Id.StartsWith("gpu.") || o.Group=="Entrada").ToList();
            var search=SearchBox("Nome, função ou identificador");
            var categories=new ComboBox{ItemsSource=new[]{"Todas as categorias"}.Concat(options.Select(o=>o.Group=="Ausente"?"Indisponíveis":o.Group).Distinct().OrderBy(s=>s)),SelectedIndex=0};
            var risks=new ComboBox{ItemsSource=new[]{"Todos os riscos","Seguro","Condicional","Experimental","Incompatível"},SelectedIndex=0};
            var filters=Design.Columns(-1,8,170,8,155);Design.Put(filters,search,0);Design.Put(filters,categories,2);Design.Put(filters,risks,4);
            body.Children.Add(filters);Design.Gap(body,10);
            var count=Design.Label("",12,Design.Muted);var cards=Design.Stack();
            Func<List<Option>> filtered=()=>options.Where(o=>(categories.SelectedIndex==0||Equals(categories.SelectedItem,o.Group=="Ausente"?"Indisponíveis":o.Group))
                &&(risks.SelectedIndex==0||Equals(risks.SelectedItem,o.Severity))
                &&(o.Title+" "+o.Description+" "+o.Id).IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
            Action render=()=>{
                cards.Children.Clear();
                var list=filtered();
                count.Text=list.Count+" neste filtro   ·   "+options.Count(o=>o.Severity!="Incompatível")+" candidatos   ·   "+
                    options.Count(o=>tweakStates.ContainsKey(o.Id)&&tweakStates[o.Id]==o.Target)+" aplicados detectados   ·   "+
                    prefs.Current.Approved.Count+" aprovados em "+prefs.Selected;
                foreach(var entry in list){var box=Design.Box(BuildOption(entry),new Thickness(14));box.Margin=new Thickness(0,0,0,7);cards.Children.Add(box);}
            };
            search.TextChanged+=(s,e)=>render();categories.SelectionChanged+=(s,e)=>render();risks.SelectionChanged+=(s,e)=>render();
            body.Children.Add(Toolbar(
                Design.Button("Consultar estados",()=>Work("Leitura de ajustes",async()=>{
                    var subset=filtered();
                    var result=await Task.Run(()=>subset.ToDictionary(o=>o.Id,o=>ReadOption(o)));
                    foreach(var pair in result)tweakStates[pair.Key]=pair.Value;render();
                })),
                Design.Button("Selecionar seguros do filtro",()=>{
                    foreach(var op in filtered().Where(o=>o.Severity=="Seguro"))
                        if(!prefs.Current.Approved.Contains(op.Id))prefs.Current.Approved.Add(op.Id);
                    store.Save("perfis.json",prefs);render();
                }),
                Design.Button("Limpar seleção do filtro",()=>{
                    foreach(var op in filtered())prefs.Current.Approved.Remove(op.Id);
                    store.Save("perfis.json",prefs);render();
                }),
                Design.Button("Aplicar todos os seguros",()=>{
                    var safe=options.Where(o=>o.Severity=="Seguro").ToList();
                    if(safe.Count>0 && Confirm("Aplicar ajustes seguros","Autorizar estes ajustes compatíveis para execução imediata?\n\n"+string.Join("\n",safe.Select(o=>o.Title))))
                        ApplyOptions(safe,false);
                })));
            if(gaming)body.Children.Add(Toolbar(
                Design.Button("Gráficos por aplicativo",()=>OpenSettings("ms-settings:display-advancedgraphics")),
                Design.Button("Xbox Game Bar",()=>OpenSettings("ms-settings:gaming-gamebar")),
                Design.Button("Notificações",()=>OpenSettings("ms-settings:notifications"))));
            body.Children.Add(count);Design.Gap(body,8);body.Children.Add(cards);render();
        }
        static string ReadOption(Option option)
        {
            try{return option.Severity=="Incompatível"?"indisponível":option.Setting.Read();}
            catch(Exception ex){return "não consultado • "+ex.Message.SubstringSafe(125);}
        }
        void OptionCard(Option op){Card(BuildOption(op));}
        StackPanel BuildOption(Option op)
        {
            var p=Design.Stack();var head=Design.Columns(-1,110);
            var check=new CheckBox{Content=Design.Label(op.Title,15,null,true),IsChecked=prefs.Current.Approved.Contains(op.Id),
                IsEnabled=op.Severity!="Incompatível" && op.Severity!="Experimental",VerticalContentAlignment=VerticalAlignment.Center};
            check.Click+=(s,e)=>{
                var approved=prefs.Current.Approved;
                if(check.IsChecked==true && !approved.Contains(op.Id))approved.Add(op.Id);
                else if(check.IsChecked!=true)approved.Remove(op.Id);
                store.Save("perfis.json",prefs);status.Text="Aprovações salvas • "+prefs.Selected;
            };
            Design.Put(head,check,0);
            var risk=Design.Label(op.Severity,11,op.Severity=="Seguro"?Design.Green:Design.B("#F3B878"));
            risk.HorizontalAlignment=HorizontalAlignment.Right;Design.Put(head,risk,1);
            p.Children.Add(head);Design.Gap(p,5);p.Children.Add(Design.Label(op.Description,13,Design.Muted));
            if(op.Benefit!=null)p.Children.Add(Design.Label("Benefício   "+op.Benefit,12,Design.Muted));
            if(op.Effects!=null)p.Children.Add(Design.Label("Efeitos   "+op.Effects,12,Design.Muted));
            p.Children.Add(Design.Label((op.Compatibility??"Windows 10/11, se disponível")+"  ·  "+op.Restart,11,Design.Muted));
            string current;
            if(!tweakStates.TryGetValue(op.Id,out current) &&
                (op.Setting is UserValue || op.Setting is MachineValue || op.Setting is PowerPlan || op.Setting is MouseAcceleration || op.Setting is AcPolicy || op.Setting is GraphicsPreference))
            {
                current=ReadOption(op);tweakStates[op.Id]=current;
            }
            var state=Design.Label(StateLabel(op,current),12,Design.Muted);Design.Gap(p,6);p.Children.Add(state);
            var actions=Toolbar(Design.Button("Consultar",()=>Work("Consultar ajuste",async()=>{
                var value=await Task.Run(()=>ReadOption(op));tweakStates[op.Id]=value;state.Text=StateLabel(op,value);
            })));
            if(op.Severity!="Incompatível")
                actions.Children.Add(Design.Button("Aplicar só este",()=>{
                    if(Confirm("Autorizar ajuste",op.Title+"\n\n"+op.Description+"\n"+op.Effects+
                        (op.Severity=="Experimental"?"\n\nAjuste experimental. Prossiga somente para testar um problema já medido.":"")))
                        ApplyOptions(new List<Option>{op},false);
                }));
            var backup=engine.Journal.LastOrDefault(c=>c.Id==op.Id&&c.Status!="Restaurado");
            if(backup!=null)actions.Children.Add(Design.Button("Restaurar",()=>Undo(new List<Change>{backup})));
            if(op.Source!=null)actions.Children.Add(Design.Button("Fonte técnica",()=>OpenSettings(op.Source)));
            foreach(Button button in actions.Children)button.Margin=new Thickness(0,0,7,4);
            Design.Gap(p,6);p.Children.Add(actions);return p;
        }
        static string StateLabel(Option option,string state)
        {
            if(option.Severity=="Incompatível")return "Estado   Indisponível nesta configuração";
            if(state==option.Target)return "Estado   Aplicado • "+state;
            return "Estado   "+(state??"Consulte o estado do Windows");
        }
        void ProfilesPage()
        {
            Heading("Perfis de otimização","As aprovações são independentes para cada perfil.",Design.Button("⚡  Otimizar agora",ApplyApproved,true));
            string[] descriptions={"Uso diário e referência para comparações.","Preferências de jogo com baixo impacto.","Ajustes de jogos e gerenciamento de recursos.","Ajustes autorizados de Windows, recursos e jogos.","Preferências para partidas competitivas.","Sua seleção individual de ajustes."};
            for(int i=0;i<prefs.Profiles.Count;i++)
            {
                var pr=prefs.Profiles[i];var g=Design.Columns(-1,120);var p=Design.Stack();
                p.Children.Add(Design.Label(pr.Name,17,null,true));p.Children.Add(Design.Label(descriptions[i]+"   ·   "+pr.Approved.Count+" aprovados",12,Design.Muted));Design.Put(g,p,0);
                var b=Design.Button(pr.Name==prefs.Selected?"Selecionado":"Usar perfil",()=>{prefs.Selected=pr.Name;store.Save("perfis.json",prefs);Navigate(page);},pr.Name==prefs.Selected);
                b.HorizontalAlignment=HorizontalAlignment.Right;Design.Put(g,b,1);Card(g);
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
            if(report!=""){Sub("Última execução");Card(Design.Label(report,13));}
        }
        void ApplyApproved()
        {
            var approved=prefs.Current.Approved.ToArray();
            var options=catalog.Where(o=>approved.Contains(o.Id)&&o.Severity!="Incompatível"&&o.Severity!="Experimental").ToList();
            if(options.Count==0){MessageBox.Show(this,"Selecione os ajustes desejados para o perfil "+prefs.Selected+".","Aprovações do perfil");Navigate("Perfis");return;}
            ApplyOptions(options,true);
        }
        void ApplyOptions(List<Option> options,bool profile)
        {
            if(options.Count(o=>o.Resource=="energia")>1){MessageBox.Show("Selecione somente um plano de energia por execução.");return;}
            if(booster.PowerBackup && options.Any(o=>o.Resource=="energia")){MessageBox.Show("Encerre a configuração temporária de energia do Game Booster primeiro.");return;}
            var approved=options.Select(o=>o.Id).ToArray();
            var destination=profile?"Perfis":page;
            Work("Otimização do perfil",async()=>{
                report=await Task.Run(()=>{
                    var lines=new StringBuilder();var before=telemetry.Read();System.Threading.Thread.Sleep(1100);before=telemetry.Read();
                    foreach(var op in options)
                    {
                        try{
                            if(op.Resource=="energia"&&booster.PowerBackup)throw new InvalidOperationException("Perfil temporário de energia ativo.");
                            lines.AppendLine(op.Title+"  ·  "+engine.Apply(op.Id,approved));
                        }
                        catch(Exception ex){lines.AppendLine(op.Title+"  ·  "+ex.Message);store.Log("Falha • "+op.Title+" • "+ex.Message);}
                    }
                    telemetry.Read();System.Threading.Thread.Sleep(1100);var after=telemetry.Read();
                    lines.AppendLine("\nLeituras pontuais antes → depois");
                    foreach(var key in new[]{"CPU","RAM","GPU","Disco"})lines.AppendLine(key+"   "+Percent(UsageGraph.Value(before,key))+" → "+Percent(UsageGraph.Value(after,key)));
                    lines.AppendLine("Processos   "+before.Processes+" → "+after.Processes);
                    return lines.ToString();
                });
                foreach(var pair in await Task.Run(()=>options.ToDictionary(o=>o.Id,o=>ReadOption(o))))tweakStates[pair.Key]=pair.Value;
                store.Save("relatorio.json",report);Navigate(destination);MessageBox.Show(this,report,"Relatório de otimização");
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
            }));body.Children.Add(bar);Sub("Histórico de alterações");
            if(booster.PowerBackup)Feature("Plano de energia da sessão","O Game Booster guardou o plano original antes da ação temporária.","Restaurar plano",()=>{
                if(Confirm("Restaurar energia","Restaurar agora o plano anterior à sessão?"))
                    Work("Restaurar energia",async()=>{await Task.Run((Action)booster.RestorePower);Navigate(page);});
            });
            if(engine.Journal.Count==0)Card(Design.Label("O histórico estará disponível após a primeira alteração permanente do perfil.",13,Design.Muted));
            foreach(var change in engine.Journal.AsEnumerable().Reverse())
            {
                var g=Design.Columns(-1,105);var p=Design.Stack();p.Children.Add(Design.Label(change.Title,15,null,true));
                p.Children.Add(Design.Label(change.Time.ToString("g")+"   ·   "+change.Status,12,Design.Muted));
                p.Children.Add(Design.Label("Original   "+change.Before+"     →     Ajuste   "+change.After,12,Design.Muted));Design.Put(g,p,0);
                if(change.Status!="Restaurado")Design.Put(g,Design.Button("Desfazer",()=>Undo(new List<Change>{change})),1);Card(g);
            }
        }
        void Undo(List<Change> list,bool includeSession=false)
        {
            bool session=includeSession && (booster.PowerBackup || booster.Pending || booster.MediaActive || booster.SchedulingPending);
            if(list.Count==0 && !session){MessageBox.Show("Nenhuma alteração para restaurar.","GameBoost PC");return;}
            if(!Confirm("Restaurar configurações","Restaurar "+list.Count+" ajuste(s) do perfil"+(session?" e a sessão temporária do Game Booster":"")+"?"))return;
            Work("Restaurar configurações",async()=>{
                var result=await Task.Run(()=>{
                    string sessionReport="";
                    if(session){
                        try{booster.RestoreUntilExit();sessionReport="Sessão restaurada\n";}catch(Exception ex){sessionReport="Sessão • "+ex.Message+"\n";store.Log(sessionReport);}
                    }
                    return sessionReport+string.Join("\n",list.Select(c=>{
                    try{return c.Title+" • "+engine.Undo(c);}catch(Exception ex){store.Log("Restauração • "+ex.Message);return c.Title+" • "+ex.Message;}
                }));});foreach(var c in list)tweakStates.Remove(c.Id);Navigate(page);MessageBox.Show(this,result,"Restauração");
            });
        }
    }
}
