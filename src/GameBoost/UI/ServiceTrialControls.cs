using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        readonly Dictionary<string,ServiceTrial> runningServiceTrials=new Dictionary<string,ServiceTrial>(StringComparer.Ordinal);
        DateTime lastServiceTrialRecovery=DateTime.MinValue;

        void BeginServiceTrial(ReviewedService service,Option option)
        {
            if(!Confirm("Testar "+service.Display+" por "+ServiceTrial.Minutes+" minutos",service.Purpose+"\n\n"+service.Effect+
                "\n\nO Windows vai pedir autorização para alterar a inicialização. O serviço atual continua rodando. O modo anterior volta no fim do prazo ou ao fechar o GameBoost."))return;
            Work("Teste temporário de serviço",async()=>{
                ServiceTrial worker=null;
                try
                {
                    var result=await Task.Run(()=>{
                        if(!ServiceReview.Read(new ProcessRow[0]).Any(candidate=>candidate.CanDisable&&candidate.Name==service.Name))
                            throw new InvalidOperationException("O Windows mudou a configuração ou as dependências desse serviço.");
                        return engine.Apply(option.Id,new[]{option.Id},ServiceTrial.Origin,change=>worker=ServiceTrial.Start(service.Name,change.Before));
                    });
                    if(worker==null){Notify(option.Title+"  ·  "+result);return;}
                    runningServiceTrials.Add(option.Id,worker);
                    worker=null;
                    reviewedServices=null;tweakStates.Remove(option.Id);
                    Navigate(ServicesRoute);
                    ShowResult(option.Title,"Teste confirmado. A inicialização anterior será restaurada em até "+ServiceTrial.Minutes+
                        " minutos ou ao fechar o GameBoost. Use Restauração para encerrar o teste agora.");
                }
                finally
                {
                    if(worker!=null)
                    {
                        worker.RequestRestore();
                        worker.Dispose();
                    }
                }
            });
        }

        string RestoreChange(Change change)
        {
            ServiceTrial trial;
            if(!runningServiceTrials.TryGetValue(change.Id,out trial))return engine.Undo(change);
            trial.RequestRestore();
            if(!trial.WaitForRestore(6000))throw new InvalidOperationException("O Windows ainda está encerrando o teste temporário.");
            runningServiceTrials.Remove(change.Id);trial.Dispose();
            if(!engine.RecordRestored(change))
                throw new InvalidOperationException("O valor original não foi confirmado. Revise o backup deste serviço.");
            return "Restaurado";
        }

        void ObserveServiceTrials(bool closingNow=false)
        {
            var completed=new HashSet<string>(StringComparer.Ordinal);
            if(closingNow)
                foreach(var trial in runningServiceTrials.Values)
                    try{trial.RequestRestore();}catch(Exception ex){store.Log("Encerrar teste • "+ex.Message);}
            foreach(var entry in runningServiceTrials.ToArray())
            {
                if(!entry.Value.Finished && !(closingNow&&entry.Value.WaitForRestore(3000)))continue;
                completed.Add(entry.Key);
                runningServiceTrials.Remove(entry.Key);entry.Value.Dispose();
            }
            bool recovery=DateTime.UtcNow-lastServiceTrialRecovery>=TimeSpan.FromSeconds(20);
            if(!recovery&&completed.Count==0)return;
            if(recovery)lastServiceTrialRecovery=DateTime.UtcNow;
            bool changed=false;
            foreach(var change in engine.Journal.Where(entry=>entry.Origin==ServiceTrial.Origin&&entry.Status!="Restaurado"&&
                !runningServiceTrials.ContainsKey(entry.Id)&&(recovery||completed.Contains(entry.Id))).ToArray())
            {
                try
                {
                    if(engine.RecordRestored(change))
                    {
                        tweakStates.Remove(change.Id);verifiedTweaks.Remove(change.Id);markedRestorations.Remove(change.Id);
                        changed=true;
                    }
                    else if(completed.Contains(change.Id))store.Log("Teste temporário • recuperação pendente • "+change.Id);
                }
                catch(Exception ex){store.Log("Verificar restauração do teste • "+ex.Message);}
            }
            if(changed)
            {
                reviewedServices=null;
                if(!closingNow)
                {
                    if(page==ServicesRoute||page==SvchostRoute||page=="Restauração")Navigate(page);
                    Notify("Inicialização de serviço restaurada.");
                }
            }
        }
    }
}
