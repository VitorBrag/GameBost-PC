using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed class StartupEntry
    {
        public string Name {get;set;}
        public string Kind {get;set;}
        public string State {get;set;}
        public string Path {get;set;}
        public string OptionId {get;set;}
        public string Location {get;set;}
    }
    internal static class StartupInventory
    {
        public static List<StartupEntry> Read()
        {
            var entries=new List<StartupEntry>();
            const string path=@"SOFTWARE\Microsoft\Windows\CurrentVersion\";
            foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
            foreach(var suffix in new[]{"Run","RunOnce"})
            using(var hiveKey=RegistryKey.OpenBaseKey(hive,view))
            using(var key=RegistryReads.Open(hiveKey,path+suffix))
            using(var approved=RegistryReads.Open(hiveKey,path+@"Explorer\StartupApproved\"+(view==RegistryView.Registry32?"Run32":"Run")))
            {
                if(key==null)continue;
                foreach(string item in key.GetValueNames())
                {
                    string supported=hive==RegistryHive.CurrentUser&&view==RegistryView.Registry64&&suffix=="Run"?"startup."+item:null;
                    var marker=approved==null?null:approved.GetValue(item) as byte[];
                    var state=marker==null||marker.Length==0?"Registrado":
                        marker[0]==2||marker[0]==6?"Habilitado":marker[0]==3||marker[0]==7?"Desabilitado":"Estado desconhecido";
                    entries.Add(new StartupEntry{Name=item,Kind=suffix,State=state,Location=hive+" / "+view,
                        Path=ImagePath(key.GetValue(item) as string),OptionId=supported});
                }
            }
            foreach(var folder in new[]{Environment.SpecialFolder.Startup,Environment.SpecialFolder.CommonStartup})
            {
                var root=Environment.GetFolderPath(folder);
                if(!Directory.Exists(root))continue;
                foreach(var file in Directory.EnumerateFiles(root).Where(f=>!f.EndsWith(".ini",StringComparison.OrdinalIgnoreCase)))
                    entries.Add(new StartupEntry{Name=Path.GetFileName(file),Kind="Pasta Startup",State="Presente",Path=file,Location=folder.ToString()});
            }
            Add(entries,@"$items=@(Get-CimInstance Win32_Service | Where-Object {$_.StartMode -in 'Auto','Disabled' -and $_.PathName} | ForEach-Object {
 [pscustomobject]@{Name=$_.Name;Kind='Serviço';State=($_.StartMode+' / '+$_.State);Path=$_.PathName;Location=$_.DisplayName;OptionId=('service.'+$_.Name)}
 })
 ConvertTo-Json -InputObject $items -Compress");
            Add(entries,@"$items=@(Get-ScheduledTask | ForEach-Object {
 $task=$_; $action=$task.Actions | Select-Object -First 1
 $option=if($task.TaskPath -eq '\Microsoft\Windows\Maps\' -and $task.TaskName -eq 'MapsUpdateTask'){'maps'}
 [pscustomobject]@{Name=$task.TaskName;Kind='Tarefa';State=$task.State.ToString();Path=$action.Execute;Location=$task.TaskPath;OptionId=$option}
 })
 ConvertTo-Json -InputObject $items -Compress");
            return entries.GroupBy(e=>e.Kind+"|"+e.Location+"|"+e.Name,StringComparer.OrdinalIgnoreCase).Select(g=>g.First())
                .OrderBy(e=>e.Kind).ThenBy(e=>e.Name).ToList();
        }
        static void Add(List<StartupEntry> entries,string script)
        {
            try
            {
                var result=Commands.ReadPS(script);
                using(var data=new MemoryStream(Encoding.UTF8.GetBytes(result)))
                {
                    var items=(List<StartupEntry>)new DataContractJsonSerializer(typeof(List<StartupEntry>)).ReadObject(data);
                    foreach(var item in items){item.Path=ImagePath(item.Path);entries.Add(item);}
                }
            }
            catch(Exception error)
            {entries.Add(new StartupEntry{Name="Inventário parcial",Kind="Diagnóstico",State="Indisponível",Location=error.Message.SubstringSafe(125)});}
        }
        public static string ImagePath(string command)
        {
            if(string.IsNullOrWhiteSpace(command))return null;
            var text=Environment.ExpandEnvironmentVariables(command.Trim());
            if(text[0]=='"')
            {
                int end=text.IndexOf('"',1);return end>1?text.Substring(1,end-1):null;
            }
            int exe=text.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
            return exe>=0?text.Substring(0,exe+4):text;
        }
        public static string Inspect(StartupEntry entry)
        {
            if(entry.Path==null||!Trust.Local(entry.Path)||!File.Exists(entry.Path))return "Executável não resolvido para inspeção.";
            var info=FileVersionInfo.GetVersionInfo(entry.Path);
            return (info.FileDescription??"Sem descrição publicada")+"\nFabricante   "+(info.CompanyName??"Indisponível")+
                "\nAssinatura   "+Trust.Signature(entry.Path)+
                "\nO impacto de inicialização requer um rastreamento de login.";
        }
    }
}
