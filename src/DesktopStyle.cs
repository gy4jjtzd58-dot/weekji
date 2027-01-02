using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace ChineseWeeklyPlanner
{
    internal static class DesktopStyle
    {
        private static readonly SolidColorBrush BoxEdge=new SolidColorBrush(Color.FromArgb(175,55,86,97));
        static DesktopStyle(){BoxEdge.Freeze();}
        const string Xml=" xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' ";
        static readonly ControlTemplate BoxTemplate=(ControlTemplate)XamlReader.Parse("<ControlTemplate "+Xml+@" TargetType='CheckBox'>
            <Grid Width='16' Height='16' Background='Transparent'>
              <Border Name='Box' Margin='0.8' CornerRadius='4.3' BorderThickness='1.2' Background='#22FFFFFF' BorderBrush='{TemplateBinding BorderBrush}'>
                <Path Name='Tick' Data='M 0,3 L 3,6 L 8,0' Stroke='White' StrokeThickness='1.65' StrokeLineJoin='Round'
                    StrokeStartLineCap='Round' StrokeEndLineCap='Round' HorizontalAlignment='Center' VerticalAlignment='Center' Opacity='0'/>
              </Border>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='Background' Value='#55FFFFFF'/><Setter TargetName='Box' Property='BorderBrush' Value='#0A736A'/></Trigger>
              <Trigger Property='IsChecked' Value='True'><Setter TargetName='Box' Property='Background' Value='#19766F'/><Setter TargetName='Box' Property='BorderBrush' Value='#19766F'/><Setter TargetName='Tick' Property='Opacity' Value='1'/></Trigger>
              <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#147FCC'/></Trigger>
            </ControlTemplate.Triggers></ControlTemplate>");
        static readonly Style Slim=(Style)XamlReader.Parse("<Style "+Xml+@" TargetType='ScrollBar'>
           <Setter Property='Width' Value='7'/>
           <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
             <Grid Background='Transparent'>
              <Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
               <Track.DecreaseRepeatButton><RepeatButton Focusable='False' Opacity='0' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
               <Track.Thumb><Thumb MinHeight='14'><Thumb.Template><ControlTemplate TargetType='Thumb'>
                 <Border Background='Transparent'><Border Name='Slider' CornerRadius='2' Margin='2,0,1,0' Background='#8240646A'/></Border>
                 <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Slider' Property='Background' Value='#C414766A'/></Trigger></ControlTemplate.Triggers>
               </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
               <Track.IncreaseRepeatButton><RepeatButton Focusable='False' Opacity='0' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
              </Track>
             </Grid>
           </ControlTemplate></Setter.Value></Setter>
           <Setter Property='Opacity' Value='0'/>
           <Style.Triggers><DataTrigger Binding='{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType=ScrollViewer}}' Value='True'><Setter Property='Opacity' Value='1'/></DataTrigger>
           <Trigger Property='IsMouseCaptureWithin' Value='True'><Setter Property='Opacity' Value='1'/></Trigger></Style.Triggers>
        </Style>");
        internal static void Scroll(FrameworkElement e) { e.Resources[typeof(ScrollBar)]=Slim; }
        internal static DoubleAnimation Tween(double from,double to,int ms)
        {
            return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?ms:0)){
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        }
        internal static void Box(CheckBox box,bool animate)
        {
            box.Template=BoxTemplate;box.BorderBrush=BoxEdge;
            if (!animate || !SystemParameters.ClientAreaAnimation) return;
            var scale=new ScaleTransform();
            box.RenderTransformOrigin=new Point(.5,.5);
            box.RenderTransform=scale;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,Tween(.68,1,190));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,Tween(.68,1,190));
            if (box.IsChecked!=true) return;
            box.ApplyTemplate();
            var tick=box.Template.FindName("Tick",box) as Path;
            if(tick!=null){
                tick.StrokeDashArray=new DoubleCollection{10,10};
                tick.BeginAnimation(Shape.StrokeDashOffsetProperty,Tween(10,0,210));
            }
        }
        internal static void Strike(TextBlock label,bool done,bool animate)
        {
            if(!done) {
                if(animate)label.BeginAnimation(UIElement.OpacityProperty,Tween(.48,1,180));
                return;
            }
            label.Opacity=.50;
            label.TextDecorations=TextDecorations.Strikethrough;
            if(!animate)return;
            label.BeginAnimation(UIElement.OpacityProperty,Tween(1,.50,235));
            var ink=new SolidColorBrush(((SolidColorBrush)label.Foreground).Color);
            var pen=new Pen(ink,1.1);
            pen.DashStyle=new DashStyle(new double[]{2000,2000},0);
            var dash=pen.DashStyle;
            label.TextDecorations=new TextDecorationCollection{new TextDecoration(TextDecorationLocation.Strikethrough,
                pen,0,TextDecorationUnit.Pixel,TextDecorationUnit.Pixel)};
            label.Loaded+=delegate{
                if(!dash.IsFrozen)dash.BeginAnimation(DashStyle.OffsetProperty,Tween(2000,2000-Math.Max(10,label.ActualWidth),220));
            };
        }
    }

    internal sealed class WeekRing : FrameworkElement
    {
        static readonly DependencyProperty Fraction=DependencyProperty.Register("Fraction",typeof(double),typeof(WeekRing),
            new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender));
        internal SolidColorBrush RingInk=new SolidColorBrush(Color.FromRgb(14,100,94));
        internal double Value { get { return (double)GetValue(Fraction); } }
        internal void Set(int done,int total)
        {
            double ratio=total==0?0:done/(double)total;
            double previous=(double)GetValue(Fraction);
            if(ratio==previous && ratio==(double)GetAnimationBaseValue(Fraction))return;
            SetValue(Fraction,ratio);
            BeginAnimation(Fraction,DesktopStyle.Tween(previous,ratio,265));
        }
        protected override void OnRender(DrawingContext dc)
        {
            // Scale the track, arc, percentage and check together from the 38 DIP design.
            double scale=Math.Min(RenderSize.Width,RenderSize.Height)/38.0;
            dc.PushTransform(new ScaleTransform(scale,scale));
            DrawRing(dc);
            dc.Pop();
        }
        private void DrawRing(DrawingContext dc)
        {
            var center=new Point(19,19);
            var color=RingInk;
            var pen=new Pen(color,2.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            dc.DrawEllipse(Brushes.Transparent,new Pen(new SolidColorBrush(Color.FromArgb(48,34,87,95)),2.6),center,16,16);
            double f=(double)GetValue(Fraction);
            if(f>=1){
                dc.DrawEllipse(null,pen,center,16,16);
                dc.DrawLine(pen,new Point(13,19),new Point(17,23));
                dc.DrawLine(pen,new Point(17,23),new Point(25,15));
                return;
            }
            if(f>0){
                double a=f*Math.PI*2;
                var geo=new StreamGeometry();
                using(var g=geo.Open()){
                    g.BeginFigure(new Point(19,3),false,false);
                    g.ArcTo(new Point(19+16*Math.Sin(a),19-16*Math.Cos(a)),new Size(16,16),0,f>.5,SweepDirection.Clockwise,true,false);
                }
                dc.DrawGeometry(null,pen,geo);
            }
            var t=new FormattedText(Math.Min(99,Math.Round(f*100))+"%",System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,new Typeface("Segoe UI Semibold"),10.5,color,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(t,new Point(19-t.Width/2,19-t.Height/2));
        }
    }
}
