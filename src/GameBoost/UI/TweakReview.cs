using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        readonly HashSet<string> verifiedTweaks=new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> markedRestorations=new HashSet<string>(StringComparer.Ordinal);

        static bool CanMarkTweak(Option option)
        {
            return option.Severity=="Seguro" || option.Severity=="Condicional";
        }

        List<Option> GetMarkedTweaks()
        {
            return catalog.Where(option=>CanMarkTweak(option) && markedTweaks.Contains(option.Id)).ToList();
        }

        List<Change> GetMarkedRestorations()
        {
            return engine.Journal.AsEnumerable().Reverse().Where(change=>change.Status=="Aplicado" &&
                markedRestorations.Contains(change.Id)).ToList();
        }

        void CompleteTweakSelection(IEnumerable<string> ids)
        {
            foreach(var id in ids)
            {
                markedTweaks.Remove(id);
                if(engine.Journal.Any(change=>change.Id==id && change.Status=="Aplicado"))
                    verifiedTweaks.Remove(id);
                else
                    verifiedTweaks.Add(id);
            }
        }

        string ConfirmedTweakLabel(Option option,Change backup,string current)
        {
            if(option.Severity=="Incompatível")return null;
            if(current!=option.Target && current!=null && option.Setting.Accepts(current))
            {
                verifiedTweaks.Remove(option.Id);
                return null;
            }
            if(backup!=null && backup.Status=="Aplicado")return "Aplicado";
            return current==option.Target && verifiedTweaks.Contains(option.Id)?"Configurado":null;
        }

        void ReviewMarkedTweaks(Action refresh)
        {
            var selection=GetMarkedTweaks();
            var restorations=GetMarkedRestorations();
            if(selection.Count+restorations.Count==0)return;
            if(selection.Count(option=>option.Setting is PowerPlan)>1)
            {
                MessageBox.Show(this,"Mantenha só um plano de energia marcado para continuar.","Planos de energia",MessageBoxButton.OK,MessageBoxImage.Information);
                return;
            }
            var dialog=CreateTweakReview(selection,restorations);
            dialog.Owner=this;
            if(dialog.ShowDialog()==true)
                ApplyOptions(selection,false,"Seleção manual",refresh,restorations);
        }

        Window CreateTweakReview(List<Option> selection,List<Change> restorations)
        {
            var dialog=new Window{Title="Revisar ajustes marcados",WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=620,MaxWidth=SystemParameters.WorkArea.Width,SizeToContent=SizeToContent.Height,
                MaxHeight=SystemParameters.WorkArea.Height*0.9,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,
                Background=Design.Bg,Foreground=Design.Text,FontFamily=FontFamily};
            Design.DarkTitleBar(dialog);
            var layout=new DockPanel{Margin=new Thickness(22)};
            var heading=Design.Stack();
            heading.Children.Add(Design.Label("Revisar alterações",24,null,true));
            heading.Children.Add(Design.Label(selection.Count+" para aplicar  ·  "+restorations.Count+" para restaurar",13,Design.Muted));
            heading.Margin=new Thickness(0,0,0,14);
            DockPanel.SetDock(heading,Dock.Top);
            layout.Children.Add(heading);

            var actions=Design.Row();
            actions.HorizontalAlignment=HorizontalAlignment.Right;
            actions.Margin=new Thickness(0,12,0,0);
            var cancel=Design.Button("Cancelar",()=>dialog.DialogResult=false);
            cancel.IsCancel=true;
            cancel.IsDefault=true;
            actions.Children.Add(cancel);
            Design.Gap(actions,8);
            actions.Children.Add(Design.Button(restorations.Count==0?"Confirmar e aplicar":"Confirmar alterações",()=>dialog.DialogResult=true,true));
            DockPanel.SetDock(actions,Dock.Bottom);
            layout.Children.Add(actions);

            var list=Design.Stack();
            foreach(var change in restorations)
            {
                var detail=Design.Stack();
                detail.Children.Add(Design.Label(change.Title,14,null,true));
                detail.Children.Add(Design.Label("Restaurar o valor anterior",12,Design.Muted));
                var card=Design.Box(detail,new Thickness(13,10,13,10));
                card.Margin=new Thickness(0,0,0,6);
                list.Children.Add(card);
            }
            foreach(var option in selection)
            {
                var detail=Design.Stack();
                detail.Children.Add(Design.Label(option.Title,14,null,true));
                detail.Children.Add(Design.Label(option.Severity+"  ·  "+option.Group+(option.RequiresAdmin?"  ·  Administrador":""),12,Design.Muted));
                if(!string.IsNullOrWhiteSpace(option.Effects))detail.Children.Add(Design.Label(option.Effects,12,Design.Muted));
                if(!string.IsNullOrWhiteSpace(option.Restart))detail.Children.Add(Design.Label(option.Restart,12,Design.Muted));
                var card=Design.Box(detail,new Thickness(11,8,11,8));
                card.Margin=new Thickness(0,0,0,6);
                list.Children.Add(card);
            }
            layout.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            dialog.Content=layout;
            dialog.Loaded+=(s,e)=>cancel.Focus();
            return dialog;
        }
    }
}
