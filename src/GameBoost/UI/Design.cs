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
    public static partial class Design
    {
        public static SolidColorBrush B(string hex)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b;
        }
        public static readonly Brush Bg=B("#111217"), Side=B("#17181E"), Surface=B("#1C1E25"), Soft=B("#272A33"),
            Line=B("#323541"), Text=B("#F3F4F7"), Muted=B("#A3A7B4"), Red=B("#FF5768"), Green=B("#70D8A8"), Gold=B("#F3B878"),
            AccentSurface=B("#34232D"), AccentStroke=B("#583540");
        internal const string TweakCheckStyle="TweakCheckBox";
        public static TextBlock Label(string text,double size=13,Brush color=null,bool bold=false)
        {
            return new TextBlock {Text=text, FontSize=size, Foreground=color??Text, FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
        }
        public static TextBlock Icon(string glyph, double size=16, Brush color=null)
        { var t=Label(glyph,size,color);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t; }
        public static Border Box(UIElement child,Thickness padding,Brush fill=null)
        { return new Border {Child=child,Background=fill??Surface,BorderBrush=Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(13),Padding=padding,SnapsToDevicePixels=true}; }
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
            var b=new Button {Content=text,Background=primary?PrimaryFill:Soft,Foreground=primary?B("#140B0E"):Text,Padding=new Thickness(15,8,15,8),
                Cursor=Cursors.Hand,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Left,MinHeight=36};
            b.Click+=(s,e)=>action();return b;
        }
        public static Button MenuButton(string caption,params Tuple<string,Action>[] actions)
        {
            var button=Button(caption+"  ▾",()=>{});
            var menu=new ContextMenu {Background=Surface,Foreground=Text};
            foreach(var item in actions)
            {
                var command=item;
                var entry=new MenuItem{Header=command.Item1};
                entry.Click+=(s,e)=>command.Item2();
                menu.Items.Add(entry);
            }
            button.ContextMenu=menu;
            button.Click+=(s,e)=>{
                menu.PlacementTarget=button;
                menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
                menu.IsOpen=true;
            };
            return button;
        }
        public static FrameworkElement Logo()
        {
            var p=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 7,2 L 30,2 25,9 12,9 7,17 18,17 20,14 14,14 18,10 29,10 21,23 0,23 0,16 Z"),
                Fill=Red,Stretch=Stretch.Uniform,Width=36,Height=31};
            return p;
        }
        internal static void AnimateTweakCheck(CheckBox check)
        {
            if(check.IsChecked!=true || !Motion.Allowed(check) || check.Template==null)return;
            var tick=check.Template.FindName("Tick",check) as FrameworkElement;
            if(tick==null)return;
            Motion.Pop(check,tick,0.55);
        }
        public static void Theme(Application app)
        {
            LoadGlobalStyles(app);
            app.Resources[SystemColors.WindowBrushKey]=Surface;
            app.Resources[SystemColors.WindowTextBrushKey]=Text;
            app.Resources[SystemColors.ControlBrushKey]=Soft;
            app.Resources[SystemColors.ControlTextBrushKey]=Text;
            app.Resources[SystemColors.HighlightBrushKey]=B("#593034");
            app.Resources[SystemColors.HighlightTextBrushKey]=Text;
            app.Resources[TweakCheckStyle]=(Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <DockPanel x:Name='Row' Background='Transparent'>
          <Border x:Name='Square' Width='17' Height='17' CornerRadius='4' BorderThickness='1'
                  BorderBrush='#747680' Background='#151619' Margin='0,0,6,0' VerticalAlignment='Center'>
            <Path x:Name='Tick' Data='M 1,5 L 4,8 L 9,2' Stroke='#101114' StrokeThickness='1.8'
                  StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
                  Opacity='0' RenderTransformOrigin='0.5,0.5' HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ContentPresenter VerticalAlignment='Center' RecognizesAccessKey='True'/>
        </DockPanel>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='Square' Property='BorderBrush' Value='#FF535A'/>
          </Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='Square' Property='Background' Value='#FF535A'/>
            <Setter TargetName='Square' Property='BorderBrush' Value='#FF535A'/>
            <Setter TargetName='Tick' Property='Opacity' Value='1'/>
          </Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'>
            <Setter TargetName='Square' Property='BorderBrush' Value='#F4F4F5'/>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'>
            <Setter Property='Cursor' Value='Arrow'/>
            <Setter TargetName='Row' Property='Opacity' Value='0.5'/>
          </Trigger>
          <MultiTrigger>
            <MultiTrigger.Conditions>
              <Condition Property='IsEnabled' Value='False'/>
              <Condition Property='IsChecked' Value='True'/>
            </MultiTrigger.Conditions>
            <Setter TargetName='Row' Property='Opacity' Value='1'/>
            <Setter TargetName='Square' Property='Background' Value='#66DDA4'/>
            <Setter TargetName='Square' Property='BorderBrush' Value='#66DDA4'/>
          </MultiTrigger>
          <MultiTrigger>
            <MultiTrigger.Conditions>
              <Condition Property='Tag' Value='Applied'/>
              <Condition Property='IsChecked' Value='True'/>
            </MultiTrigger.Conditions>
            <Setter TargetName='Square' Property='Background' Value='#70D8A8'/>
            <Setter TargetName='Square' Property='BorderBrush' Value='#70D8A8'/>
          </MultiTrigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
            app.Resources[typeof(CheckBox)]=app.Resources[TweakCheckStyle];
            app.Resources[typeof(ComboBox)]=(Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>
  <Setter Property='Foreground' Value='#F4F4F5'/>
  <Setter Property='Background' Value='#1A1C20'/>
  <Setter Property='BorderBrush' Value='#32343A'/>
  <Setter Property='MinHeight' Value='32'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBox'>
        <Grid>
          <ToggleButton x:Name='Switch' Focusable='False' ClickMode='Press' Foreground='{TemplateBinding Foreground}'
            Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
            IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
            <ToggleButton.Template>
              <ControlTemplate TargetType='ToggleButton'>
                <Border x:Name='Face' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='5'>
                  <Path HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,9,0' Stroke='#AFB0BA' StrokeThickness='1.5' Data='M 0,0 L 4,4 8,0'/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='Background' Value='#26282D'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter IsHitTestVisible='False' VerticalAlignment='Center' Margin='9,0,24,0' ClipToBounds='True'
            Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'/>
          <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True'
            Focusable='False' PopupAnimation='None' PlacementTarget='{Binding ElementName=Switch}'>
            <Border Background='#24262B' BorderBrush='#383A41' BorderThickness='1' CornerRadius='5'
              Padding='3' MinWidth='{Binding ActualWidth, ElementName=Switch}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
              <ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer>
            </Border>
          </Popup>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Switch' Property='BorderBrush' Value='#FF535A'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
            app.Resources[typeof(ComboBoxItem)]=(Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBoxItem'>
  <Setter Property='Foreground' Value='#F4F4F5'/>
  <Setter Property='Padding' Value='9,6'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='Row' Background='Transparent' CornerRadius='4' Padding='{TemplateBinding Padding}'>
          <ContentPresenter VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsSelected' Value='True'><Setter TargetName='Row' Property='Background' Value='#3A2930'/></Trigger>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='#4B333C'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
        }
    }

    public sealed class UsageGraph : FrameworkElement
    {
        static readonly Brush Fill=Design.Gradient("#67F34E62","#00F34E62",90);
        static readonly Pen GridLine=new Pen(Design.Line,1);
        static readonly Pen Stroke=new Pen(Design.Red,2);
        public IList<Sample> History;
        public string Metric="CPU";
        public static double? Value(Sample s,string key)
        {switch(key){case "CPU":return s.Cpu;case "RAM":return s.Ram;case "GPU":return s.Gpu;default:return s.Disk;}}
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w=Math.Max(1,ActualWidth-36), h=Math.Max(1,ActualHeight-22);
            for(int i=0;i<=4;i++)
            {
                double y=3+i*(h-6)/4;dc.DrawLine(GridLine,new Point(0,y),new Point(w,y));
                DrawText(dc,(100-i*25)+"%",w+7,Math.Max(0,y-6));
            }
            DrawText(dc,"−60 s",0,h+5);DrawText(dc,"−30 s",w/2-14,h+5);DrawText(dc,"Agora",w-26,h+5);
            if(History==null || History.Count==0 || !History.Any(sample=>Value(sample,Metric).HasValue))
            {
                DrawText(dc,"Sem amostras disponíveis",8,h/2-6);return;
            }
            DateTime end=History.Last().Time;
            var points=new List<Point>();
            foreach(var s in History)
            {
                double x=w*(1-(end-s.Time).TotalSeconds/60);
                if(x<0)continue;
                if(x<0)continue;
                var value=Value(s,Metric);
                if(!value.HasValue){Trace(dc,points,h);points.Clear();continue;}
                points.Add(new Point(x,3+(100-value.Value)*(h-6)/100));
            }
            Trace(dc,points,h);
        }
        static void Curve(StreamGeometryContext context,IList<Point> points)
        {
            for(int i=1;i<points.Count;i++)
            {
                Point left=points[i-1],right=points[i];
                double mid=(left.X+right.X)/2;
                context.BezierTo(new Point(mid,left.Y),new Point(mid,right.Y),right,true,false);
            }
        }
        static void Trace(DrawingContext dc,List<Point> pts,double h)
        {
            if(pts.Count==0)return;
            if(pts.Count>1)
            {
                var area=new StreamGeometry();var line=new StreamGeometry();
                using(var c=area.Open()){
                    c.BeginFigure(new Point(pts[0].X,h),true,true);
                    c.LineTo(pts[0],false,false);Curve(c,pts);c.LineTo(new Point(pts.Last().X,h),false,false);
                }
                using(var c=line.Open()){c.BeginFigure(pts[0],false,false);Curve(c,pts);}
                dc.DrawGeometry(Fill,null,area);dc.DrawGeometry(null,Stroke,line);
            }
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
