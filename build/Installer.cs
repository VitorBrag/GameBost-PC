using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.Security.Cryptography;
using System.IO.Compression;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalador do GameBoost PC")]
[assembly: AssemblyProduct("GameBoost PC")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyInformationalVersion("3.0.0-beta.7")]

internal static class Setup
{
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","GameBoost PC");
    static readonly string Shortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"GameBoost PC.lnk");
    const string UninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\GameBoostPC";
    static string Self {get{return Assembly.GetExecutingAssembly().Location;}}
    static Stream Payload(){return typeof(Setup).Assembly.GetManifestResourceStream("GameBoost.zip");}
    static string Digest(Stream stream){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(stream)).Replace("-","");}
    static void Guard(string path)
    {
        for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
            if(d.Exists && (d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Pasta redirecionada não permitida: "+d.FullName);
    }
    static void CheckEntry(ZipArchiveEntry e)
    {
        if(e.Name!=e.FullName||e.Name.Contains(":")||e.Name=="."||e.Name==".."||e.Name.Length==0)throw new InvalidDataException("Caminho inválido no pacote.");
    }
    static string Verify()
    {
        using(var payload=Payload())
        using(var digest=new StreamReader(typeof(Setup).Assembly.GetManifestResourceStream("GameBoost.sha256")))
            if(Digest(payload)!=digest.ReadToEnd().Trim())throw new InvalidDataException("O pacote de instalação está corrompido.");
        using(var file=Payload())
        using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
        {
            if(zip.GetEntry("GameBoost.exe")==null)throw new InvalidDataException("Pacote incompleto.");
            foreach(var entry in zip.Entries){CheckEntry(entry);using(var input=entry.Open())Digest(input);}
            return zip.GetEntry("GameBoost.runtimeconfig.json")==null?"Runtime .NET 10 incluído":"Requer .NET Desktop Runtime 10 x64";
        }
    }
    static void Extract(string destination)
    {
        Guard(destination);Directory.CreateDirectory(destination);
        using(var file=Payload())
        using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
        foreach(var entry in zip.Entries)
        {
            CheckEntry(entry);var path=Path.Combine(destination,entry.Name);
            if(File.Exists(path))
            {
                using(var existing=File.OpenRead(path))
                using(var input=entry.Open())if(Digest(existing)==Digest(input))continue;
                throw new IOException("Arquivo existente diverge do pacote: "+entry.Name);
            }
            using(var input=entry.Open())
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
        }
    }
    static void Install()
    {
        Verify();Guard(Root);Directory.CreateDirectory(Root);
        string id;using(var payload=Payload())id=Digest(payload).Substring(0,16);
        var release=Path.Combine(Root,"release-"+id);
        if(!Directory.Exists(release))
        {
            var staging=Path.Combine(Root,"preparacao-"+Guid.NewGuid().ToString("N"));
            Extract(staging);Directory.Move(staging,release);
        }else Extract(release);
        string exe=Path.Combine(release,"GameBoost.exe");
        string maintenance=Path.Combine(Root,"GameBoost-Setup.exe");
        if(!string.Equals(Self,maintenance,StringComparison.OrdinalIgnoreCase))
        {
            var next=Path.Combine(Root,"setup-"+Guid.NewGuid().ToString("N")+".tmp");File.Copy(Self,next);
            if(File.Exists(maintenance))File.Replace(next,maintenance,null);else File.Move(next,maintenance);
        }
        var type=Type.GetTypeFromProgID("WScript.Shell",true);
        dynamic shell=Activator.CreateInstance(type);dynamic link=shell.CreateShortcut(Shortcut);
        link.TargetPath=exe;link.WorkingDirectory=release;link.Description="GameBoost PC";link.IconLocation=exe+",0";link.Save();
        using(var key=Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            key.SetValue("DisplayName","GameBoost PC");key.SetValue("DisplayVersion","3.0.0-beta.7");key.SetValue("Publisher","GameBoost PC");
            key.SetValue("DisplayIcon",exe);key.SetValue("InstallLocation",Root);
            key.SetValue("UninstallString","\""+maintenance+"\" --uninstall");
        }
    }
    static void Remove()
    {
        Guard(Root);
        if(!Directory.Exists(Root))return;
        if(MessageBox.Show("Remover o aplicativo e o atalho? Seus perfis e backups continuarão na pasta de dados. Para desfazer ajustes do Windows, use Restauração no aplicativo antes de desinstalar.","Desinstalar GameBoost PC",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        string[] names={"GameBoost.exe","GameBoost.dll","GameBoost.runtimeconfig.json","GameBoost.deps.json","GameBoost.pdb"};
        foreach(string folder in Directory.EnumerateDirectories(Root,"release-*"))
        {
            Guard(folder);
            foreach(var n in names){var file=Path.Combine(folder,n);if(File.Exists(file))File.Delete(file);}
            if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
        }
        var maintenance=Path.Combine(Root,"GameBoost-Setup.exe");
        if(File.Exists(maintenance))File.Delete(maintenance);
        if(File.Exists(Shortcut))File.Delete(Shortcut);Registry.CurrentUser.DeleteSubKey(UninstallKey,false);
        if(!Directory.EnumerateFileSystemEntries(Root).Any())Directory.Delete(Root);
        MessageBox.Show("Desinstalação concluída.","GameBoost PC");
    }
    [STAThread]static int Main(string[] args)
    {
        try
        {
            if(args.Length==1 && args[0]=="--verify"){Verify();return 0;}
            Application.EnableVisualStyles();
            if(args.Length==1 && args[0]=="--uninstall")
            {
                if(string.Equals(Self,Path.Combine(Root,"GameBoost-Setup.exe"),StringComparison.OrdinalIgnoreCase))
                {
                    var temp=Path.Combine(Path.GetTempPath(),"GameBoost-Uninstall-"+Guid.NewGuid().ToString("N")+".exe");File.Copy(Self,temp);
                    using(var p=Process.Start(new ProcessStartInfo(temp,"--uninstall"){UseShellExecute=false})){}return 0;
                }
                Remove();return 0;
            }
            var f=new Form {Text="Instalar GameBoost PC",ClientSize=new Size(520,285),FormBorderStyle=FormBorderStyle.FixedDialog,
                StartPosition=FormStartPosition.CenterScreen,MaximizeBox=false,BackColor=Color.FromArgb(22,23,27),ForeColor=Color.White,
                Font=new Font("Segoe UI",10),Icon=Icon.ExtractAssociatedIcon(Self)};
            f.Controls.Add(new Label{Text="GameBoost PC",Font=new Font("Segoe UI",23,FontStyle.Bold),Location=new Point(24,24),Size=new Size(470,52)});
            string mode=Verify();
            f.Controls.Add(new Label{Text="3.0 — Ultimate Beta   /   Windows x64\n"+mode+"\n\nInstalação para este usuário em\n"+Root,Location=new Point(28,90),Size=new Size(465,105)});
            var button=new Button{Text="Instalar aplicativo",Location=new Point(27,211),Size=new Size(190,42),FlatStyle=FlatStyle.Flat,
                ForeColor=Color.Black,BackColor=Color.FromArgb(255,83,90)};button.FlatAppearance.BorderSize=0;
            button.Click+=(s,e)=>{button.Enabled=false;try{Install();MessageBox.Show("Instalação concluída. Abra GameBoost PC pelo menu Iniciar.","GameBoost PC");f.Close();}catch(Exception error){MessageBox.Show(error.Message,"Instalação incompleta");button.Enabled=true;}};
            f.Controls.Add(button);Application.Run(f);return 0;
        }catch(Exception e){if(args.Contains("--verify"))return 1;MessageBox.Show(e.Message,"GameBoost PC");return 1;}
    }
}
