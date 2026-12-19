using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace GameBoost
{
    public static partial class Design
    {
        internal static readonly Brush PrimaryFill=Gradient("#FF7180","#F34E62",30);
        internal static readonly Brush HeroFill=Gradient("#262733","#1A1C24",32);
        internal static readonly Brush RailFill=Gradient("#1A1B23","#16171D",90);
        internal static readonly Brush UltraFill=Gradient("#34232D","#1C1D27",18);

        internal static Brush Gradient(string start,string end,double angle)
        {
            var brush=new LinearGradientBrush(B(start).Color,B(end).Color,angle);
            brush.Freeze();return brush;
        }

        internal static Border Raised(UIElement content,Thickness padding,Brush fill)
        {
            var card=Box(content,padding,fill);
            card.Effect=new DropShadowEffect{BlurRadius=18,ShadowDepth=3,Direction=270,Opacity=0.20};
            return card;
        }

        internal static Grid Split(FrameworkElement primary,FrameworkElement secondary,double narrowAt=660)
        {
            var grid=Columns(-2,14,-1);
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            Put(grid,primary,0);Put(grid,secondary,2);
            grid.SizeChanged+=(s,e)=>{
                bool narrow=e.NewSize.Width<narrowAt;
                Grid.SetColumnSpan(primary,narrow?3:1);
                Grid.SetColumnSpan(secondary,narrow?3:1);
                Grid.SetColumn(secondary,narrow?0:2);
                Grid.SetRow(secondary,narrow?1:0);
                secondary.Margin=narrow?new Thickness(0,12,0,0):new Thickness(0);
            };
            return grid;
        }

        static void LoadGlobalStyles(Application app)
        {
            app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='Button'>
    <Setter Property='Foreground' Value='#F3F4F7'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='Face' CornerRadius='9' Background='{TemplateBinding Background}' BorderBrush='Transparent' BorderThickness='1' SnapsToDevicePixels='True'>
            <Border x:Name='Feedback' Background='Transparent' CornerRadius='8' Padding='{TemplateBinding Padding}'>
              <ContentPresenter RecognizesAccessKey='True' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
            </Border>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='Feedback' Property='Background' Value='#16FFFFFF'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='Feedback' Property='Background' Value='#30000000'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='Face' Property='BorderBrush' Value='#FF7180'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter TargetName='Face' Property='Opacity' Value='0.52'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='TextBox'>
    <Setter Property='Foreground' Value='#F3F4F7'/>
    <Setter Property='CaretBrush' Value='#F3F4F7'/>
    <Setter Property='Background' Value='#1C1E25'/>
    <Setter Property='BorderBrush' Value='#323541'/>
    <Setter Property='Padding' Value='10,8'/>
    <Setter Property='MinHeight' Value='35'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border x:Name='Field' CornerRadius='8' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}'
                  BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'>
            <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Stretch' Focusable='False'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsKeyboardFocusWithin' Value='True'>
              <Setter TargetName='Field' Property='BorderBrush' Value='#FF7180'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter TargetName='Field' Property='Opacity' Value='0.55'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='ScrollStep' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='ScrollGrip' TargetType='Thumb'>
    <Setter Property='MinHeight' Value='18'/>
    <Setter Property='MinWidth' Value='18'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Thumb'>
        <Border x:Name='Grip' Background='#555966' CornerRadius='4' Margin='2'/>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Grip' Property='Background' Value='#878A99'/></Trigger>
          <Trigger Property='IsDragging' Value='True'><Setter TargetName='Grip' Property='Background' Value='#FF7180'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <ControlTemplate x:Key='VerticalScroll' TargetType='ScrollBar'>
    <Border Background='#17181E' CornerRadius='5'>
      <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
        <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource ScrollStep}' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb Style='{StaticResource ScrollGrip}' MinWidth='0'/></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource ScrollStep}' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
      </Track>
    </Border>
  </ControlTemplate>
  <ControlTemplate x:Key='HorizontalScroll' TargetType='ScrollBar'>
    <Border Background='#17181E' CornerRadius='5'>
      <Track x:Name='PART_Track' Orientation='Horizontal'>
        <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource ScrollStep}' Command='ScrollBar.PageLeftCommand'/></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb Style='{StaticResource ScrollGrip}' MinHeight='0'/></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource ScrollStep}' Command='ScrollBar.PageRightCommand'/></Track.IncreaseRepeatButton>
      </Track>
    </Border>
  </ControlTemplate>
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='11'/>
    <Setter Property='Template' Value='{StaticResource VerticalScroll}'/>
    <Style.Triggers><Trigger Property='Orientation' Value='Horizontal'>
      <Setter Property='Width' Value='Auto'/>
      <Setter Property='Height' Value='11'/>
      <Setter Property='Template' Value='{StaticResource HorizontalScroll}'/>
    </Trigger></Style.Triggers>
  </Style>
  <Style TargetType='DataGrid'>
    <Setter Property='Background' Value='#17181E'/>
    <Setter Property='Foreground' Value='#F3F4F7'/>
    <Setter Property='BorderBrush' Value='#323541'/>
    <Setter Property='RowBackground' Value='#1C1E25'/>
    <Setter Property='AlternatingRowBackground' Value='#21232C'/>
    <Setter Property='HorizontalGridLinesBrush' Value='#323541'/>
    <Setter Property='VerticalGridLinesBrush' Value='#323541'/>
  </Style>
  <Style TargetType='DataGridColumnHeader'>
    <Setter Property='Background' Value='#252832'/>
    <Setter Property='Foreground' Value='#E1E3EB'/>
    <Setter Property='Padding' Value='9,8'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
  </Style>
  <Style TargetType='Expander'>
    <Setter Property='Foreground' Value='#F3F4F7'/>
  </Style>
  <Style TargetType='ProgressBar'>
    <Setter Property='Background' Value='#2D303B'/>
    <Setter Property='Foreground' Value='#FF5768'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ProgressBar'>
        <Grid ClipToBounds='True'>
          <Border x:Name='PART_Track' Background='{TemplateBinding Background}' CornerRadius='4'/>
          <Border x:Name='PART_Indicator' Background='{TemplateBinding Foreground}' CornerRadius='4' HorizontalAlignment='Left'/>
        </Grid>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
