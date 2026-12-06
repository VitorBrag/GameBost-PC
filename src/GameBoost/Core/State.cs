using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization.Json;
using System.Text;

namespace GameBoost
{
    public sealed class Profile
    {
        public string Name { get; set; }
        public List<string> Approved { get; set; }
        public Profile() { Approved = new List<string>(); }
    }

    public sealed class GameRule
    {
        public string Path { get; set; }
        public bool Enabled { get; set; }
        public bool HighPower { get; set; }
        public bool AboveNormal {get;set;}
        public long AffinityMask {get;set;}
        public List<string> PauseMedia {get;set;}
    }

    public sealed class Preferences
    {
        public static readonly string[] Names={"Windows Original","Gaming Balanced","Gaming Performance","Full Performance","Competitive Gaming","Personalizado"};
        public string Selected { get; set; }
        public List<Profile> Profiles { get; set; }
        public List<GameRule> Games { get; set; }
        public bool MinimizeToTray {get;set;}
        public Preferences()
        {
            Selected = Names[0];
            Profiles = Names
                .Select(n => new Profile { Name = n }).ToList();
            Games = new List<GameRule>();
        }
        public Profile Current { get { return Profiles.First(p => p.Name == Selected); } }
        public void Upgrade()
        {
            var oldNames=new Dictionary<string,string>{{"Padrão",Names[0]},{"Gaming",Names[1]},{"Gaming competitivo",Names[4]}};
            string mapped;
            if(Selected!=null && oldNames.TryGetValue(Selected,out mapped))Selected=mapped;
            var previous=Profiles??new List<Profile>();
            foreach(var profile in previous)
                if(profile.Name!=null && oldNames.TryGetValue(profile.Name,out mapped))profile.Name=mapped;
            Profiles=Names.Select(name=>new Profile{Name=name,Approved=previous.Where(p=>p.Name==name)
                .SelectMany(p=>p.Approved??new List<string>()).Distinct().ToList()}).ToList();
            if(!Names.Contains(Selected))Selected=Names[0];
            if(Games==null)Games=new List<GameRule>();
        }
    }

    public sealed class Store
    {
        readonly string root;
        readonly object sync = new object();
        public Store(string directory) { root = directory; Directory.CreateDirectory(root); }
        public T Read<T>(string name, Func<T> initial)
        {
            lock (sync)
            {
                var path = Path.Combine(root, name);
                if (!File.Exists(path)) return initial();
                using (var file = File.OpenRead(path))
                    return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(file);
            }
        }
        public void Save<T>(string name, T value)
        {
            lock (sync)
            {
                var path = Path.Combine(root, name);
                var temp = path + ".tmp";
                using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    new DataContractJsonSerializer(typeof(T)).WriteObject(file, value);
                    file.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
        }
        public void Log(string message)
        {
            lock (sync)
            {
                string path = Path.Combine(root, "atividade.log");
                if (File.Exists(path) && new FileInfo(path).Length > 1024 * 1024)
                {
                    File.Copy(path, path + ".1", true);
                    File.WriteAllText(path, "");
                }
                File.AppendAllText(path, DateTime.Now.ToString("s") + "  " + message.Replace("\r", " ").Replace("\n", " ") + Environment.NewLine, Encoding.UTF8);
            }
        }
    }
    public interface ISetting
    {
        string Read();
        void Write(string value);
        bool Accepts(string value);
    }
    public sealed class Option
    {
        public string Id, Group, Title, Description, Risk, Target, Benefit, Effects, Compatibility, Restart, Source, Resource;
        public bool Available=true;
        public string Severity {get{return !Available||Group=="Ausente"?"Incompatível":Risk=="Baixo"?"Seguro":Risk=="Moderado"?"Condicional":Risk;}}
        public ISetting Setting;
    }
    public sealed class Change
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Before { get; set; }
        public string After { get; set; }
        public string Status { get; set; }
        public DateTime Time { get; set; }
    }
    public sealed class ChangeEngine
    {
        readonly Store store;
        readonly string journalFile;
        readonly Dictionary<string, Option> options;
        public List<Change> Journal { get; private set; }
        public ChangeEngine(Store storage, IEnumerable<Option> catalog, string journalFileName="backups.json")
        {
            store = storage;
            journalFile = journalFileName;
            options = catalog.ToDictionary(x => x.Id);
            Journal = store.Read(journalFile, () => new List<Change>());
        }
        void Save() { store.Save(journalFile, Journal); }
        public string Apply(string id, IEnumerable<string> approved)
        {
            if (!approved.Contains(id)) throw new InvalidOperationException("Esta alteração precisa de aprovação.");
            var option = options[id];
            if (!option.Available || option.Group=="Ausente")throw new InvalidOperationException("Recurso incompatível ou indisponível.");
            string original = option.Setting.Read();
            if (!option.Setting.Accepts(original)) throw new InvalidOperationException("Estado incompatível ou recurso indisponível.");
            if (original == option.Target) return "Já configurado";
            if (Journal.Any(c => c.Status != "Restaurado" && (c.Id==id ||
                (option.Resource!=null && options.ContainsKey(c.Id) && options[c.Id].Resource==option.Resource))))
                throw new InvalidOperationException("Existe um backup aberto para este ajuste. Revise a restauração.");
            var change = new Change { Id = id, Title = option.Title, Before = original,
                After = option.Target, Status = "Pendente", Time = DateTime.Now };
            Journal.Add(change);
            try { Save(); } catch { Journal.Remove(change); throw; }
            store.Log("Backup criado • " + option.Title);
            if (option.Setting.Read() != original) throw new InvalidOperationException("Estado mudou durante a leitura. Revise o backup.");
            try
            {
                option.Setting.Write(option.Target);
                if (option.Setting.Read() != option.Target) throw new InvalidOperationException("O Windows não confirmou a alteração.");
            }
            catch
            {
                try { Undo(change); }
                catch (Exception rollback) {store.Log("Reversão pendente • "+option.Title+" • "+rollback.Message);}
                throw;
            }
            change.Status = "Aplicado";
            try { Save(); } catch { change.Status="Pendente"; throw; }
            store.Log("Aplicado • " + option.Title);
            return change.Status;
        }
        public string Undo(Change change)
        {
            if (!Journal.Contains(change) || change.Status == "Restaurado") return "Já restaurado";
            Option option;
            if (!options.TryGetValue(change.Id, out option)) throw new InvalidOperationException("Componente indisponível.");
            if (change.After != option.Target || !option.Setting.Accepts(change.Before))
                throw new InvalidOperationException("Backup incompatível.");
            var current = option.Setting.Read();
            if (current != change.Before)
            {
                if (current != change.After) throw new InvalidOperationException("Configuração alterada fora do aplicativo. Estado atual preservado.");
                option.Setting.Write(change.Before);
                if (option.Setting.Read() != change.Before) throw new InvalidOperationException("Restauração não confirmada.");
            }
            var previousStatus=change.Status;
            change.Status = "Restaurado";
            try { Save(); } catch { change.Status=previousStatus; throw; }
            store.Log("Restaurado • " + option.Title);
            return change.Status;
        }
    }
}
