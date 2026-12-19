using System;
using System.Collections.Generic;
using System.Linq;

namespace GameBoost
{
    public static class GameSessionProfiles
    {
        public static readonly string[] Names={"Normal","Gaming","Extreme","Ultra Power"};
        public static string[] Options(string profile)
        {
            switch(profile)
            {
                case "Gaming": return new[]{"capture"};
                case "Extreme": return new[]{"capture","gamebar.capture"};
                case "Ultra Power": return new[]{"capture","gamebar.capture","edge.background","edge.boost"};
                default: return new string[0];
            }
        }
    }
    public sealed class SessionTweaks
    {
        readonly Store store;
        readonly ChangeEngine engine;
        readonly HashSet<string> attempted = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string,Option> options;
        public bool Pending {get{return engine.Journal.Any(c=>c.Status!="Restaurado");}}
        public SessionTweaks(Store store,IEnumerable<Option> catalog)
        {
            this.store=store;
            var allowed=new HashSet<string>(GameSessionProfiles.Options("Ultra Power"),StringComparer.Ordinal);
            options=catalog.Where(o=>allowed.Contains(o.Id)).ToDictionary(o=>o.Id);
            engine=new ChangeEngine(store,options.Values,"sessao-tweaks.json");
        }
        public bool Owns(string id){return engine.Journal.Any(c=>c.Id==id&&c.Status!="Restaurado");}
        public void Reconcile(IEnumerable<string> profiles,IEnumerable<string> permanent)
        {
            var desired=new HashSet<string>(profiles.SelectMany(GameSessionProfiles.Options),StringComparer.Ordinal);
            desired.ExceptWith(permanent);
            attempted.IntersectWith(desired);
            foreach(var change in engine.Journal.Where(c=>c.Status!="Restaurado"&&!desired.Contains(c.Id)).Reverse().ToArray())
                try{engine.Undo(change);}catch(Exception error){store.Log("Sessão • restauração "+change.Id+" • "+error.Message);}
            foreach(var id in desired)
            {
                Option option;
                if(!options.TryGetValue(id,out option)||!option.Available||Owns(id)||!attempted.Add(id))continue;
                try{engine.Apply(id,desired,"Ultra Gaming");}
                catch(Exception error){store.Log("Sessão • aplicação "+id+" • "+error.Message);}
            }
        }
        public void Restore()
        {
            var errors=new List<string>();
            foreach(var change in engine.Journal.Where(c=>c.Status!="Restaurado").Reverse().ToArray())
                try{engine.Undo(change);}catch(Exception error){errors.Add(change.Title+" • "+error.Message);}
            attempted.Clear();
            if(errors.Count>0)throw new InvalidOperationException(string.Join("\n",errors));
        }
    }
}
