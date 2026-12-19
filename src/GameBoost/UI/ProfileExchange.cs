using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        void ProfileTransferPanel()
        {
            var name=SearchBox("Nome do perfil personalizado");
            body.Children.Add(name);Design.Gap(body,6);
            body.Children.Add(Toolbar(
                Design.Button("Salvar cópia do perfil atual",()=>{
                    var title=name.Text.Trim();
                    if(title.Length==0||title.Length>60||prefs.Profiles.Any(p=>p.Name.Equals(title,StringComparison.OrdinalIgnoreCase)))
                    {MessageBox.Show(this,"Informe um nome novo de até 60 caracteres.","Novo perfil");return;}
                    AddProfile(new Profile{Name=title,Approved=prefs.Current.Approved.ToList()});
                }),
                Design.Button("Exportar perfil atual",()=>{
                    var dialog=new SaveFileDialog{Filter="Perfil JSON (*.json)|*.json",FileName="gameboost-perfil.json"};
                    if(dialog.ShowDialog(this)==true)LocalExchange.Write(dialog.FileName,prefs.Current);
                }),
                Design.Button("Importar perfil",()=>{
                    var dialog=new OpenFileDialog{Filter="Perfil JSON (*.json)|*.json",CheckFileExists=true};
                    if(dialog.ShowDialog(this)!=true)return;
                    var incoming=LocalExchange.Read<Profile>(dialog.FileName,256*1024);
                    var title=incoming==null?"":(incoming.Name??"").Trim();
                    if(title.Length==0||title.Length>60||prefs.Profiles.Any(p=>p.Name.Equals(title,StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Este perfil está sem nome válido ou já existe. Escolha um nome diferente no arquivo.");
                    var allowed=new HashSet<string>(catalog.Where(o=>o.Severity=="Seguro"||o.Severity=="Condicional").Select(o=>o.Id));
                    incoming.Name=title;
                    incoming.Approved=(incoming.Approved??new List<string>()).Where(id=>allowed.Contains(id)).Distinct().ToList();
                    if(Confirm("Importar perfil","Adicionar \""+title+"\" com "+incoming.Approved.Count+
                       " ajustes reconhecidos? A aplicação permanece disponível apenas pelo comando Otimizar agora."))AddProfile(incoming);
                })));
        }
        void AddProfile(Profile profile)
        {
            prefs.Profiles.Add(profile);prefs.Selected=profile.Name;
            store.Save("perfis.json",prefs);Navigate("Perfis");
        }
        void BackupTransferPanel()
        {
            var groups=engine.Journal.Where(c=>c.Status!="Restaurado").Select(engine.GroupOf).Distinct().OrderBy(s=>s).ToList();
            var category=new ComboBox{ItemsSource=groups,SelectedIndex=groups.Count==0?-1:0,Width=205};
            var row=Design.Row();row.Children.Add(category);Design.Gap(row,8);
            row.Children.Add(Design.Button("Restaurar módulo",()=>{
                if(category.SelectedItem!=null)Undo(engine.Journal.Where(c=>c.Status!="Restaurado"&&Equals(engine.GroupOf(c),category.SelectedItem))
                    .Reverse().ToList());
            }));body.Children.Add(row);Design.Gap(body,6);
            body.Children.Add(Toolbar(Design.Button("Exportar backup",()=>{
                var dialog=new SaveFileDialog{Filter="Backup JSON (*.json)|*.json",FileName="gameboost-backup.json"};
                if(dialog.ShowDialog(this)==true)BackupExchange.Export(store,dialog.FileName,engine.Journal);
            }),Design.Button("Importar backup local",()=>{
                var dialog=new OpenFileDialog{Filter="Backup JSON (*.json)|*.json",CheckFileExists=true};
                if(dialog.ShowDialog(this)!=true)return;
                if(!Confirm("Importar backup","Registrar ajustes compatíveis deste backup verificado? Os valores atuais do Windows serão apenas consultados."))return;
                Work("Importar backup",async()=>{
                    int count=await Task.Run(()=>engine.Import(BackupExchange.Read(store,dialog.FileName)));
                    Navigate("Restauração");MessageBox.Show(this,count+" backups compatíveis registrados.","Backup");
                });
            })));
        }
    }
}
