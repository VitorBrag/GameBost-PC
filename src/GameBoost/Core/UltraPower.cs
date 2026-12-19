using System;
using System.Collections.Generic;
using System.Linq;

namespace GameBoost
{
    public static class UltraPower
    {
        public const string Name="ULTRA POWER";
        static readonly HashSet<string> Supported=new HashSet<string>(StringComparer.Ordinal)
        {
            "mode","capture","animation","transparency","taskbar.animation",
            "edge.background","edge.boost","gpu.windowed","hags"
        };
        public static bool Eligible(Option option)
        {
            return Supported.Contains(option.Id) && (option.Severity=="Seguro" || option.Severity=="Condicional");
        }
        public static List<Option> Plan(IEnumerable<Option> catalog,IEnumerable<string> consent)
        {
            var ids=new HashSet<string>(consent,StringComparer.Ordinal);
            return catalog.Where(o=>Eligible(o)&&ids.Contains(o.Id)).ToList();
        }
    }
}
