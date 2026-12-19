using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Runtime.Serialization.Json;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed class InstalledGame
    {
        public string Name {get;set;}
        public string Platform {get;set;}
        public string Directory {get;set;}
        public string Executable {get;set;}
        public string CoverPath {get;set;}
        public string Caption {get{return Platform+"   ·   "+Name;}}
    }
    public static class GameLibrary
    {
        static readonly string[] PathMarkers={
            @"\steamapps\common\|Steam", @"\Epic Games\|Epic Games", @"\XboxGames\|Xbox",
            @"\EA Games\|EA App", @"\Origin Games\|EA App", @"\Ubisoft Game Launcher\games\|Ubisoft Connect",
            @"\Ubisoft\|Ubisoft Connect", @"\GOG Galaxy\Games\|GOG", @"\GOG Games\|GOG",
            @"\Riot Games\|Riot Games", @"\World of Warcraft\|Battle.net", @"\Diablo IV\|Battle.net",
            @"\Overwatch\|Battle.net", @"\StarCraft II\|Battle.net"
        };
        public static string PlatformForPath(string path)
        {
            if(string.IsNullOrWhiteSpace(path))return null;
            foreach(var entry in PathMarkers)
            {
                string[] parts=entry.Split('|');
                if(path.IndexOf(parts[0],StringComparison.OrdinalIgnoreCase)>=0)return parts[1];
            }
            return null;
        }
        public static List<InstalledGame> Scan()
        {
            var games=new List<InstalledGame>();
            ReadSteam(games);
            ReadEpic(games);
            ReadXbox(games);
            ReadInstalledPrograms(games);
            return games.GroupBy(g=>g.Directory,StringComparer.OrdinalIgnoreCase).Select(g=>g.First())
                .OrderBy(g=>g.Platform).ThenBy(g=>g.Name).ToList();
        }
        static string Vdf(string text,string key)
        {
            var value=Regex.Match(text,"\""+key+"\"\\s+\"([^\"]+)\"",RegexOptions.IgnoreCase);
            return value.Success?value.Groups[1].Value:null;
        }
        static IEnumerable<string> Files(string path,string pattern,int limit)
        {
            try{return Directory.EnumerateFiles(path,pattern).Take(limit).ToArray();}
            catch(IOException){return new string[0];}
            catch(UnauthorizedAccessException){return new string[0];}
        }
        static void ReadSteam(List<InstalledGame> games)
        {
            var root=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
            if(string.IsNullOrWhiteSpace(root))return;
            var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase){root};
            var config=Path.Combine(root,"steamapps","libraryfolders.vdf");
            if(File.Exists(config))
            try
            {
                if(new FileInfo(config).Length<1024*1024)
                    foreach(Match line in Regex.Matches(File.ReadAllText(config),"\"path\"\\s+\"([^\"]+)\"",RegexOptions.IgnoreCase))
                        folders.Add(line.Groups[1].Value.Replace(@"\\",@"\"));
            }catch(IOException){}catch(UnauthorizedAccessException){}
            foreach(string folder in folders)
            foreach(string manifest in Files(Path.Combine(folder,"steamapps"),"appmanifest_*.acf",2000))
            try
            {
                if(new FileInfo(manifest).Length>128*1024)continue;
                var text=File.ReadAllText(manifest);
                string name=Vdf(text,"name"), item=Vdf(text,"installdir"), cover=SteamCover(root,Vdf(text,"appid"));
                if(item!=null && item==Path.GetFileName(item) && item!=".." && item!=".")
                    Add(games,name,"Steam",Path.Combine(folder,"steamapps","common",item),null,cover);
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        }
        static string SteamCover(string root,string id)
        {
            uint app;
            if(!uint.TryParse(id,out app)||app==0)return null;
            var cache=Path.Combine(root,"appcache","librarycache");
            var current=Path.Combine(cache,app.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var names=new[]{"library_600x900.jpg","library_600x900.png","library_600x900_2x.jpg","library_hero.jpg","header.jpg"};
            foreach(var name in names)
            {
                var modern=Path.Combine(current,name);
                if(File.Exists(modern))return modern;
                var flat=Path.Combine(cache,Path.GetFileName(current)+"_"+name);
                if(File.Exists(flat))return flat;
            }
            if(!Directory.Exists(current))return null;
            try
            {
                foreach(var folder in Directory.EnumerateDirectories(current).Take(20))
                    foreach(var name in names)
                    {
                        var path=Path.Combine(folder,name);
                        if(File.Exists(path))return path;
                    }
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            return null;
        }
        public sealed class EpicManifest
        {
            public string DisplayName {get;set;}
            public string InstallLocation {get;set;}
            public string LaunchExecutable {get;set;}
        }
        static void ReadEpic(List<InstalledGame> games)
        {
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Epic\EpicGamesLauncher\Data\Manifests");
            foreach(var file in Files(root,"*.item",2000))
            try
            {
                if(new FileInfo(file).Length>1024*1024)continue;
                using(var stream=File.OpenRead(file))
                {
                    var item=(EpicManifest)new DataContractJsonSerializer(typeof(EpicManifest)).ReadObject(stream);
                    if(item!=null && !string.IsNullOrWhiteSpace(item.InstallLocation))
                        Add(games,item.DisplayName,"Epic Games",item.InstallLocation,
                            string.IsNullOrWhiteSpace(item.LaunchExecutable)?null:Path.Combine(item.InstallLocation,item.LaunchExecutable));
                }
            }catch(System.Runtime.Serialization.SerializationException){}catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        }
        static void ReadXbox(List<InstalledGame> games)
        {
            foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed && d.IsReady))
            try
            {
                var root=Path.Combine(drive.RootDirectory.FullName,"XboxGames");
                if(!Directory.Exists(root))continue;
                foreach(var directory in Directory.EnumerateDirectories(root).Take(1000))
                {
                    var content=Path.Combine(directory,"Content");
                    if(Directory.Exists(content))Add(games,Path.GetFileName(directory),"Xbox",content,null);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static void ReadInstalledPrograms(List<InstalledGame> games)
        {
            foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
            foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64})
            using(var root=RegistryKey.OpenBaseKey(hive,view))
            using(var programs=RegistryReads.Open(root,@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
            {
                if(programs==null)continue;
                foreach(var id in RegistryReads.SubKeys(programs))
                using(var key=RegistryReads.Open(programs,id))
                {
                    if(key==null)continue;
                    var location=key.GetValue("InstallLocation") as string;
                    var name=key.GetValue("DisplayName") as string;
                    if(string.IsNullOrWhiteSpace(location)||string.IsNullOrWhiteSpace(name)||Equals(key.GetValue("SystemComponent"),1))continue;
                    string platform=PlatformForPath(location.TrimEnd('\\')+"\\");
                    if(platform==null)continue;
                    if(new[]{"launcher","Vanguard","Connect","Galaxy","EA app","Battle.net","Riot Client","Steam"}
                        .Any(part=>name.IndexOf(part,StringComparison.OrdinalIgnoreCase)>=0))continue;
                    Add(games,name,platform,location,null);
                }
            }
        }
        static void Add(List<InstalledGame> games,string name,string platform,string directory,string exe,string cover=null)
        {
            if(string.IsNullOrWhiteSpace(name)||string.IsNullOrWhiteSpace(directory))return;
            try
            {
                directory=Path.GetFullPath(directory.Trim('"')).TrimEnd('\\');
                if(!Trust.Local(directory)||!Directory.Exists(directory))return;
                if(!string.IsNullOrEmpty(exe))
                {
                    exe=Path.GetFullPath(exe);
                    if(!exe.StartsWith(directory+"\\",StringComparison.OrdinalIgnoreCase)||
                       !string.Equals(Path.GetExtension(exe),".exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(exe))exe=null;
                }
                games.Add(new InstalledGame{Name=name,Platform=platform,Directory=directory,Executable=exe,CoverPath=cover});
            }catch(ArgumentException){}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
