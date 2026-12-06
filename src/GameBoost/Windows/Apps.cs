using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed class InstalledApp
    {
        public string Name {get;set;}
        public string Family {get;set;}
        public string Package {get;set;}
        public string Publisher {get;set;}
        public string Description {get;set;}
        public string Icon {get;set;}
        public string Category {get;set;}
        public string StoreId {get;set;}
        public string DisableId {get;set;}
        public bool Protected {get;set;}
        public bool Recommended {get;set;}
        public long? SizeKB {get;set;}
        public bool CanRemove {get{return !Protected && !string.IsNullOrEmpty(Package) && Apps.KnownFamily(Family);}}
        public string Recovery {get{return string.IsNullOrEmpty(StoreId)?"Sem método de reinstalação confirmado":"Página da Microsoft Store disponível, sujeita ao catálogo e à região. Dados locais podem ser perdidos.";}}
    }

    public sealed class AppRemoval
    {
        public InstalledApp App {get;set;}
        public DateTime Date {get;set;}
        public string Result {get;set;}
    }

    public sealed class AppInventory
    {
        public readonly List<InstalledApp> Items = new List<InstalledApp>();
        public string Warning;
    }

    public static class Apps
    {
        static readonly string[] MicrosoftOffers={
            "Microsoft.549981C3F5F10|Cortana|Produtividade|9NFFX4SZZ23L|1",
            "Microsoft.MicrosoftOfficeHub|Microsoft 365 / Office Hub|Produtividade|9WZDNCRD29V9|1",
            "Microsoft.YourPhone|Vincular ao Celular|Comunicação|9NMPJ99VJBWV|0",
            "Microsoft.People|Pessoas|Comunicação|9NBLGGH10PG8|1",
            "Microsoft.WindowsMaps|Mapas|Informação||1",
            "Microsoft.BingNews|Notícias|Informação|9WZDNCRFHVFW|1",
            "Microsoft.BingWeather|Clima|Informação|9WZDNCRFJ3Q2|1",
            "Microsoft.GamingApp|Xbox|Jogos|9MV0B5HZVK9Z|0",
            "Microsoft.XboxApp|Xbox Console Companion|Jogos||0",
            "Microsoft.Windows.Photos|Fotos|Mídia|9WZDNCRFJBH4|0",
            "Microsoft.WindowsCamera|Câmera|Mídia|9WZDNCRFJBBG|0",
            "microsoft.windowscommunicationsapps|Email e Calendário|Produtividade||0",
            "Microsoft.WindowsAlarms|Relógio e Alarmes|Produtividade|9WZDNCRFJ3PR|1",
            "Microsoft.ZuneMusic|Groove / Media Player|Mídia|9WZDNCRFJ3PT|0",
            "Microsoft.WindowsFeedbackHub|Hub de Comentários|Informação|9NBLGGH4R32N|1",
            "MicrosoftCorporationII.QuickAssist|Assistência Rápida|Suporte|9P7BP5VNWKX5|0",
            "Clipchamp.Clipchamp|Clipchamp|Mídia|9P1J8S7CCWWT|1",
            "Microsoft.MicrosoftSolitaireCollection|Microsoft Solitaire Collection|Jogos|9WZDNCRFHWD2|1",
            "Microsoft.GetHelp|Obter Ajuda|Suporte|9PKDZBMV1H3T|0",
            "Microsoft.Getstarted|Dicas do Windows|Informação||1",
            "Microsoft.MicrosoftStickyNotes|Notas Autoadesivas|Produtividade|9NBLGGH4QGHW|0",
            "Microsoft.Todos|Microsoft To Do|Produtividade|9NBLGGH5R558|0",
            "Microsoft.WindowsSoundRecorder|Gravador de Som|Mídia|9WZDNCRFHWKN|0",
            "Microsoft.ZuneVideo|Filmes e TV|Mídia|9WZDNCRFJ3P2|0",
            "Microsoft.MicrosoftJournal|Microsoft Journal|Produtividade||0"
        };
        static readonly Dictionary<string,string[]> Offers = MicrosoftOffers.Select(line=>line.Split('|'))
            .ToDictionary(fields=>fields[0]+"_8wekyb3d8bbwe",StringComparer.OrdinalIgnoreCase);
        public static bool KnownFamily(string family){return family!=null && Offers.ContainsKey(family);}
        static string Quote(string value){return "'"+value.Replace("'","''")+"'";}

        const string InventoryScript=@"$packages=@(Get-AppxPackage -PackageTypeFilter Main,Framework,Resource,Bundle,Optional)
$depend=@{}
foreach($p in $packages){foreach($d in $p.Dependencies){$depend[[string]$d.PackageFullName]=$true}}
$start=@{}; if(Get-Command Get-StartApps -ErrorAction SilentlyContinue){
    Get-StartApps -ErrorAction SilentlyContinue | ForEach-Object {if($_.AppID -like '*!*'){$start[$_.AppID.Split('!')[0]]=$_.Name}}
}
$items=@(foreach($p in $packages){
    $logo=$null;$description=$null
    if(!$p.IsFramework -and !$p.IsResourcePackage){
       try{$m=Get-AppxPackageManifest -Package $p.PackageFullName; $logo=[string]$m.Package.Properties.Logo; $description=[string]$m.Package.Properties.Description}
       catch{}
    }
    $icon=$null
    if($logo -and $p.InstallLocation -and !$logo.StartsWith('ms-resource:')){$icon=Join-Path $p.InstallLocation ($logo -replace '/', '\')}
    $name=$start[$p.PackageFamilyName]; if(!$name){$name=$p.Name}
    [pscustomobject]@{Name=$name;Family=$p.PackageFamilyName;Package=$p.PackageFullName;Publisher=$p.Publisher;Icon=$icon;Description=$description;
        Protected=[bool]($p.IsFramework -or $p.IsResourcePackage -or $p.IsBundle -or $p.NonRemovable -or $depend.ContainsKey($p.PackageFullName) -or !$p.IsDevelopmentMode -and $p.SignatureKind -eq 'System')}
})
ConvertTo-Json -InputObject $items -Compress";
        public static AppInventory Read()
        {
            var inventory=new AppInventory();
            try
            {
                var json=Commands.ReadPS(InventoryScript);
                using(var bytes=new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    inventory.Items.AddRange((List<InstalledApp>)new DataContractJsonSerializer(typeof(List<InstalledApp>)).ReadObject(bytes));
            }
            catch(Exception ex){inventory.Warning="Inventário de pacotes parcial • "+ex.Message;}
            foreach(var item in inventory.Items)
            {
                string[] offer;
                if(Offers.TryGetValue(item.Family,out offer))
                {
                    if(item.Name==offer[0])item.Name=offer[1];
                    item.Category=offer[2];item.StoreId=offer[3];
                    item.Recommended=offer[4]=="1" && item.CanRemove;
                    if(string.IsNullOrWhiteSpace(item.Description) || item.Description.StartsWith("ms-resource:",StringComparison.OrdinalIgnoreCase))
                        item.Description="Aplicativo opcional da categoria "+offer[2].ToLowerInvariant()+".";
                }
                else{item.Category="Sistema e outros pacotes";item.Protected=true;}
                if(item.Family.StartsWith("Microsoft.YourPhone_",StringComparison.OrdinalIgnoreCase))
                    item.DisableId="phone.background";
            }
            foreach(var item in DesktopApps())inventory.Items.Add(item);
            return inventory;
        }
        static IEnumerable<InstalledApp> DesktopApps()
        {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var scope in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
            using(var root=RegistryKey.OpenBaseKey(scope,view))
            using(var uninstall=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
            {
                if(uninstall==null)continue;
                foreach(var id in uninstall.GetSubKeyNames())
                using(var app=uninstall.OpenSubKey(id))
                {
                    if(app==null)continue;
                    var name=app.GetValue("DisplayName") as string;
                    var publisher=app.GetValue("Publisher") as string;
                    if(string.IsNullOrWhiteSpace(name)||!seen.Add(name+"|"+publisher+"|"+app.GetValue("DisplayVersion")))continue;
                    string disable=null;
                    if(string.Equals(name,"Microsoft OneDrive",StringComparison.OrdinalIgnoreCase))disable="startup.OneDrive";
                    if(string.Equals(name,"Spotify",StringComparison.OrdinalIgnoreCase))disable="startup.Spotify";
                    if(string.Equals(name,"Microsoft Teams",StringComparison.OrdinalIgnoreCase))disable="startup.Microsoft Teams";
                    var comment=app.GetValue("Comments") as string;
                    yield return new InstalledApp{Name=name,Publisher=publisher,Protected=true,Category="Aplicativos desktop",
                        DisableId=disable,Icon=app.GetValue("DisplayIcon") as string,
                        Description=comment??"Aplicativo Win32. O Windows gerencia o desinstalador do fabricante.",
                        SizeKB=app.GetValue("EstimatedSize") is int?(long?)(uint)(int)app.GetValue("EstimatedSize"):null};
                }
            }
        }

        public static void Remove(InstalledApp app)
        {
            if(!app.CanRemove)throw new InvalidOperationException("O aplicativo está protegido.");
            Commands.ReadPS("$family="+Quote(app.Family)+"; $full="+Quote(app.Package)+@"
$all=@(Get-AppxPackage -PackageTypeFilter Main,Framework,Resource,Bundle,Optional)
$p=$all | Where-Object {$_.PackageFullName -eq $full -and $_.PackageFamilyName -eq $family} | Select-Object -First 1
if(!$p -or $p.NonRemovable -or $p.IsFramework -or $p.IsResourcePackage -or $p.IsBundle -or $p.SignatureKind -eq 'System'){throw 'Pacote indisponível ou protegido'}
foreach($other in $all){if(@($other.Dependencies | Where-Object {$_.PackageFullName -eq $full}).Count){throw 'O pacote é uma dependência'}}
Remove-AppxPackage -Package $p.PackageFullName
if(Get-AppxPackage | Where-Object {$_.PackageFamilyName -eq $family}){throw 'O Windows ainda lista o aplicativo'}");
        }
    }
}
