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
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#778DE5DA'/></Trigger>
          <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#8FF1DE'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Frame' Property='Opacity' Value='0.65'/></Trigger>";
        private static ControlTemplate EditorTemplate { get { return cachedEditorTemplate.Value; } }
        private static readonly Lazy<ControlTemplate> cachedEditorTemplate=new Lazy<ControlTemplate>(()=>
            (ControlTemplate)XamlReader.Parse("<ControlTemplate "+TaskXml+@" TargetType='TextBox'>
            <Border Name='Frame' Background='#50091022' CornerRadius='12' BorderThickness='1' BorderBrush='#36FFFFFF' Padding='10,0'>
              <Grid>
                <TextBlock Name='Hint' VerticalAlignment='Center' Text='{TemplateBinding Tag}' Foreground='#A9BDCC' Visibility='Collapsed' IsHitTestVisible='False'/>
                <ScrollViewer Name='PART_ContentHost' VerticalAlignment='Center'/>
              </Grid>
            </Border>
            <ControlTemplate.Triggers><Trigger Property='Text' Value=''><Setter TargetName='Hint' Property='Visibility' Value='Visible'/></Trigger>"+FieldTriggers+@"</ControlTemplate.Triggers>
            </ControlTemplate>"));
        private static ControlTemplate ChoiceTemplate { get { return cachedChoiceTemplate.Value; } }
        private static readonly Lazy<ControlTemplate> cachedChoiceTemplate=new Lazy<ControlTemplate>(()=>
            (ControlTemplate)XamlReader.Parse("<ControlTemplate "+TaskXml+@" TargetType='ComboBox'>
          <Grid>
            <Border x:Name='Frame' Background='#50091022' CornerRadius='11' BorderBrush='#36FFFFFF' BorderThickness='1'>
              <Grid>
                <ToggleButton x:Name='Open' Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
                  <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
                    <Grid Background='Transparent'>
                      <Path HorizontalAlignment='Right' Margin='0,0,11,0' Data='M0,0 L4,4 L8,0' Stroke='#B4D5DA' StrokeThickness='1.5' VerticalAlignment='Center' StrokeLineJoin='Round'/>
                    </Grid>
                  </ControlTemplate></ToggleButton.Template>
                </ToggleButton>
                <ContentPresenter x:Name='Display' Margin='11,0,24,0' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' VerticalAlignment='Center'/>
                <TextBlock x:Name='Hint' Margin='11,0,24,0' Foreground='#B7C7D9' IsHitTestVisible='False' VerticalAlignment='Center' Visibility='Collapsed' Text='--:--'/>
                <TextBox x:Name='PART_EditableTextBox' CaretBrush='White' IsReadOnly='{TemplateBinding IsReadOnly}' Margin='9,0,28,0' Foreground='#F3F7FF' Background='Transparent' BorderThickness='0' Padding='0' VerticalContentAlignment='Center' Visibility='Hidden'/>
              </Grid>
            </Border>
            <Popup x:Name='PART_Popup' Placement='Bottom' AllowsTransparency='True' Focusable='False' IsOpen='{TemplateBinding IsDropDownOpen}'>
              <Border MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='210' Margin='0,3' CornerRadius='12' BorderBrush='#50FFFFFF' BorderThickness='1' Background='#F8222E44' Padding='4'>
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
            <Trigger Property='IsDropDownOpen' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#8FF1DE'/></Trigger>"+FieldTriggers+@"</ControlTemplate.Triggers>
        </ControlTemplate>"));
        private static Style ChoiceRow { get { return cachedChoiceRow.Value; } }
        private static readonly Lazy<Style> cachedChoiceRow=new Lazy<Style>(()=>
            (Style)XamlReader.Parse("<Style "+TaskXml+@" TargetType='ComboBoxItem'>
          <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>
            <Border x:Name='Row' TextElement.Foreground='#F3F7FF' CornerRadius='7' Background='Transparent' Padding='8,6'>
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsSelected' Value='True'><Setter TargetName='Row' Property='Background' Value='#429AF1DC'/><Setter Property='Foreground' Value='#97F9E5'/></Trigger>
              <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='#30A5ECE1'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate></Setter.Value></Setter></Style>"));
        internal static ControlTemplate SwitchSkin(){return DeadlineTemplate;}
        private static ControlTemplate DeadlineTemplate { get { return cachedDeadlineTemplate.Value; } }
        private static readonly Lazy<ControlTemplate> cachedDeadlineTemplate=new Lazy<ControlTemplate>(()=>
            (ControlTemplate)XamlReader.Parse("<ControlTemplate "+TaskXml+@" TargetType='CheckBox'>
          <StackPanel Orientation='Horizontal' Background='Transparent' Cursor='Hand'>
            <Border x:Name='Track' Width='32' Height='19' CornerRadius='10' Background='#55A7BACA' Margin='0,0,7,0'>
              <Ellipse x:Name='Handle' Fill='White' Width='15' Height='15' HorizontalAlignment='Left' Margin='2,0'/>
            </Border>
            <ContentPresenter VerticalAlignment='Center'/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'><Setter TargetName='Track' Property='Background' Value='#209E90'/><Setter TargetName='Handle' Property='HorizontalAlignment' Value='Right'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='Foreground' Value='#8FF1DE'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>"));
        private static ControlTemplate DateTemplate { get { return cachedDateTemplate.Value; } }
        private static readonly Lazy<ControlTemplate> cachedDateTemplate=new Lazy<ControlTemplate>(()=>
            (ControlTemplate)XamlReader.Parse("<ControlTemplate "+TaskXml+@" TargetType='DatePicker'>
            <Grid x:Name='PART_Root'>
              <Border x:Name='Frame' Background='#50091022' BorderBrush='#36FFFFFF' BorderThickness='1' CornerRadius='11'>
                <DockPanel>
                  <Button x:Name='PART_Button' DockPanel.Dock='Right' Width='32' Focusable='False' Cursor='Hand' ToolTip='选择日期'>
                    <Button.Template><ControlTemplate TargetType='Button'>
                      <Grid Background='Transparent'><Path Data='M1,3 H15 V15 H1 Z M1,7 H15 M5,1 V5 M11,1 V5' Stroke='#94EDDA' StrokeThickness='1.4' StrokeLineJoin='Round' HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid>
                    </ControlTemplate></Button.Template>
                  </Button>
                  <DatePickerTextBox x:Name='PART_TextBox' CaretBrush='White' Background='Transparent' Margin='8,0,0,0' BorderThickness='0' VerticalContentAlignment='Center' Foreground='#F3F7FF'>
                    <DatePickerTextBox.Template><ControlTemplate TargetType='DatePickerTextBox'>
                     <Grid Background='Transparent'>
                      <TextBlock x:Name='prompt' VerticalAlignment='Center' Text='未安排日期' Foreground='#BBC9D7' Visibility='Collapsed' IsHitTestVisible='False'/>
                      <ScrollViewer Name='PART_ContentHost' VerticalAlignment='Center'/>
                     </Grid>
                     <ControlTemplate.Triggers><Trigger Property='Text' Value=''><Setter TargetName='prompt' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers>
                    </ControlTemplate></DatePickerTextBox.Template>
                  </DatePickerTextBox>
                </DockPanel>
              </Border>
              <Popup x:Name='PART_Popup' Placement='Bottom' AllowsTransparency='True' StaysOpen='False'/>
            </Grid>
            <ControlTemplate.Triggers>"+FieldTriggers+@"</ControlTemplate.Triggers></ControlTemplate>"));

        private static void StyleChoice(ComboBox box){
            box.Template=ChoiceTemplate;box.ItemContainerStyle=ChoiceRow;
            box.Height=37;box.Foreground=Glass.Text;box.FontSize=13;DesktopStyle.Scroll(box);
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
            var body=new StackPanel{Margin=new Thickness(22,20,22,21)};
            Glass.Shell(dlg,body);
            body.Children.Add(Glass.Heading(dlg,caption,"\uE787"));
            return body;
        }
    }
}
