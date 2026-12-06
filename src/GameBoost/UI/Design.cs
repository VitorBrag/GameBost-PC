using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Collections.Generic;

namespace GameBoost
{
    public static class Design
    {
        public static SolidColorBrush B(string hex)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b;
        }
        public static readonly Brush Bg=B("#101114"), Side=B("#151619"), Surface=B("#1A1C20"), Soft=B("#24262B"),
            Line=B("#32343A"), Text=B("#F4F4F5"), Muted=B("#AFB0BA"), Red=B("#FF535A"), Green=B("#66DDA4");
        public static TextBlock Label(string text,double size=13,Brush color=null,bool bold=false)
        {
            return new TextBlock {Text=text, FontSize=size, Foreground=color??Text, FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
        }
        public static TextBlock Icon(string glyph, double size=16, Brush color=null)
        { var t=Label(glyph,size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t; }
        public static Border Box(UIElement child,Thickness padding,Brush fill=null)
        { return new Border {Child=child,Background=fill??Surface,BorderBrush=Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Padding=padding}; }
        public static StackPanel Stack(){return new StackPanel();}
        public static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
        public static void Gap(Panel p,double h){p.Children.Add(new Border{Height=h,Width=h});}
        public static Grid Columns(params double[] widths)
        {
            var g=new Grid();foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<0?new GridLength(-w,GridUnitType.Star):new GridLength(w)});return g;
        }
        public static void Put(Grid g,UIElement el,int col){Grid.SetColumn(el,col);g.Children.Add(el);}
        public static Button Button(string text,Action action,bool primary=false)
        {
            var b=new Button {Content=text,Background=primary?Red:Soft,Foreground=primary?B("#101114"):Text,Padding=new Thickness(14,8,14,8),
                Cursor=Cursors.Hand,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Left,MinHeight=34};
            b.Click+=(s,e)=>action();return b;
        }
        public static FrameworkElement Logo()
        {
            var p=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 7,2 L 30,2 25,9 12,9 7,17 18,17 20,14 14,14 18,10 29,10 21,23 0,23 0,16 Z"),
                Fill=Red,Stretch=Stretch.Uniform,Width=36,Height=31};
            return p;
        }
        public static void Theme(Application app)
        {
            app.Resources[SystemColors.WindowBrushKey]=Surface;
            app.Resources[SystemColors.WindowTextBrushKey]=Text;
            app.Resources[SystemColors.ControlBrushKey]=Soft;
            app.Resources[SystemColors.ControlTextBrushKey]=Text;
            app.Resources[SystemColors.HighlightBrushKey]=B("#593034");
            app.Resources[SystemColors.HighlightTextBrushKey]=Text;
            app.Resources[typeof(Button)]=(Style)System.Windows.Markup.XamlReader.Parse(
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='bd' CornerRadius='6' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.82'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
        }
    }

    public sealed class UsageGraph : FrameworkElement
    {
        public IList<Sample> History;
        public string Metric="CPU";
        public static double? Value(Sample s,string key)
        {switch(key){case "CPU":return s.Cpu;case "RAM":return s.Ram;case "GPU":return s.Gpu;default:return s.Disk;}}
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w=Math.Max(1,ActualWidth-36), h=Math.Max(1,ActualHeight-22);
            var grid=new Pen(Design.Line,1);grid.DashStyle=new DashStyle(new double[]{3,4},0);
            for(int i=0;i<=4;i++)
            {
                double y=3+i*(h-6)/4; dc.DrawLine(grid,new Point(0,y),new Point(w,y));
                DrawText(dc,(100-i*25)+"%",w+7,y-6);
            }
            if(History==null || History.Count==0)return;
            DateTime end=History.Last().Time;
            DrawText(dc,"−60 s",0,h+5);DrawText(dc,"−30 s",w/2-14,h+5);DrawText(dc,"Agora",w-26,h+5);
            var points=new List<Point>();
            foreach(var s in History)
            {
                double x=w*(1-(end-s.Time).TotalSeconds/60);
                if(x<0)continue;
                var value=Value(s,Metric);
                if(!value.HasValue){Trace(dc,points,h);points.Clear();continue;}
                points.Add(new Point(x,3+(100-value.Value)*(h-6)/100));
            }
            Trace(dc,points,h);
        }
        static void Trace(DrawingContext dc,List<Point> pts,double h)
        {
            if(pts.Count==0)return;
            var path=new StreamGeometry();
            using(var c=path.Open()){c.BeginFigure(new Point(pts[0].X,h),true,true);c.PolyLineTo(pts,true,false);c.LineTo(new Point(pts.Last().X,h),true,false);}
            var fill=new LinearGradientBrush(Design.B("#653036").Color,Design.B("#1A1C20").Color,90);
            dc.DrawGeometry(fill,null,path);
            for(int i=1;i<pts.Count;i++)dc.DrawLine(new Pen(Design.Red,2),pts[i-1],pts[i]);
            dc.DrawEllipse(Design.Red,null,pts.Last(),3,3);
        }
        void DrawText(DrawingContext dc,string text,double x,double y)
        {
            var f=new FormattedText(text,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),10,Design.Muted,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(f,new Point(x,y));
        }
    }
}
