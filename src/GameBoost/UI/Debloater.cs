using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        AppInventory apps;
        readonly HashSet<InstalledApp> appSelection=new HashSet<InstalledApp>();
        readonly Dictionary<string,ImageSource> appIcons=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern uint ExtractIconEx(string path,int index,IntPtr large,out IntPtr small,uint count);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);

        ImageSource AppIcon(string path)
        {
            if(string.IsNullOrWhiteSpace(path))return null;
            ImageSource image;
            if(appIcons.TryGetValue(path,out image))return image;
            try
            {
                var file=Environment.ExpandEnvironmentVariables(path.Trim().TrimStart('@','"'));
                int index=0,comma=file.LastIndexOf(',');
                if(comma>=0 && int.TryParse(file.Substring(comma+1).Trim(),out index))file=file.Substring(0,comma);
                file=file.Trim('"');
                if(Trust.Local(file))
                {
                    if(!File.Exists(file) && string.Equals(Path.GetExtension(file),".png",StringComparison.OrdinalIgnoreCase) && Directory.Exists(Path.GetDirectoryName(file)))
                        file=Directory.EnumerateFiles(Path.GetDirectoryName(file),Path.GetFileNameWithoutExtension(file)+".*.png").FirstOrDefault()??file;
                    if(File.Exists(file) && string.Equals(Path.GetExtension(file),".png",StringComparison.OrdinalIgnoreCase))
                    {
                        var png=new BitmapImage();png.BeginInit();png.UriSource=new Uri(file);png.DecodePixelWidth=32;png.CacheOption=BitmapCacheOption.OnLoad;png.EndInit();png.Freeze();image=png;
                    }
                    else if(File.Exists(file))
                    {
                        IntPtr icon;
                        if(ExtractIconEx(file,index,IntPtr.Zero,out icon,1)>0 && icon!=IntPtr.Zero)
                            try{image=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(24,24));image.Freeze();}
                            finally{DestroyIcon(icon);}
                    }
                }
            }catch(SystemException){}
            appIcons[path]=image;return image;
        }
        static WrapPanel Toolbar(params Button[] buttons)
        {
            var bar=new WrapPanel();
            foreach(var button in buttons){button.Margin=new Thickness(0,0,7,6);bar.Children.Add(button);}
            return bar;
        }
        static TextBox SearchBox(string help)
        {
            return new TextBox{Padding=new Thickness(8),ToolTip=help,Background=Design.Surface,Foreground=Design.Text,
                BorderBrush=Design.Line,CaretBrush=Design.Text,MinWidth=190};
        }
        void LoadApps()
        {
            Work("Inventário de aplicativos",async()=>{apps=await Task.Run((Func<AppInventory>)Apps.Read);
                appSelection.Clear();appIcons.Clear();Navigate("Debloat");});
        }
        void DebloaterPage()
        {
            Heading("Debloater","Aplicativos instalados nesta conta e programas desktop registrados.",Design.Button("Atualizar inventário",LoadApps,true));
            if(apps==null)
            {
                Card(Design.Label("O inventário é carregado ao abrir esta tela.",13,Design.Muted));
                if(IsLoaded)Dispatcher.BeginInvoke(new Action(()=>{if(page=="Debloat" && apps==null)LoadApps();}));
                return;
            }
            if(!string.IsNullOrEmpty(apps.Warning))Card(Design.Label(apps.Warning,13,Design.Red));
            var search=SearchBox("Filtrar por nome, fabricante ou descrição");
            var filter=new ComboBox{ItemsSource=new[]{"Todas as categorias"}.Concat(apps.Items.Select(a=>a.Category).Distinct().OrderBy(c=>c)),SelectedIndex=0,MinWidth=163};
            var controls=Design.Columns(-1,10,190);Design.Put(controls,search,0);Design.Put(controls,filter,2);
            body.Children.Add(Design.Label("Pesquisar aplicativos",12,Design.Muted));Design.Gap(body,5);body.Children.Add(controls);Design.Gap(body,10);
            var count=Design.Label("",12,Design.Muted);
            var list=Design.Stack();
            int offset=0;
            var previous=Design.Button("‹ Anterior",()=>{});var next=Design.Button("Próxima ›",()=>{});
            var statusPage=Design.Label("",12,Design.Muted);
            Func<InstalledApp,bool> eligible=a=>a.CanRemove || catalog.Any(o=>o.Id==a.DisableId && o.Group!="Ausente");
            Action render=()=>{
                list.Children.Clear();
                var visible=apps.Items.Where(a=>(filter.SelectedIndex==0||Equals(filter.SelectedItem,a.Category))&&
                    (a.Name+" "+a.Publisher+" "+a.Description).IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0)
                    .OrderBy(a=>!eligible(a)).ThenBy(a=>a.Name).ToList();
                count.Text=apps.Items.Count+" detectados   ·   "+visible.Count+" neste filtro   ·   "+appSelection.Count+" selecionados";
                previous.IsEnabled=offset>0;next.IsEnabled=offset+25<visible.Count;
                statusPage.Text=visible.Count==0?"Nenhum resultado":"Página "+(offset/25+1)+" de "+((visible.Count+24)/25);
                foreach(var entry in visible.Skip(offset).Take(25))
                {
                    var row=Design.Columns(28,42,-1,140);
                    var check=new CheckBox{IsChecked=appSelection.Contains(entry),IsEnabled=eligible(entry),VerticalAlignment=VerticalAlignment.Center};
                    System.Windows.Automation.AutomationProperties.SetName(check,entry.Name);
                    check.Click+=(s,e)=>{
                        if(check.IsChecked==true)appSelection.Add(entry);else appSelection.Remove(entry);
                        count.Text=apps.Items.Count+" detectados   ·   "+visible.Count+" neste filtro   ·   "+appSelection.Count+" selecionados";
                    };Design.Put(row,check,0);
                    var icon=AppIcon(entry.Icon);
                    Design.Put(row,icon==null?(UIElement)Design.Icon("\uECAA",19,Design.Muted):new Image{Source=icon,Width=23,Height=23,HorizontalAlignment=HorizontalAlignment.Left},1);
                    var info=Design.Stack();info.Children.Add(Design.Label(entry.Name,15,null,true));
                    info.Children.Add(Design.Label((entry.Publisher??"Fabricante indisponível")+"  ·  "+(entry.SizeKB.HasValue?(entry.SizeKB.Value/1024d).ToString("0.0")+" MB":"Tamanho indisponível"),11,Design.Muted));
                    if(!string.IsNullOrWhiteSpace(entry.Description) && !entry.Description.StartsWith("ms-resource:",StringComparison.OrdinalIgnoreCase))
                        info.Children.Add(Design.Label(entry.Description,12,Design.Muted));
                    Design.Put(row,info,2);
                    var badge=Design.Label(entry.CanRemove?"Removível":eligible(entry)?"Desativação disponível":"Protegido nesta ferramenta",11,entry.CanRemove?Design.Green:Design.Muted);
                    badge.ToolTip=entry.CanRemove?entry.Recovery:entry.Category;badge.Margin=new Thickness(8,0,0,0);Design.Put(row,badge,3);
                    var box=Design.Box(row,new Thickness(11));box.Margin=new Thickness(0,0,0,6);list.Children.Add(box);
                }
            };
            search.TextChanged+=(s,e)=>{offset=0;render();};
            filter.SelectionChanged+=(s,e)=>{offset=0;render();};
            previous.Click+=(s,e)=>{offset-=25;render();};
            next.Click+=(s,e)=>{offset+=25;render();};
            body.Children.Add(Toolbar(
                Design.Button("Marcar elegíveis",()=>{appSelection.UnionWith(apps.Items.Where(eligible));render();}),
                Design.Button("Desmarcar todos",()=>{appSelection.Clear();render();}),
                Design.Button("Selecionar recomendados",()=>{appSelection.Clear();appSelection.UnionWith(apps.Items.Where(a=>a.Recommended));render();}),
                Design.Button("Desativar seleção",DisableApps),
                Design.Button("Remover seleção",RemoveApps,true),
                Design.Button("Histórico e reinstalação",AppHistory),
                Design.Button("Aplicativos do Windows",()=>OpenSettings("ms-settings:appsfeatures"))));
            body.Children.Add(count);Design.Gap(body,9);body.Children.Add(Toolbar(previous,next));body.Children.Add(statusPage);Design.Gap(body,7);
            body.Children.Add(list);render();
        }
        static void OpenSettings(string uri)
        {
            using(var launch=Process.Start(new ProcessStartInfo(uri){UseShellExecute=true})){}
        }
        void DisableApps()
        {
            var eligible=catalog.Where(o=>o.Group!="Ausente" && appSelection.Any(a=>a.DisableId==o.Id)).ToList();
            if(eligible.Count==0){MessageBox.Show("A seleção não contém aplicativos com desativação suportada.");return;}
            if(Confirm("Desativar aplicativos","Alterar a inicialização ou atividade em segundo plano dos itens abaixo?\n\n"+string.Join("\n",eligible.Select(o=>o.Title))))
                ApplyOptions(eligible,false);
        }
        void RemoveApps()
        {
            var selected=appSelection.Where(a=>a.CanRemove).OrderBy(a=>a.Name).ToArray();
            if(selected.Length==0){MessageBox.Show("A seleção não contém aplicativos removíveis nesta ferramenta.");return;}
            if(!Confirm("Confirmar remoção","Remover os pacotes abaixo desta conta? A configuração e os dados do aplicativo podem ser perdidos.\n\n"+
                string.Join("\n\n",selected.Select(a=>a.Name+" • "+a.Recovery))))return;
            Work("Remoção de aplicativos",async()=>{
                var message=await Task.Run(()=>{
                    var journal=store.Read("remocoes.json",()=>new List<AppRemoval>());
                    var results=new List<string>();
                    foreach(var app in selected)
                    {
                        var entry=new AppRemoval{App=app,Date=DateTime.Now,Result="Pendente"};
                        journal.Add(entry);store.Save("remocoes.json",journal);
                        try{Apps.Remove(app);entry.Result="Removido";}
                        catch(Exception ex){entry.Result="Resultado não confirmado • "+ex.Message;}
                        store.Save("remocoes.json",journal);store.Log("Debloater • "+app.Name+" • "+entry.Result);
                        results.Add(app.Name+" • "+entry.Result);
                    }
                    return string.Join("\n",results);
                });
                apps=await Task.Run((Func<AppInventory>)Apps.Read);appSelection.Clear();Navigate("Debloat");
                MessageBox.Show(this,message,"Resultado da remoção");
            });
        }
        void AppHistory()
        {
            body.Children.Clear();
            Heading("Remoções e reinstalação","Histórico registrado para esta conta.",Design.Button("Voltar ao Debloater",()=>Navigate("Debloat")));
            var rows=store.Read("remocoes.json",()=>new List<AppRemoval>());
            if(rows.Count==0)Card(Design.Label("Nenhuma remoção foi solicitada."));
            foreach(var entry in rows.AsEnumerable().Reverse())
            {
                var p=Design.Stack();
                p.Children.Add(Design.Label(entry.App.Name,15,null,true));
                p.Children.Add(Design.Label(entry.Date.ToString("g")+"  ·  "+entry.Result,12,Design.Muted));
                p.Children.Add(Design.Label(entry.App.Recovery,12,Design.Muted));
                var id=entry.App.StoreId;
                if(!string.IsNullOrEmpty(id) && System.Text.RegularExpressions.Regex.IsMatch(id,@"^[A-Z0-9]{12}$"))
                {
                    Design.Gap(p,6);p.Children.Add(Design.Button("Abrir página de reinstalação",()=>OpenSettings("ms-windows-store://pdp/?productid="+id)));
                }
                Card(p);
            }
        }
    }
}
