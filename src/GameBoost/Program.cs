using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Globalization;

namespace GameBoost
{
    public static class Program
    {
        [STAThread] public static void Main()
        {
            Thread.CurrentThread.CurrentCulture=new CultureInfo("pt-BR");
            Thread.CurrentThread.CurrentUICulture=new CultureInfo("pt-BR");
            bool owner;
            using (var mutex=new Mutex(true,@"Local\GameBoostPC.Desktop.v1",out owner))
            {
                if(!owner){MessageBox.Show("O GameBoost PC já está em execução.","GameBoost PC");return;}
                try
                {
                    var store=new Store(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GameBoost PC","Dados"));
                    var app=new Application();
                    app.DispatcherUnhandledException+=(s,e)=>{store.Log("Erro • "+e.Exception.Message);MessageBox.Show(e.Exception.Message,"GameBoost PC");e.Handled=true;};
                    Design.Theme(app);app.Run(new MainWindow(store));
                }catch(Exception e){MessageBox.Show("Falha ao iniciar. Os arquivos de dados foram preservados.\n\n"+e.Message,"GameBoost PC");}
            }
        }
    }
}
