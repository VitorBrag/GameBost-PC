using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GameBoost
{
    public static class CpuTopology
    {
        public sealed class LogicalCpu
        {
            public int Group,Thread,Core,Cache,Efficiency;
            public bool Parked;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetSystemCpuSetInformation(IntPtr info,uint length,out uint returned,IntPtr process,uint flags);

        public static List<LogicalCpu> Read()
        {
            uint size;
            GetSystemCpuSetInformation(IntPtr.Zero,0,out size,IntPtr.Zero,0);
            var cpus=new List<LogicalCpu>();
            if(size<24||size>1024*1024)return cpus;
            IntPtr memory=Marshal.AllocHGlobal((int)size);
            try
            {
                if(!GetSystemCpuSetInformation(memory,size,out size,IntPtr.Zero,0))return cpus;
                for(int offset=0;offset+8<=size;)
                {
                    int row=Marshal.ReadInt32(memory,offset);
                    if(row<8||row>size-offset)break;
                    if(row>=24 && Marshal.ReadInt32(memory,offset+4)==0)
                        cpus.Add(new LogicalCpu{Group=(ushort)Marshal.ReadInt16(memory,offset+12),Thread=Marshal.ReadByte(memory,offset+14),
                            Core=Marshal.ReadByte(memory,offset+15),Cache=Marshal.ReadByte(memory,offset+16),
                            Efficiency=Marshal.ReadByte(memory,offset+18),Parked=(Marshal.ReadByte(memory,offset+19)&1)!=0});
                    offset+=row;
                }
            }finally{Marshal.FreeHGlobal(memory);}
            return cpus;
        }
        public static string Report(string vendor)
        {
            var cpus=Read();
            if(cpus.Count==0)return "Topologia de CPU indisponível.";
            var cores=cpus.GroupBy(c=>new{c.Group,c.Core}).ToList();
            int classes=cpus.Select(c=>c.Efficiency).Distinct().Count();
            int fastest=cpus.Max(c=>c.Efficiency);
            return cores.Count+" núcleos   ·   "+cpus.Count+" processadores lógicos   ·   "+
                cpus.GroupBy(c=>new{c.Group,c.Cache}).Count()+" grupos de cache de último nível"+
                "\nOs grupos de cache são reportados pelo Windows. O número físico de CCDs depende da topologia do fabricante.\n\n"+
                string.Join("\n",cores.Select(g=>{
                    var first=g.First();
                    string kind=classes==2&&vendor=="Intel"?(first.Efficiency==fastest?"  ·  P-core":"  ·  E-core"):"";
                    return "Grupo "+first.Group+" / Núcleo "+first.Core+"   ·   threads "+string.Join(", ",g.Select(c=>c.Thread+(c.Parked?" (estacionada)":"")))+
                        "   ·   classe "+first.Efficiency+kind;
                }));
        }
    }
}
