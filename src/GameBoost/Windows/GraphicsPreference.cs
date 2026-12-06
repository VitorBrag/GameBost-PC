using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed class GraphicsPreference : ISetting
    {
        const string Key=@"Software\Microsoft\DirectX\UserGpuPreferences";
        readonly string item,token;
        public GraphicsPreference(string item,bool windowed)
        {this.item=item;token=windowed?"SwapEffectUpgradeEnable=":"GpuPreference=";}
        public string Read()
        {
            using(var key=Registry.CurrentUser.OpenSubKey(Key))
            {
                if(key==null)return "ausente";
                var raw=key.GetValue(item);
                if(raw==null)return "ausente";
                var text=raw as string;
                if(text==null)return "incompatível";
                var matches=text.Split(';').Where(p=>p.StartsWith(token,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(matches.Length==0)return "ausente";
                return matches.Length==1?token+matches[0].Substring(token.Length)+";":"incompatível";
            }
        }
        public bool Accepts(string value)
        {return value=="ausente"||value==token+"0;"||value==token+"1;"||(token=="GpuPreference="&&value==token+"2;");}
        public static string Merge(string old,string prefix,string value)
        {
            var records=(old??"").Split(';').Where(p=>p.Length>0&&!p.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).ToList();
            if(value!="ausente")records.Add(value.TrimEnd(';'));
            return records.Count==0?"":string.Join(";",records)+";";
        }
        public void Write(string value)
        {
            if(!Accepts(value))throw new InvalidDataException();
            using(var key=Registry.CurrentUser.CreateSubKey(Key))
            {
                var raw=key.GetValue(item);
                if(raw!=null && !(raw is string))throw new InvalidDataException("Tipo de configuração gráfica incompatível.");
                var text=Merge(raw as string,token,value);
                if(text=="")key.DeleteValue(item,false);else key.SetValue(item,text,RegistryValueKind.String);
            }
        }
    }
}
