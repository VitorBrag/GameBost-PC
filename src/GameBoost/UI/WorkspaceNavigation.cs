using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        sealed class Workspace
        {
            public readonly string Title, Glyph;
            public readonly string[] Tabs, OtherPages;
            public Workspace(string title,string glyph,string[] tabs,params string[] otherPages)
            {Title=title;Glyph=glyph;Tabs=tabs;OtherPages=otherPages;}
            public bool Contains(string route){return Tabs.Contains(route)||OtherPages.Contains(route);}
        }

        static readonly Workspace[] Workspaces={
            new Workspace("Painel","\uE80F",new[]{"Dashboard","Processos"}),
            new Workspace("Aplicativos","\uE74D",new[]{"Debloat",ImpactRoute,ServicesRoute,"Startup Manager"},SvchostRoute),
            new Workspace("Jogos","\uE7FC",new[]{"Game Booster","Perfis","Benchmark"}),
            new Workspace("Ajustes","\uE9E9",new[]{"Windows Tweaks","Gaming Tweaks",UltraPower.Name}),
            new Workspace("Ferramentas","\uE90F",new[]{"Ferramentas","Diagnóstico do PC","Restauração","Segurança","Histórico"},
                "CPU Optimizer","GPU Optimizer","RAM Optimizer","Network Optimizer","Storage Optimizer","Latency Optimizer","Diagnósticos"),
            new Workspace("Configurações","\uE713",new[]{"Configurações"})
        };
        readonly Dictionary<Workspace,Button> workspaceButtons=new Dictionary<Workspace,Button>();
        readonly WrapPanel workspaceTabs=new WrapPanel();
        Border workspaceBar;
        Workspace activeWorkspace;

        static string PageCaption(string route)
        {
            switch(route)
            {
                case "Dashboard":return "Visão geral";
                case "Debloat":return "Apps do Windows";
                case "Startup Manager":return "Inicialização";
                case "Game Booster":return "Ultra Gaming";
                case "Windows Tweaks":return "Windows";
                case "Gaming Tweaks":return "Desempenho em jogos";
                case "Ferramentas":return "Todos os módulos";
                case "CPU Optimizer":return "CPU e energia";
                case "GPU Optimizer":return "GPU e monitor";
                case "RAM Optimizer":return "Memória";
                case "Network Optimizer":return "Rede";
                case "Storage Optimizer":return "Armazenamento";
                case "Latency Optimizer":return "Latência";
                default:return route;
            }
        }

        StackPanel WorkspaceMenu()
        {
            var menu=Design.Stack();
            menu.Margin=new Thickness(12,12,12,0);
            foreach(var item in Workspaces)
            {
                var workspace=item;
                var button=Design.Button("",()=>Navigate(workspace.Tabs[0]));
                button.HorizontalAlignment=HorizontalAlignment.Stretch;
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.Margin=new Thickness(0,0,0,5);
                button.Padding=new Thickness(0);
                button.MinHeight=43;
                var label=Design.Columns(3,38,-1);
                Design.Put(label,new Border{Background=Brushes.Transparent,CornerRadius=new CornerRadius(2),Height=21},0);
                var icon=Design.Icon(workspace.Glyph,16,Design.Muted);
                icon.HorizontalAlignment=HorizontalAlignment.Center;
                Design.Put(label,icon,1);
                var caption=Design.Label(workspace.Title,14,Design.Muted,true);
                caption.Margin=new Thickness(3,10,9,10);
                Design.Put(label,caption,2);
                button.Content=label;
                button.ToolTip=workspace.Title;
                AutomationProperties.SetName(button,workspace.Title);
                workspaceButtons.Add(workspace,button);
                menu.Children.Add(button);
            }
            return menu;
        }

        void SetCompactNavigation(bool compact)
        {
            foreach(var button in workspaceButtons.Values)
            {
                var label=(Grid)button.Content;
                label.ColumnDefinitions[1].Width=new GridLength(compact?40:38);
                label.Children[2].Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            }
        }

        void UpdateWorkspace(string route)
        {
            var selected=Workspaces.FirstOrDefault(w=>w.Contains(route));
            string label=PageCaption(route);
            crumb.Text=selected==null||selected.Title==label?label:selected.Title+"  /  "+label;
            if(activeWorkspace!=selected)
            {
                activeWorkspace=selected;
                foreach(var pair in workspaceButtons)
                {
                    bool current=pair.Key==selected;
                    pair.Value.Background=current?Design.AccentSurface:Brushes.Transparent;
                    var contents=(Grid)pair.Value.Content;
                    ((Border)contents.Children[0]).Background=current?Design.Red:Brushes.Transparent;
                    foreach(var part in contents.Children.OfType<TextBlock>())part.Foreground=current?Design.Text:Design.Muted;
                    if(current)Motion.Reveal((Border)contents.Children[0],-4,175,true);
                }
            }
            workspaceTabs.Children.Clear();
            workspaceBar.Visibility=selected==null||selected.Tabs.Length<=1?Visibility.Collapsed:Visibility.Visible;
            if(workspaceBar.Visibility!=Visibility.Visible)return;
            foreach(string name in selected.Tabs)
            {
                string link=name;
                bool current=link==route;
                var tab=Design.Button(PageCaption(link),()=>Navigate(link));
                tab.Padding=new Thickness(14,7,14,7);
                tab.MinHeight=32;
                tab.Margin=new Thickness(0,0,6,5);
                tab.Background=current?Design.AccentSurface:Brushes.Transparent;
                tab.Foreground=current?Design.Red:Design.Muted;
                if(current)AutomationProperties.SetHelpText(tab,"Seção atual");
                workspaceTabs.Children.Add(tab);
            }
        }

        void ToolboxPage()
        {
            Heading("Ferramentas","Diagnósticos do hardware, da rede e do Windows.");
            ToolboxSection("Desempenho",
                "CPU Optimizer","GPU Optimizer","RAM Optimizer","Storage Optimizer");
            ToolboxSection("Conexão e estabilidade",
                "Network Optimizer","Latency Optimizer","Diagnósticos");
        }

        void ToolboxSection(string title,params string[] routes)
        {
            Sub(title);
            var tiles=Design.Columns(-1,12,-1);
            for(int i=0;i<(routes.Length+1)/2;i++)
                tiles.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            for(int i=0;i<routes.Length;i++)
            {
                string route=routes[i];
                var button=Design.Button(PageCaption(route)+"   ›",()=>Navigate(route));
                button.Background=Design.Surface;
                button.HorizontalAlignment=HorizontalAlignment.Stretch;
                button.HorizontalContentAlignment=HorizontalAlignment.Left;
                button.MinHeight=54;
                button.Margin=new Thickness(0,0,0,9);
                Grid.SetRow(button,i/2);
                Design.Put(tiles,button,i%2==0?0:2);
            }
            body.Children.Add(tiles);
        }
    }
}
