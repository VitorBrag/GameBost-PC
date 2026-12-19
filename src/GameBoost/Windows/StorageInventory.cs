using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GameBoost
{
    public static class StorageInventory
    {
        public static string LargeFiles(string root,int limit)
        {
            if(!Trust.Local(root))throw new IOException("Selecione uma pasta de uma unidade local.");
            var start=new DirectoryInfo(root);
            for(var ancestor=start;ancestor!=null;ancestor=ancestor.Parent)
                if((ancestor.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Selecione uma pasta fora de atalhos de sistema de arquivos.");
            var directories=new Stack<DirectoryInfo>();
            directories.Push(start);
            var largest=new List<FileInfo>();
            int examined=0,accessDenied=0,dirs=0;
            while(directories.Count>0&&examined<limit&&dirs<3000)
            {
                var directory=directories.Pop();dirs++;
                try
                {
                    foreach(var entry in directory.EnumerateFileSystemInfos())
                    {
                        if((entry.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                        var sub=entry as DirectoryInfo;
                        if(sub!=null)
                        {
                            if(directories.Count<3000)directories.Push(sub);
                            continue;
                        }
                        var file=entry as FileInfo;
                        if(file==null)continue;
                        examined++;
                        if(largest.Count<20||file.Length>largest[largest.Count-1].Length)
                        {
                            largest.Add(file);largest=largest.OrderByDescending(f=>f.Length).Take(20).ToList();
                        }
                        if(examined>=limit)break;
                    }
                }
                catch(IOException){accessDenied++;}
                catch(UnauthorizedAccessException){accessDenied++;}
            }
            return examined+" arquivos lidos em "+dirs+" pastas   ·   "+accessDenied+" pastas com acesso incompleto"+
                (examined>=limit||dirs>=3000?"   ·   Limite da análise atingido":"")+"\n\n"+
                string.Join("\n",largest.Select(f=>Performance.Numeric(f.Length/1048576d)+" MiB   "+f.FullName));
        }
    }
}