</ResourceDictionary>"));
        }
    }

    internal sealed class AdaptiveTiles : Panel
    {
        readonly double minimum,gap;
        readonly int limit;
        public AdaptiveTiles(double minimum,int limit,double gap=12){this.minimum=minimum;this.limit=limit;this.gap=gap;}
        int Columns(double width)
        {
            return Math.Max(1,Math.Min(Math.Min(limit,InternalChildren.Count),(int)Math.Floor((width+gap)/(minimum+gap))));
        }
        protected override Size MeasureOverride(Size available)
        {
            double width=double.IsInfinity(available.Width)?minimum*limit+gap*(limit-1):available.Width;
            int cols=Columns(width);
            double tile=Math.Max(0,(width-gap*(cols-1))/cols);
            double height=0,row=0;
            for(int i=0;i<InternalChildren.Count;i++)
            {
                var child=InternalChildren[i];
                child.Measure(new Size(tile,double.PositiveInfinity));row=Math.Max(row,child.DesiredSize.Height);
                if(i%cols==cols-1 || i==InternalChildren.Count-1){height+=row+gap;row=0;}
            }
            return new Size(width,Math.Max(0,height-gap));
        }
        protected override Size ArrangeOverride(Size size)
        {
            int cols=Columns(size.Width);
            double tile=Math.Max(0,(size.Width-gap*(cols-1))/cols),y=0;
            for(int start=0;start<InternalChildren.Count;start+=cols)
            {
                int length=Math.Min(cols,InternalChildren.Count-start);
                double height=Enumerable.Range(start,length).Max(i=>InternalChildren[i].DesiredSize.Height);
                for(int col=0;col<length;col++)
                    InternalChildren[start+col].Arrange(new Rect(col*(tile+gap),y,tile,height));
                y+=height+gap;
            }
            return size;
        }
    }
}
