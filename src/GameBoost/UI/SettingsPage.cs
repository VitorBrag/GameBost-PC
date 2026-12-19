using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        GameBoostRelease availableRelease;
        string releaseStatus="";
        bool includeBeta=true;
        CancellationTokenSource downloadCancellation;
        void SettingsPage()
        {
            Heading("Configurações","GameBoost PC "+ReleaseVersions.Current);
            Sub("Interface");
            var motion=new CheckBox{IsChecked=!prefs.DisableAnimations,Content=Design.Label("Animações da interface",14,null,true)};
            motion.Click+=(s,e)=>{
                prefs.DisableAnimations=motion.IsChecked!=true;Motion.Enabled=!prefs.DisableAnimations;
                if(prefs.DisableAnimations)Motion.Pause(this);
                store.Save("perfis.json",prefs);
            };
            var appearance=Design.Stack();appearance.Children.Add(motion);Design.Gap(appearance,5);
            appearance.Children.Add(Design.Label("Respeita a preferência do Windows e pausa as transições ao minimizar.",12,Design.Muted));
            Card(appearance);
            Sub("Monitoramento");
            var low=new CheckBox{IsChecked=prefs.LowImpactMonitoring,
                Content=Design.Label("Atualizar a telemetria a cada 6 segundos durante jogos detectados",13)};
            low.Click+=(s,e)=>{prefs.LowImpactMonitoring=low.IsChecked==true;store.Save("perfis.json",prefs);};
            Card(low);BoosterControls();
            Sub("Atualizações");
            var beta=new CheckBox{IsChecked=includeBeta,Content=Design.Label("Incluir releases Beta",13)};
            beta.Click+=(s,e)=>{includeBeta=beta.IsChecked==true;availableRelease=null;releaseStatus="";Navigate("Configurações");};
            Card(beta);
            body.Children.Add(Toolbar(Design.Button("Consultar releases no GitHub",()=>Work("Consultar atualizações",async()=>{
                using(var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25)))
                    availableRelease=await Releases.CheckAsync(includeBeta,timeout.Token);
                releaseStatus=availableRelease==null?"Nenhuma release neste canal.":
                    (availableRelease.prerelease?"Beta   ":"Stable   ")+availableRelease.tag_name+
                    (ReleaseVersions.Compare(availableRelease.tag_name,ReleaseVersions.Current)>0?"   ·   Atualização disponível":"   ·   Versão atual ou anterior");
                Navigate("Configurações");
            }),true),Design.Button("Abrir página de releases",()=>OpenSettings(Releases.Page))));
            if(!string.IsNullOrEmpty(releaseStatus))Card(Design.Label(releaseStatus,14));
            if(availableRelease==null)return;
            if(!string.IsNullOrWhiteSpace(availableRelease.body))body.Children.Add(ResultBox(availableRelease.body));
            var assets=(availableRelease.assets??new System.Collections.Generic.List<ReleaseAsset>()).Where(Releases.CanDownload).ToList();
            if(assets.Count==0){Card(Design.Label("A release não oferece um EXE ou ZIP com digest SHA-256 para download verificado.",13,Design.Muted));return;}
            var select=new ComboBox{ItemsSource=assets,SelectedIndex=0,MinWidth=270};body.Children.Add(select);Design.Gap(body,6);
            body.Children.Add(Design.Button("Escolher destino e baixar",()=>{
                var chosen=select.SelectedItem as ReleaseAsset;if(chosen==null)return;
                var save=new SaveFileDialog{FileName=chosen.name,AddExtension=false,OverwritePrompt=false};
                if(save.ShowDialog(this)==true)DownloadRelease(chosen,save.FileName);
            }));
        }
        void DownloadRelease(ReleaseAsset selected,string path)
        {
            Work("Baixar atualização verificada",async()=>{
                using(var cancel=new CancellationTokenSource(TimeSpan.FromMinutes(10)))
                {
                    downloadCancellation=cancel;
                    var panel=Design.Stack();panel.Children.Add(Design.Label(selected.name,15,null,true));Design.Gap(panel,10);
                    var bar=new ProgressBar{Height=12,Minimum=0,Maximum=100,Foreground=Design.Red};panel.Children.Add(bar);Design.Gap(panel,8);
                    panel.Children.Add(Design.Button("Cancelar download",()=>cancel.Cancel()));
                    var dialog=new Window{Title="Baixar atualização",Owner=this,Width=450,Height=160,ResizeMode=ResizeMode.NoResize,
                        WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=Design.Box(panel,new Thickness(14))};
                    bool completed=false;
                    dialog.Closing+=(s,e)=>{if(!completed){e.Cancel=true;cancel.Cancel();}};
                    dialog.Show();
                    try
                    {
                        var result=await Releases.DownloadAsync(selected,path,new Progress<int>(p=>bar.Value=p),cancel.Token);
                        releaseStatus=result+"\nArquivo salvo em "+path;
                        Navigate("Configurações");
                    }
                    finally{completed=true;dialog.Close();downloadCancellation=null;}
                }
            });
        }
    }
}
