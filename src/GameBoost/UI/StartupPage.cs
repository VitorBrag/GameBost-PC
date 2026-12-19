using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        List<StartupEntry> startup;
        void StartupPage()
        {
            Heading("Startup Manager","Revise a inicialização, as tarefas agendadas e os serviços.",Design.Button("Ler inicialização",()=>{
                Work("Inventário de inicialização",async()=>{startup=await Task.Run((Func<List<StartupEntry>>)StartupInventory.Read);Navigate("Startup Manager");});
            },true));
            if(startup==null)return;
            var search=SearchBox("Pesquisar nome, categoria, local ou estado");
            body.Children.Add(search);Design.Gap(body,7);
            var list=new DataGrid{IsReadOnly=true,AutoGenerateColumns=false,EnableRowVirtualization=true,Height=410,
                Foreground=Design.Text,Background=Design.Surface,RowBackground=Design.Surface,AlternatingRowBackground=Design.Bg};
            var labels=new[]{new object[]{"Entrada","Name",200},new object[]{"Tipo","Kind",105},new object[]{"Estado","State",135},
                new object[]{"Local","Location",205},new object[]{"Executável","Path",360}};
            foreach(var label in labels)
                list.Columns.Add(new DataGridTextColumn{Header=label[0],Width=(int)label[2],Binding=new Binding((string)label[1]){TargetNullValue="—"}});
            var result=Design.Label("",13,Design.Muted);
            Action filter=()=>list.ItemsSource=startup.Where(t=>(t.Name+" "+t.State+" "+t.Kind+" "+t.Location).IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
            search.TextChanged+=(s,e)=>filter();filter();
            body.Children.Add(Toolbar(
                Design.Button("Ver fabricante e assinatura",()=>{
                    var item=list.SelectedItem as StartupEntry;
                    if(item!=null)Work("Inspecionar inicialização",async()=>result.Text=await Task.Run(()=>StartupInventory.Inspect(item)));
                }),
                Design.Button("Abrir ajuste selecionado",()=>{
                    var item=list.SelectedItem as StartupEntry;
                    var option=item==null?null:catalog.FirstOrDefault(o=>o.Id==item.OptionId&&(o.Severity!="Incompatível"||engine.Journal.Any(c=>c.Id==o.Id&&c.Status!="Restaurado")));
                    if(option==null){MessageBox.Show(this,"A entrada está disponível para consulta. O aplicativo não possui um ajuste reversível aprovado para ela.","Inicialização");return;}
                    body.Children.Clear();Heading("Revisar ajuste de inicialização","Consulte o estado e os riscos desta entrada.",Design.Button("Voltar",()=>Navigate("Startup Manager")));
                    OptionCard(option);
                }),
                Design.Button("Controles do Windows",()=>OpenSettings("ms-settings:startupapps"))));
            body.Children.Add(result);Design.Gap(body,7);body.Children.Add(list);
        }
    }
}
