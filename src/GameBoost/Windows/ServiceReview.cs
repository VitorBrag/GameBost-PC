using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed class ReviewedService
    {
        public string Name {get;set;}
        public string Display {get;set;}
        public string State {get;set;}
        public string Startup {get;set;}
        public int Pid {get;set;}
        public int Hosted {get;set;}
        public double? HostCpu {get;set;}
        public double? HostRam {get;set;}
        public string Requires {get;set;}
        public string Dependents {get;set;}
        public string Effect {get;set;}
        public string Purpose {get;set;}
        public bool CanDisable {get;set;}
        public string Review {get;set;}
        internal string StartValue,Group;
        internal string[] Prerequisites,Groups;
        internal bool ConfiguredAsServiceHost;
    }

    public static class ServiceReview
    {
        static readonly Dictionary<string,string> Optional=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"Fax","Envio e recebimento de fax ficam indisponíveis."},
            {"MapsBroker","Aplicativos podem perder acesso a mapas offline."},
            {"Spooler","Impressoras e impressão em PDF podem deixar de funcionar."}};
        static readonly Dictionary<string,string> Purposes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"Fax","Envia e recebe fax."},{"MapsBroker","Gerencia mapas baixados para uso offline."},
            {"Spooler","Gerencia a fila e os trabalhos de impressão."},
            {"RpcSs","Comunicação entre processos e serviços usada por componentes do Windows."},
            {"RpcEptMapper","Localiza os pontos de comunicação RPC."},
            {"BFE","Aplica regras da plataforma de filtragem usada pelo firewall."},
            {"mpssvc","Aplica regras do Firewall do Windows Defender."},
            {"WinDefend","Mantém a proteção antimalware do Microsoft Defender."},
            {"Dhcp","Obtém endereços IP e outros parâmetros de rede."},
            {"Dnscache","Resolve e armazena consultas de nomes em rede."},
            {"wuauserv","Coordena a instalação de atualizações do Windows."},
            {"EventLog","Mantém os registros de eventos do Windows."},
            {"Audiosrv","Gerencia áudio dos aplicativos e do sistema."},
            {"WSearch","Mantém o índice da Pesquisa do Windows."},
            {"SysMain","Gerencia o pré-carregamento de dados de aplicativos."}};

        [StructLayout(LayoutKind.Sequential)]
        struct ServiceStatus
        {
            public uint Type,State,Accepts,Win32Exit,ServiceExit,CheckPoint,WaitHint,Pid,Flags;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct StatusEntry {public IntPtr Name,Display;public ServiceStatus Status;}
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr OpenSCManager(string machine,string database,uint access);
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool EnumServicesStatusEx(IntPtr manager,int level,uint type,uint state,IntPtr buffer,uint size,
            out uint needed,out uint returned,ref uint resume,string group);
        [DllImport("advapi32.dll")]
        static extern bool CloseServiceHandle(IntPtr handle);

        static string State(uint value)
        {
            switch(value)
            {
                case 1:return "Parado";
                case 2:return "Iniciando";
                case 3:return "Parando";
                case 4:return "Em execução";
                case 7:return "Pausado";
                default:return "Transição";
            }
        }

        static List<ReviewedService> Enumerate()
        {
            const uint capacity=256*1024;
            var manager=OpenSCManager(null,null,4);
            if(manager==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
            var location=Marshal.AllocHGlobal((int)capacity);
            try
            {
                uint resume=0;
                var result=new List<ReviewedService>();
                int stride=Marshal.SizeOf(typeof(StatusEntry));
                do
                {
                    uint needed,returned,prior=resume;
                    bool ok=EnumServicesStatusEx(manager,0,0x30,3,location,capacity,out needed,out returned,ref resume,null);
                    int error=ok?0:Marshal.GetLastWin32Error();
                    if(!ok&&(error!=234||returned==0||resume==prior))throw new Win32Exception(error);
                    if(returned>capacity/stride)throw new InvalidOperationException("Resposta do gerenciador de serviços inválida.");
                    for(int i=0;i<returned;i++)
                    {
                        var entry=(StatusEntry)Marshal.PtrToStructure(IntPtr.Add(location,i*stride),typeof(StatusEntry));
                        result.Add(new ReviewedService{Name=Marshal.PtrToStringUni(entry.Name),Display=Marshal.PtrToStringUni(entry.Display),
                            State=State(entry.Status.State),Pid=(int)entry.Status.Pid});
                    }
                    if(ok)break;
                }while(resume!=0);
                return result;
            }
            finally{Marshal.FreeHGlobal(location);CloseServiceHandle(manager);}
        }

        public static List<ReviewedService> Read(IEnumerable<ProcessRow> sample)
        {
            bool live=true;
            List<ReviewedService> services;
            try{services=Enumerate();}
            catch(Win32Exception){services=new List<ReviewedService>();live=false;}
            var visible=services.ToDictionary(service=>service.Name,StringComparer.OrdinalIgnoreCase);
            var registry=new Dictionary<string,ReviewedService>(StringComparer.OrdinalIgnoreCase);
            bool complete=live;
            using(var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
            {
                if(root==null)throw new InvalidOperationException("O Windows não disponibilizou a configuração dos serviços.");
                foreach(string name in root.GetSubKeyNames())
                {
                    ReviewedService item;
                    if(!visible.TryGetValue(name,out item))item=new ReviewedService{Name=name,Display=name,State="Não consultado"};
                    try
                    {
                        using(var key=root.OpenSubKey(name))
                        {
                            if(key==null){complete=false;continue;}
                            item.StartValue=Convert.ToString(key.GetValue("Start"));
                            item.Group=key.GetValue("Group") as string;
                            item.Prerequisites=key.GetValue("DependOnService") as string[]??new string[0];
                            item.Groups=key.GetValue("DependOnGroup") as string[]??new string[0];
                            item.ConfiguredAsServiceHost=UsesServiceHost(key.GetValue("ImagePath") as string);
                            if(item.StartValue=="2" && Equals(key.GetValue("DelayedAutoStart"),1))item.StartValue="2d";
                            registry.Add(name,item);
                            if(!live && key.GetValue("Type") is int && (((int)key.GetValue("Type"))&0x30)!=0)
                            {
                                var display=key.GetValue("DisplayName") as string;
                                if(!string.IsNullOrEmpty(display)&&!display.StartsWith("@",StringComparison.Ordinal))item.Display=display;
                                services.Add(item);
                            }
                        }
                    }
                    catch(System.Security.SecurityException){complete=false;}
                    catch(UnauthorizedAccessException){complete=false;}
                }
            }
            var processById=sample.ToDictionary(row=>row.Pid);
            var counts=services.Where(item=>item.Pid>0).GroupBy(item=>item.Pid).ToDictionary(group=>group.Key,group=>group.Count());
            foreach(var service in services)
            {
                var dependents=registry.Values.Where(item=>DependsOn(item,service)).ToList();
                service.Requires=Join((service.Prerequisites??new string[0]).Concat((service.Groups??new string[0]).Select(group=>"Grupo "+group)));
                service.Dependents=Join(dependents.Select(item=>item.Name+" ("+item.State+")"));
                service.Startup=StartupLabel(service.StartValue);
                string effect;
                Optional.TryGetValue(service.Name,out effect);
                service.Effect=effect??"Serviço preservado pelo gerenciador.";
                string purpose;
                service.Purpose=Purposes.TryGetValue(service.Name,out purpose)?purpose:"Função específica não catalogada.";
                bool blocked=dependents.Any(item=>item.StartValue!="4"||item.State=="Em execução");
                service.CanDisable=CanOffer(service.Name,service.StartValue,complete,blocked);
                service.Review=effect==null?"Preservado":service.StartValue=="4"?"Desativado":blocked?"Tem dependentes":
                    service.CanDisable?"Opcional • revisar uso":"Configuração não verificada";
                ProcessRow host;
                if(service.Pid>0)
                {
                    service.Hosted=counts[service.Pid];
                    if(processById.TryGetValue(service.Pid,out host)){service.HostCpu=host.Cpu;service.HostRam=host.Ram;}
                }
            }
            return services.OrderByDescending(item=>item.CanDisable).ThenBy(item=>item.Display).ToList();
        }

        public static bool CanOffer(string name,string start,bool verified,bool hasDependents)
        {
            return name!=null && Optional.ContainsKey(name) && verified && !hasDependents && (start=="2"||start=="2d"||start=="3");
        }

        internal static bool UsesServiceHost(string command)
        {
            if(string.IsNullOrWhiteSpace(command))return false;
            command=Environment.ExpandEnvironmentVariables(command.Trim());
            int end=command[0]=='"'?command.IndexOf('"',1):command.IndexOf(" -",StringComparison.Ordinal);
            string executable=(end>0?command.Substring(0,end):command).Trim('"');
            if(executable.StartsWith(@"\SystemRoot\",StringComparison.OrdinalIgnoreCase))
                executable=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+executable.Substring(@"\SystemRoot".Length);
            if(executable.StartsWith(@"\??\",StringComparison.Ordinal))executable=executable.Substring(4);
            return ProcessExplanation.HasStandardHostPath(executable);
        }

        static bool DependsOn(ReviewedService candidate,ReviewedService service)
        {
            return candidate.Name!=service.Name && ((candidate.Prerequisites??new string[0]).Contains(service.Name,StringComparer.OrdinalIgnoreCase)||
                (!string.IsNullOrEmpty(service.Group) && (candidate.Groups??new string[0]).Contains(service.Group,StringComparer.OrdinalIgnoreCase)));
        }

        static string Join(IEnumerable<string> list)
        {
            string value=string.Join(", ",list);
            return value.Length==0?"Nenhum identificado":value;
        }

        static string StartupLabel(string code)
        {
            switch(code)
            {
                case "2":return "Automático";
                case "2d":return "Automático atrasado";
                case "3":return "Manual";
                case "4":return "Desativado";
                default:return "Indisponível";
            }
        }
    }
}
