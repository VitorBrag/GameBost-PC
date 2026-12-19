using System.Collections.Generic;
using System.Linq;

namespace GameBoost
{
    public sealed class SvchostGroup
    {
        public int Pid {get;set;}
        public int Count {get;set;}
        public double? Cpu {get;set;}
        public double? Ram {get;set;}
        public string Identity {get;set;}
        public string Path {get;set;}
        public List<ReviewedService> Services {get;set;}
    }

    public static class SvchostAnalysis
    {
        public static List<SvchostGroup> Build(IEnumerable<ProcessRow> sample,IEnumerable<ReviewedService> inventory)
        {
            var services=inventory.Where(item=>item.Pid>0).ToLookup(item=>item.Pid);
            var processes=sample.Where(row=>row.Pid>0).ToDictionary(row=>row.Pid);
            var ids=processes.Values.Where(ProcessExplanation.IsServiceHost).Select(row=>row.Pid)
                .Concat(services.Where(group=>group.Any(item=>item.ConfiguredAsServiceHost)).Select(group=>group.Key)).Distinct();
            var groups=new List<SvchostGroup>();
            foreach(int id in ids)
            {
                ProcessRow row;
                processes.TryGetValue(id,out row);
                var members=services[id].OrderBy(item=>item.Display).ToList();
                var finding=row==null?null:ProcessExplanation.Finding(row);
                string identity=finding??(row==null||row.Path==null?"Caminho não verificado":ProcessExplanation.HasStandardHostPath(row.Path)?
                    "Caminho padrão do Windows":"Processo e configuração divergem");
                groups.Add(new SvchostGroup{Pid=id,Count=members.Count,Services=members,Identity=identity,
                    Path=row==null?null:row.Path,Cpu=row==null?null:row.Cpu,Ram=row==null?null:row.Ram});
            }
            return groups.OrderByDescending(group=>group.Ram).ThenBy(group=>group.Pid).ToList();
        }
    }
}
