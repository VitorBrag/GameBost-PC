using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        bool groupProcesses=true;
        TextBlock processSummary;
        void ProcessDetails()
        {
            var group=processGrid.SelectedItem as ProcessGroup;
            if(group!=null)
            {
                var member=rows.FirstOrDefault(candidate=>ProcessGroup.Of(candidate)==group.Key);
                if(member==null)return;
                groupProcesses=false;processFilter=member.Name;Navigate("Processos");
                processGrid.SelectedItem=member;
                return;
            }
            var row=processGrid.SelectedItem as ProcessRow;
            ShowProcessExplanation(row);
        }

        void ShowProcessExplanation(ProcessRow row)
        {
            if(row==null){Notify("Selecione um PID para ver os detalhes.",true);return;}
            Work("Inspecionar processo",async()=>{
                string signature="Caminho inacessível";
                if(row.Path!=null)
                    signature=await Task.Run(()=>{try{return Trust.Signature(row.Path);}catch(System.Exception){return "Assinatura indisponível";}});
                var signals=ProcessExplanation.Finding(row);
                ShowResult(row.Name+"  ·  PID "+row.Pid,ProcessExplanation.Purpose(row)+"\n"+ProcessExplanation.Action(row)+
                    (signals==null?"":"\n\nSinal para revisão   "+signals)+
                    "\n\nClassificação   "+row.Category+"\nFabricante   "+row.Vendor+"\nPrioridade   "+(row.Priority??"—")+
                    "\nAfinidade   "+(row.Affinity??"—")+"\nAssinatura   "+signature+"\nExecutável   "+(row.Path??"Caminho indisponível"));
            });
        }
    }
}
