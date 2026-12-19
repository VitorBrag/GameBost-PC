using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace GameBoost
{
    public static partial class Design
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);

        internal static void DarkTitleBar(Window window)
        {
            window.SourceInitialized+=(sender,args)=>{
                var handle=new WindowInteropHelper(window).Handle;
                int enabled=1;
                if(DwmSetWindowAttribute(handle,20,ref enabled,sizeof(int))!=0)
                    DwmSetWindowAttribute(handle,19,ref enabled,sizeof(int));
            };
        }

        internal static Window Dialog(Window owner,string title,UIElement content,double width)
        {
            var dialog=new Window{Title=title,Owner=owner,Content=content,Width=width,
                MaxWidth=SystemParameters.WorkArea.Width,MaxHeight=SystemParameters.WorkArea.Height*0.92,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
                SizeToContent=SizeToContent.Height,Background=Bg,Foreground=Text,FontFamily=owner.FontFamily};
            DarkTitleBar(dialog);
            return dialog;
        }
    }

    public sealed partial class MainWindow
    {
        readonly DispatcherTimer toastTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
        Border toastHost;
        Border startupOverlay;

        Grid DecorateShell(UIElement content)
        {
            var root=new Grid();
            root.Children.Add(content);
            toastHost=new Border{Visibility=Visibility.Collapsed,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
                Margin=new Thickness(16,0,24,45),MaxWidth=360};
            root.Children.Add(toastHost);
            toastTimer.Tick+=(s,e)=>DismissToast();
            return root;
        }

        async void PlayStartup()
        {
            var root=(Grid)Content;
            if(startupOverlay!=null || !Motion.Allowed(root) || !ShowActivated)return;
            var logo=Design.Logo();logo.Width=65;logo.Height=53;logo.RenderTransformOrigin=new Point(0.5,0.5);
            var content=Design.Stack();content.HorizontalAlignment=HorizontalAlignment.Center;content.VerticalAlignment=VerticalAlignment.Center;
            content.Children.Add(logo);Design.Gap(content,13);
            var name=Design.Label("GameBoost PC",29,null,true);name.HorizontalAlignment=HorizontalAlignment.Center;
            content.Children.Add(name);
            startupOverlay=new Border{Child=content,Background=Design.Bg,IsHitTestVisible=false};
            root.Children.Add(startupOverlay);
            Motion.Pop(startupOverlay,logo,0.68,220);
            Motion.Reveal(name,7,220);
            await Task.Delay(410);
            root.Children.Remove(startupOverlay);startupOverlay=null;
        }

        void DismissToast()
        {
            toastTimer.Stop();toastHost.Visibility=Visibility.Collapsed;
        }

        void Notify(string message,bool warning=false)
        {
            if(!IsVisible || WindowState==WindowState.Minimized || closing)return;
            var row=Design.Columns(25,-1,33);
            Design.Put(row,Design.Icon(warning?"\uE7BA":"\uE73E",15,warning?Design.Gold:Design.Green),0);
            Design.Put(row,Design.Label(message,13,null,true),1);
            var dismiss=Design.Button("×",DismissToast);dismiss.Padding=new Thickness(8,3,8,3);dismiss.MinHeight=28;
            AutomationProperties.SetName(dismiss,"Fechar notificação");
            Design.Put(row,dismiss,2);
            toastHost.Child=Design.Raised(row,new Thickness(13,11,10,11),Design.HeroFill);
            toastHost.Visibility=Visibility.Visible;
            Motion.Reveal(toastHost,11,180);
            toastTimer.Stop();toastTimer.Start();
        }

        void ShowResult(string title,string message,UIElement summary=null)
        {
            var content=Design.Stack();
            content.Margin=new Thickness(22);
            content.Children.Add(Design.Label(title,25,null,true));Design.Gap(content,13);
            if(summary!=null){content.Children.Add(summary);Design.Gap(content,12);}
            var result=ResultBox(message);result.MaxHeight=260;
            content.Children.Add(result);Design.Gap(content,14);
            var dialog=Design.Dialog(this,title,new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},680);
            var close=Design.Button("Fechar",()=>dialog.Close(),true);
            close.IsCancel=true;close.HorizontalAlignment=HorizontalAlignment.Right;
            content.Children.Add(close);
            dialog.ShowDialog();
        }

        bool Confirm(string title,string message)
        {
            var content=Design.Stack();
            content.Margin=new Thickness(23);
            content.Children.Add(Design.Label(title,23,null,true));Design.Gap(content,10);
            var copy=Design.Label(message,14,Design.Muted);
            var scroll=new ScrollViewer{Content=copy,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=SystemParameters.WorkArea.Height*0.48};
            content.Children.Add(scroll);Design.Gap(content,18);
            var dialog=Design.Dialog(this,title,content,540);
            var actions=Design.Row();actions.HorizontalAlignment=HorizontalAlignment.Right;
            var cancel=Design.Button("Cancelar",()=>dialog.DialogResult=false);
            cancel.IsCancel=true;cancel.IsDefault=true;
            actions.Children.Add(cancel);Design.Gap(actions,7);
            actions.Children.Add(Design.Button("Confirmar",()=>dialog.DialogResult=true,true));
            content.Children.Add(actions);
            dialog.Loaded+=(s,e)=>cancel.Focus();
            return dialog.ShowDialog()==true;
        }
    }
}
