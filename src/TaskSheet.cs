using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace ChineseWeeklyPlanner
{
    // Native adaptations of DawnUI Set 07 Format Mask and Snooze Picker.
    // Date parsing stays independent: only clock fields accept a dot as a separator.
    internal static class ClockField
    {
        internal static readonly string[] Times=Enumerable.Range(0,48).Select(n=>
            String.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}",n/2,n%2*30)).ToArray();
        internal static string Format(string input){
            var s=input.Trim().Replace('：',':').Replace('.',':').Replace('．',':').Replace('。',':');
            if((s.Length==3 || s.Length==4) && s.All(ch=>ch>='0' && ch<='9'))s=s.Insert(s.Length-2,":");
            DateTime value;
            return DateTime.TryParseExact(s,"H:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out value)
                ? value.ToString("HH:mm",CultureInfo.InvariantCulture) : s;
        }
        internal static int Initial(string clock,int slot,bool after){
            int index=slot==0?18:slot==1?28:slot==2?38:16;
            DateTime dt;
            if(DateTime.TryParseExact(Format(clock),"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out dt))
                index=dt.Hour*2+dt.Minute/30+(after?1:0);
            return Math.Min(47,index);
        }
    }

    internal sealed partial class GlassWeekWindow
    {
        private const string TaskXml=" xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' ";
        private static readonly string FieldTriggers=@"
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#8BBFBC'/></Trigger>
          <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#218B81'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Frame' Property='Opacity' Value='0.65'/></Trigger>";
        private static readonly ControlTemplate EditorTemplate=(ControlTemplate)XamlReader.Parse("<ControlTemplate "+TaskXml+@" TargetType='TextBox'>
            <Border Name='Frame' Background='#DFFFFFFF' CornerRadius='12' BorderThickness='1' BorderBrush='#CFDFE1' Padding='10,0'>
              <Grid>
                <TextBlock Name='Hint' VerticalAlignment='Center' Text='{TemplateBinding Tag}' Foreground='#82969D' Visibility='Collapsed' IsHitTestVisible='False'/>
                <ScrollViewer Name='PART_ContentHost' VerticalAlignment='Center'/>
              </Grid>
            </Border>
            <ControlTemplate.Triggers><Trigger Property='Text' Value=''><Setter TargetName='Hint' Property='Visibility' Value='Visible'/></Trigger>"+FieldTriggers+@"</ControlTemplate.Triggers>
            </ControlTemplate>");
        private static readonly ControlTemplate ChoiceTemplate=(ControlTemplate)XamlReader.Parse("<ControlTemplate "+TaskXml+@" TargetType='ComboBox'>
          <Grid>
            <Border x:Name='Frame' Background='#DFFFFFFF' CornerRadius='11' BorderBrush='#CFDFE1' BorderThickness='1'>
              <Grid>
                <ToggleButton x:Name='Open' Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
                  <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
                    <Grid Background='Transparent'>
                      <Path HorizontalAlignment='Right' Margin='0,0,11,0' Data='M0,0 L4,4 L8,0' Stroke='#3F696D' StrokeThickness='1.5' VerticalAlignment='Center' StrokeLineJoin='Round'/>
                    </Grid>
                  </ControlTemplate></ToggleButton.Template>
                </ToggleButton>
                <ContentPresenter x:Name='Display' Margin='11,0,24,0' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' VerticalAlignment='Center'/>
                <TextBlock x:Name='Hint' Margin='11,0,24,0' Foreground='#8EA1AA' IsHitTestVisible='False' VerticalAlignment='Center' Visibility='Collapsed' Text='--:--'/>
                <TextBox x:Name='PART_EditableTextBox' IsReadOnly='{TemplateBinding IsReadOnly}' Margin='9,0,28,0' Foreground='#16373F' Background='Transparent' BorderThickness='0' Padding='0' VerticalContentAlignment='Center' Visibility='Hidden'/>
              </Grid>
            </Border>
            <Popup x:Name='PART_Popup' Placement='Bottom' AllowsTransparency='True' Focusable='False' IsOpen='{TemplateBinding IsDropDownOpen}'>
              <Border MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='210' Margin='0,3' CornerRadius='12' BorderBrush='#BFD6DA' BorderThickness='1' Background='#FAFEFF' Padding='4'>
                <ScrollViewer x:Name='MenuScroll' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False'><ItemsPresenter/></ScrollViewer>
              </Border>
            </Popup>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsEditable' Value='True'>
              <Setter TargetName='Display' Property='Visibility' Value='Hidden'/>
              <Setter TargetName='PART_EditableTextBox' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='Text' Value=''><Setter TargetName='Hint' Property='Visibility' Value='Visible'/></Trigger>
            <Trigger Property='IsDropDownOpen' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#218B81'/></Trigger>"+FieldTriggers+@"</ControlTemplate.Triggers>
        </ControlTemplate>");
        private static readonly Style ChoiceRow=(Style)XamlReader.Parse("<Style "+TaskXml+@" TargetType='ComboBoxItem'>
          <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>
            <Border x:Name='Row' CornerRadius='7' Background='Transparent' Padding='8,6'>
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsSelected' Value='True'><Setter TargetName='Row' Property='Background' Value='#CDEEE8'/><Setter Property='Foreground' Value='#085F58'/></Trigger>
              <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='#DDF4F1'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate></Setter.Value></Setter></Style>");
        private static readonly ControlTemplate DeadlineTemplate=(ControlTemplate)XamlReader.Parse("<ControlTemplate "+TaskXml+@" TargetType='CheckBox'>
          <StackPanel Orientation='Horizontal' Background='Transparent' Cursor='Hand'>
            <Border x:Name='Track' Width='32' Height='19' CornerRadius='10' Background='#B7CACE' Margin='0,0,7,0'>
              <Ellipse x:Name='Handle' Fill='White' Width='15' Height='15' HorizontalAlignment='Left' Margin='2,0'/>
            </Border>
            <ContentPresenter VerticalAlignment='Center'/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'><Setter TargetName='Track' Property='Background' Value='#06796F'/><Setter TargetName='Handle' Property='HorizontalAlignment' Value='Right'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='Foreground' Value='#058478'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>");
        private static readonly ControlTemplate DateTemplate=(ControlTemplate)XamlReader.Parse("<ControlTemplate "+TaskXml+@" TargetType='DatePicker'>
            <Grid x:Name='PART_Root'>
              <Border x:Name='Frame' Background='#DFFFFFFF' BorderBrush='#CFDFE1' BorderThickness='1' CornerRadius='11'>
                <DockPanel>
                  <Button x:Name='PART_Button' DockPanel.Dock='Right' Width='32' Focusable='False' Cursor='Hand' ToolTip='选择日期'>
                    <Button.Template><ControlTemplate TargetType='Button'>
                      <Grid Background='Transparent'><Path Data='M1,3 H15 V15 H1 Z M1,7 H15 M5,1 V5 M11,1 V5' Stroke='#337D78' StrokeThickness='1.4' StrokeLineJoin='Round' HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid>
                    </ControlTemplate></Button.Template>
                  </Button>
                  <DatePickerTextBox x:Name='PART_TextBox' Background='Transparent' Margin='8,0,0,0' BorderThickness='0' VerticalContentAlignment='Center' Foreground='#16373F'/>
                </DockPanel>
              </Border>
              <Popup x:Name='PART_Popup' Placement='Bottom' AllowsTransparency='True' StaysOpen='False'/>
            </Grid>
            <ControlTemplate.Triggers>"+FieldTriggers+@"</ControlTemplate.Triggers></ControlTemplate>");

        private static void StyleChoice(ComboBox box){
            box.Template=ChoiceTemplate;box.ItemContainerStyle=ChoiceRow;
            box.Height=37;box.Foreground=Ink;box.FontSize=13;DesktopStyle.Scroll(box);
        }
        private static ComboBox TimeField(string initial,Func<int> anchor){
            var box=new ComboBox{IsEditable=true,IsTextSearchEnabled=false,Width=100,
                ItemsSource=ClockField.Times,Text=initial,StaysOpenOnEdit=true};
            StyleChoice(box);
            box.LostKeyboardFocus+=delegate{
                if(!box.IsKeyboardFocusWithin && !box.IsDropDownOpen)box.Text=ClockField.Format(box.Text);
            };
            box.DropDownOpened+=delegate{
                box.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(delegate{
                    if(!box.IsDropDownOpen)return;
                    int at=box.Text==""?anchor():ClockField.Initial(box.Text,0,false);
                    var element=box.ItemContainerGenerator.ContainerFromIndex(at) as ComboBoxItem;
                    var scroll=box.Template.FindName("MenuScroll",box) as ScrollViewer;
                    if(element!=null && scroll!=null){
                        scroll.UpdateLayout();
                        double y=element.TranslatePoint(new Point(),scroll).Y+scroll.VerticalOffset;
                        scroll.ScrollToVerticalOffset(Math.Max(0,y-element.ActualHeight*2));
                    }
                }));
            };
            return box;
        }

        private StackPanel TaskSurface(Window dlg,string caption){
            dlg.WindowStyle=WindowStyle.None;dlg.AllowsTransparency=true;dlg.Background=Brushes.Transparent;
            var body=new StackPanel{Margin=new Thickness(23,18,23,21)};
            var card=new SmoothBorder{CornerRadius=new CornerRadius(34),BorderThickness=new Thickness(1),
                BorderBrush=Brushes.White,Child=body,Background=Gradient(Color.FromArgb(248,226,246,244),Color.FromArgb(250,246,249,253))};
            card.Margin=new Thickness(11);
            card.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=17,ShadowDepth=3,Opacity=.22,Color=Color.FromRgb(16,51,64)};
            dlg.Content=card;
            var head=new DockPanel{Background=Brushes.Transparent,Margin=new Thickness(0,0,0,14)};
            var close=ActionButton("×",30,delegate{dlg.Close();});
            close.FontSize=18;close.Foreground=Muted;close.Background=Brush(145,255,255,255);
            AutomationProperties.SetName(close,"关闭");DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
            var badge=new Border{Background=Brush(255,199,235,228),CornerRadius=new CornerRadius(11),Width=32,Height=32,Margin=new Thickness(0,0,10,0)};
            badge.Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M1,2 H16 V17 H1 Z M1,7 H16 M5,0 V4 M12,0 V4 M5,12 L7,14 L12,9"),
                Stroke=Teal,StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            head.Children.Add(badge);
            var header=LabelText(caption,18,Ink);header.FontWeight=FontWeights.SemiBold;head.Children.Add(header);
            head.MouseLeftButtonDown+=delegate{if(!close.IsMouseOver && Mouse.LeftButton==MouseButtonState.Pressed)dlg.DragMove();};
            body.Children.Add(head);
            return body;
        }
    }
}
