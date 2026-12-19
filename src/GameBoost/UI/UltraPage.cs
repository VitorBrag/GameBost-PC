using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        void UltraPage()
        {
            var profile=prefs.Profiles.Single(p=>p.Name==UltraPower.Name);
            var chosen=new HashSet<string>(profile.Approved);
            var available=catalog.Where(UltraPower.Eligible).ToList();
            var statusText=Design.Label("",12,Design.Muted);
            var toggles=new Dictionary<string,CheckBox>();
            var backups=engine.Journal.Where(c=>c.Origin==UltraPower.Name && c.Status!="Restaurado").Reverse().ToList();
            var appliedIds=new HashSet<string>(backups.Where(change=>change.Status=="Aplicado").Select(change=>change.Id),StringComparer.Ordinal);
            var pendingRestorations=new HashSet<string>(StringComparer.Ordinal);
            Func<List<Option>> pendingApplications=()=>UltraPower.Plan(available,chosen).Where(option=>!appliedIds.Contains(option.Id)).ToList();
            Action update=()=>statusText.Text=pendingApplications().Count+" para aplicar   ·   "+pendingRestorations.Count+" para restaurar";
            var progressLabel=Design.Label("Preparando medições…",12,Design.Muted);
            var progressBar=new ProgressBar{Height=7,Maximum=100,Foreground=Design.PrimaryFill};
            var progressPanel=Design.Stack();
            progressPanel.Children.Add(progressLabel);Design.Gap(progressPanel,5);progressPanel.Children.Add(progressBar);
            progressPanel.Visibility=Visibility.Collapsed;
            var apply=Design.Button("Revisar e aplicar  ›",()=>{
                var plan=pendingApplications();
                var restorations=backups.Where(item=>pendingRestorations.Contains(item.Id)).ToList();
                if(plan.Count+restorations.Count==0){Notify("Escolha pelo menos um ajuste compatível.",true);return;}
                var preview=CreateTweakReview(plan,restorations);preview.Owner=this;
                if(preview.ShowDialog()!=true)return;
                profile.Approved=UltraPower.Plan(available,chosen).Select(o=>o.Id).ToList();
                prefs.Selected=profile.Name;
                store.Save("perfis.json",prefs);
                progressBar.Value=0;progressLabel.Text="Medindo o estado inicial…";progressPanel.Visibility=Visibility.Visible;
                ApplyOptions(plan,false,UltraPower.Name,restorations:restorations,progress:new Progress<int>(percent=>{
                    Motion.Number(progressBar,RangeBase.ValueProperty,percent,true);
                    progressLabel.Text=percent<100?percent+"% dos ajustes verificados":"Medindo o estado final…";
                }));
            },true);
            var hero=Design.Stack();
            hero.Children.Add(Design.Label("ULTRA POWER",35,null,true));Design.Gap(hero,5);
            hero.Children.Add(Design.Label("Ajustes de Windows e jogos com aplicação sob sua confirmação",13,Design.Muted));Design.Gap(hero,13);
            var launch=Design.Row();launch.Children.Add(apply);Design.Gap(launch,14);launch.Children.Add(statusText);
            hero.Children.Add(launch);Design.Gap(hero,9);hero.Children.Add(progressPanel);
            var banner=Design.Raised(hero,new Thickness(22,18,22,15),Design.UltraFill);banner.BorderBrush=Design.AccentStroke;
            body.Children.Add(banner);Design.Gap(body,15);
            var restore=Design.Button("Restaurar ajustes ULTRA POWER",()=>Undo(backups));restore.IsEnabled=backups.Count>0;
            var pick=Design.Button("Selecionar opções de baixo risco",()=>{
                foreach(var option in available.Where(o=>o.Severity=="Seguro"))
                {chosen.Add(option.Id);pendingRestorations.Remove(option.Id);toggles[option.Id].IsChecked=true;}
                update();
            });
            var clear=Design.Button("Limpar seleção",()=>{
                chosen.Clear();
                chosen.UnionWith(appliedIds);
                pendingRestorations.Clear();
                foreach(var entry in toggles)entry.Value.IsChecked=appliedIds.Contains(entry.Key);
                update();
            });
            body.Children.Add(Toolbar(pick,clear,restore));Design.Gap(body,7);
            var cards=new AdaptiveTiles(300,2);
            foreach(var option in available)
            {
                var details=Design.Stack();
                bool applied=appliedIds.Contains(option.Id);
                if(applied)chosen.Add(option.Id);
                var toggle=new CheckBox{IsChecked=chosen.Contains(option.Id),Content=Design.Label(option.Title,15,null,true),Tag=applied?"Applied":null};
                toggles.Add(option.Id,toggle);
                toggle.Click+=(s,e)=>{
                    if(toggle.IsChecked==true){chosen.Add(option.Id);pendingRestorations.Remove(option.Id);}
                    else {chosen.Remove(option.Id);if(applied)pendingRestorations.Add(option.Id);}
                    Design.AnimateTweakCheck(toggle);update();
                };
                details.Children.Add(toggle);Design.Gap(details,6);
                details.Children.Add(Design.Label(option.Description,13,Design.Muted));
                if(option.Effects!=null)details.Children.Add(Design.Label(option.Effects,12,Design.Muted));
                details.Children.Add(Design.Label(option.Severity+"   ·   "+option.Restart,12,
                    option.Severity=="Seguro"?Design.Green:Design.B("#F3B878")));
                cards.Children.Add(Design.Box(details,new Thickness(16)));
            }
            body.Children.Add(cards);
            update();
            AddLatestOptimization();
        }
    }
}
