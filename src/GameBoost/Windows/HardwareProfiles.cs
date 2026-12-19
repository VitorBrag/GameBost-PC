using System;
using System.Collections.Generic;
using System.Linq;

namespace GameBoost
{
    public sealed class HardwareSuggestion
    {
        public string Name {get;set;}
        public string Explanation {get;set;}
        public string[] Options {get;set;}
    }
    public static class HardwareProfiles
    {
        public static List<HardwareSuggestion> Match(Hardware hw,Sample sample,bool battery)
        {
            var result=new List<HardwareSuggestion>();
            Func<string,string,bool> contains=(source,search)=>(source??"").IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;
            if(contains(hw.Cpu,"X3D"))
                result.Add(new HardwareSuggestion{Name="AMD Ryzen X3D",Explanation="Confira o chipset e o Modo de Jogo. Use o plano Equilibrado como referência para medir possíveis mudanças.",
                    Options=new[]{"mode","power.balanced"}});
            else if(contains(hw.Cpu,"Ryzen"))
                result.Add(new HardwareSuggestion{Name="AMD Ryzen",Explanation="Compare no plano Equilibrado antes de testar prioridades por jogo.",
                    Options=new[]{"mode","power.balanced"}});
            if(contains(hw.Cpu,"Intel")&&(contains(hw.Cpu,"Core")||contains(hw.Cpu,"Ultra")))
                result.Add(new HardwareSuggestion{Name=contains(hw.Cpu,"Ultra")?"Intel Core Ultra":"Intel Core",Explanation="Revise a topologia antes de considerar afinidade em um jogo específico.",
                    Options=new[]{"mode","power.balanced"}});
            foreach(string gpu in new[]{"RTX","GTX","Radeon","Arc"})
                if(contains(hw.Gpu,gpu))
                    result.Add(new HardwareSuggestion{Name=gpu,Explanation="Compare frametime e GPU Busy no mesmo cenário antes de manter mudanças de captura ou apresentação.",
                        Options=new[]{"capture","gpu.windowed"}});
            if(battery)
                result.Add(new HardwareSuggestion{Name="Notebook ou sistema com bateria",Explanation="O perfil Equilibrado é a referência para comparar desempenho na tomada e consumo em bateria.",
                    Options=new[]{"power.balanced","capture"}});
            if(sample!=null && sample.TotalGB>0 && sample.TotalGB<=9)
                result.Add(new HardwareSuggestion{Name="Até 8 GiB de RAM nominal",Explanation="Revise o consumo por aplicativo e compare memória comprometida durante o jogo.",
                    Options=new[]{"capture","edge.boost","edge.background"}});
            if(sample!=null && sample.TotalGB>=24)
                result.Add(new HardwareSuggestion{Name="Computador com 24 GiB ou mais",Explanation="Priorize comparação de frametime, GPU Busy e CPU antes de mudar qualquer recurso de memória.",
                    Options=new[]{"mode","capture"}});
            return result;
        }
    }
}
