using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GameBoost
{
    internal static class Motion
    {
        public const int PageDuration=190;
        static readonly Dictionary<FrameworkElement,Action> active=new Dictionary<FrameworkElement,Action>();
        public static bool Enabled=true;

        public static bool Allowed(FrameworkElement element)
        {
            var window=Window.GetWindow(element);
            return Enabled && SystemParameters.ClientAreaAnimation && element.IsVisible &&
                (window==null || (window.IsVisible && window.WindowState!=WindowState.Minimized));
        }

        static DoubleAnimation Tween(double start,double end,int ms)
        {
            return new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(ms)){
                FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
        }

        static void Stop(FrameworkElement element)
        {
            Action stop;
            if(!active.TryGetValue(element,out stop))return;
            active.Remove(element);
            stop();
        }

        public static void Pause(Window window)
        {
            foreach(var element in active.Keys.Where(element=>Window.GetWindow(element)==window).ToArray())Stop(element);
        }

        static void Track(FrameworkElement owner,DoubleAnimation clock,Action cleanup)
        {
            active[owner]=cleanup;
            clock.Completed+=(sender,args)=>{
                Action current;
                if(active.TryGetValue(owner,out current)&&current==cleanup)Stop(owner);
            };
        }

        public static void Reveal(FrameworkElement element,double distance,int duration=PageDuration,bool horizontal=false)
        {
            Stop(element);
            if(!Allowed(element))return;
            var transform=new TranslateTransform();
            element.RenderTransform=transform;
            var axis=horizontal?TranslateTransform.XProperty:TranslateTransform.YProperty;
            var alpha=Tween(0.55,1,duration);
            Track(element,alpha,()=>{
                element.BeginAnimation(UIElement.OpacityProperty,null);
                transform.BeginAnimation(axis,null);
            });
            transform.BeginAnimation(axis,Tween(distance,0,duration));
            element.BeginAnimation(UIElement.OpacityProperty,alpha);
        }

        public static void Pop(FrameworkElement owner,FrameworkElement mark,double from,int duration=145)
        {
            Stop(owner);
            if(!Allowed(owner))return;
            var scale=new ScaleTransform(1,1);
            mark.RenderTransform=scale;
            var x=Tween(from,1,duration);
            Track(owner,x,()=>{
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
            });
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,x);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,Tween(from,1,duration));
        }

        public static void Number(FrameworkElement element,DependencyProperty property,double next,bool animate)
        {
            var previous=(double)element.GetValue(property);
            Stop(element);
            element.SetValue(property,next);
            if(!animate || !Allowed(element) || Math.Abs(next-previous)<0.5)return;
            var animation=Tween(previous,next,230);
            Track(element,animation,()=>element.BeginAnimation(property,null));
            element.BeginAnimation(property,animation);
        }
    }

    internal sealed class AnimatedMetric : TextBlock
    {
        bool hasValue;
        readonly string format;
        static readonly DependencyProperty DisplayedProperty=DependencyProperty.Register(
            "Displayed",typeof(double),typeof(AnimatedMetric),new PropertyMetadata(0d,(element,args)=>{
                var metric=(AnimatedMetric)element;
                metric.Text=((double)args.NewValue).ToString(metric.format);
            }));

        public AnimatedMetric(string format)
        {
            this.format=format;Text="—";Foreground=Design.Text;FontSize=32;
            FontWeight=FontWeights.SemiBold;
        }

        public void Read(double? value)
        {
            if(!value.HasValue)
            {
                Motion.Number(this,DisplayedProperty,0,false);
                hasValue=false;Text="—";return;
            }
            if(!hasValue)Text=value.Value.ToString(format);
            Motion.Number(this,DisplayedProperty,value.Value,hasValue);
            hasValue=true;
        }
    }
}
