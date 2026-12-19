using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Forms=System.Windows.Forms;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        Forms.NotifyIcon tray;
        readonly EcoMode ecoMode=new EcoMode();
        const string StartupKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string StartupName="GameBoostPC";
        void ConfigureTray()
        {
            StateChanged+=(s,e)=>{
                if(WindowState==WindowState.Minimized && prefs.MinimizeToTray)HideInTray();
            };
        }
        void HideInTray()
        {
            if(tray==null)
            {
                tray=new Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Application,Text="GameBoost PC"};
                var menu=new Forms.ContextMenuStrip();
                menu.Items.Add("Abrir GameBoost PC",null,(s,e)=>Dispatcher.Invoke(ShowFromTray));
                menu.Items.Add("Sair e restaurar sessão",null,(s,e)=>Dispatcher.Invoke(Close));
                tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>Dispatcher.Invoke(ShowFromTray);
            }
            tray.Visible=true;Hide();
            if(prefs.EcoInTray && Environment.OSVersion.Version.Build>=22000 && !ecoMode.Enable())
                store.Log("EcoQoS indisponível para o GameBoost PC.");
        }
        void ShowFromTray()
        {
            ecoMode.Restore();Show();WindowState=WindowState.Normal;Activate();
            if(tray!=null)tray.Visible=false;
        }
        void DisposeTray()
        {
            if(tray==null)return;
            ecoMode.Restore();
            tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();tray=null;
        }
        void BoosterControls()
        {
            var bar=Toolbar(Design.Button("Minimizar para a bandeja",HideInTray));
            var minimize=new CheckBox{IsChecked=prefs.MinimizeToTray,Content=Design.Label("Usar bandeja ao minimizar",13),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,16,5)};
            minimize.Click+=(s,e)=>{prefs.MinimizeToTray=minimize.IsChecked==true;store.Save("perfis.json",prefs);};
            bar.Children.Add(minimize);
            if(Environment.OSVersion.Version.Build>=22000)
            {
                var eco=new CheckBox{IsChecked=prefs.EcoInTray,Content=Design.Label("EcoQoS na bandeja",13),
                    ToolTip="Reduz a prioridade energética do próprio GameBoost enquanto estiver na bandeja.",
                    VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,16,5)};
                eco.Click+=(s,e)=>{prefs.EcoInTray=eco.IsChecked==true;store.Save("perfis.json",prefs);};
                bar.Children.Add(eco);
            }
            using(var run=RegistryReads.Open(Registry.CurrentUser,StartupKey))
            {
                var exe=Path.Combine(AppContext.BaseDirectory,"GameBoost.exe");
                var active=run!=null && run.GetValue(StartupName)!=null;
                var startup=new CheckBox{IsChecked=active,IsEnabled=File.Exists(exe)||active,Content=Design.Label("Iniciar com o Windows",13),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(3,0,0,5)};
                startup.Click+=(s,e)=>{
                    bool enable=startup.IsChecked==true;
                    if(!Confirm("Inicialização do GameBoost",enable?"Iniciar o GameBoost PC automaticamente ao entrar nesta conta?":"Remover o GameBoost PC da inicialização desta conta?"))
                    {startup.IsChecked=!enable;return;}
                    using(var key=Registry.CurrentUser.CreateSubKey(StartupKey))
                    {
                        var previous=key.GetValue(StartupName) as string;
                        if(previous!=null && (!previous.StartsWith("\"",StringComparison.Ordinal) || !previous.EndsWith("\\GameBoost.exe\"",StringComparison.OrdinalIgnoreCase)))
                            throw new InvalidOperationException("A entrada de inicialização existente usa outro comando.");
                        store.Save("inicializacao-backup.json",previous??"ausente");
                        if(enable)key.SetValue(StartupName,"\""+exe+"\"",RegistryValueKind.String);
                        else key.DeleteValue(StartupName,false);
                        if((key.GetValue(StartupName)!=null)!=enable)throw new InvalidOperationException("Inicialização não confirmada pelo Windows.");
                    }
                    store.Log(enable?"Inicialização do GameBoost ativada":"Inicialização do GameBoost desativada");
                };
                bar.Children.Add(startup);
            }
            body.Children.Add(bar);
        }
        void AddSchedulingControls(StackPanel panel,GameRule rule)
        {
            Design.Gap(panel,8);
            var priority=new CheckBox{IsChecked=rule.AboveNormal,Content=Design.Label("Prioridade acima do normal neste jogo",13)};
            priority.Click+=(s,e)=>{
                if(priority.IsChecked==true&&!Confirm("Prioridade por jogo","Autorizar prioridade acima do normal para este executável? Teste quando houver disputa de CPU medida. Outros aplicativos podem perder tempo de execução."))
                {priority.IsChecked=false;return;}
                rule.AboveNormal=priority.IsChecked==true;store.Save("perfis.json",prefs);
                if(!rule.AboveNormal)Work("Conciliar prioridade",async()=>await Task.Run((Action)booster.RestoreScheduling));
            };
            panel.Children.Add(priority);
            Design.Gap(panel,7);
            var affinity=SearchBox("Máscara hexadecimal da afinidade. Vazio usa a afinidade padrão.");
            affinity.Width=205;affinity.Text=rule.AffinityMask==0?"":unchecked((ulong)rule.AffinityMask).ToString("X");
            var row=Design.Row();row.Children.Add(affinity);Design.Gap(row,7);
            row.Children.Add(Design.Button("Salvar afinidade",()=>{
                long mask;
                try{mask=GameScheduling.ParseMask(affinity.Text);}catch(InvalidOperationException ex){MessageBox.Show(ex.Message);return;}
                if(mask!=0&&!Confirm("Afinidade por jogo","Autorizar a máscara 0x"+unchecked((ulong)mask).ToString("X")+" para este jogo? Limitar CPUs pode piorar desempenho e latência. Compare após medir."))
                    return;
                rule.AffinityMask=mask;store.Save("perfis.json",prefs);
                Work("Conciliar afinidade",async()=>await Task.Run((Action)booster.RestoreScheduling));
            }));panel.Children.Add(row);
        }
    }
}
