using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;

namespace GameBoost
{
    public sealed class BackupFile
    {
        public string Data {get;set;}
        public string Mac {get;set;}
    }
    public static class LocalExchange
    {
        public static T Read<T>(string path,long maxBytes)
        {
            using(var file=File.OpenRead(path))
            {
                if(file.Length>maxBytes)throw new InvalidDataException("O arquivo é maior do que o limite permitido.");
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(file);
            }
        }
        public static void Write<T>(string path,T value)
        {
            using(var stream=new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(stream,value);
                File.WriteAllBytes(path,stream.ToArray());
            }
        }
    }
    public static class BackupExchange
    {
        const string Key="backup-integridade.json";
        static byte[] Secret(Store store,bool create)
        {
            var key=store.Read<string>(Key,()=>null);
            if(key==null&&create)
            {
                var bytes=new byte[32];
                using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
                key=Convert.ToBase64String(bytes);store.Save(Key,key);
            }
            if(key==null)throw new InvalidDataException("A chave local de verificação do backup está indisponível.");
            return Convert.FromBase64String(key);
        }
        public static void Export(Store store,string path,IEnumerable<Change> changes)
        {
            using(var payload=new MemoryStream())
            using(var crypt=new HMACSHA256(Secret(store,true)))
            {
                new DataContractJsonSerializer(typeof(List<Change>)).WriteObject(payload,changes.ToList());
                var data=payload.ToArray();
                LocalExchange.Write(path,new BackupFile{Data=Convert.ToBase64String(data),Mac=Convert.ToBase64String(crypt.ComputeHash(data))});
            }
        }
        public static List<Change> Read(Store store,string path)
        {
            var packet=LocalExchange.Read<BackupFile>(path,4*1024*1024);
            if(packet==null||packet.Data==null||packet.Mac==null)throw new InvalidDataException("Arquivo de backup incompleto.");
            var data=Convert.FromBase64String(packet.Data);
            var actual=Convert.FromBase64String(packet.Mac);
            using(var crypt=new HMACSHA256(Secret(store,false)))
            {
                var expected=crypt.ComputeHash(data);
                if(actual.Length!=expected.Length)throw new InvalidDataException("Assinatura local inválida.");
                int difference=0;
                for(int i=0;i<expected.Length;i++)difference|=expected[i]^actual[i];
                if(difference!=0)throw new InvalidDataException("O backup não passou na verificação de integridade local.");
            }
            using(var payload=new MemoryStream(data))
                return (List<Change>)new DataContractJsonSerializer(typeof(List<Change>)).ReadObject(payload);
        }
    }
}
