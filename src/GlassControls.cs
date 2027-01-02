using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Input;
using F=System.Windows.Forms;
using D=System.Drawing;
using G=System.Drawing.Drawing2D;

namespace ChineseWeeklyPlanner
{
    internal static class Glass
    {
        private const string Xml=" xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' ";
        internal static readonly SolidColorBrush Text=Ink("#F3F7FF"), Soft=Ink("#BBC9D7"), Mint=Ink("#8FF1DE"),
            Night=Ink("#102D32"), Error=Ink("#FFAD98"), Tint=Ink("#1AFFFFFF"), Stroke=Ink("#32FFFFFF");
        internal static SolidColorBrush Ink(string hex) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
        internal static ControlTemplate Skin(string type,string xaml)
        {return (ControlTemplate)XamlReader.Parse("<ControlTemplate "+Xml+" TargetType='"+type+"'>"+xaml+"</ControlTemplate>");}

        internal static Border Shell(Window win,UIElement content)
        {
            win.WindowStyle=WindowStyle.None;
            win.AllowsTransparency=true;
            win.Background=Brushes.Transparent;
            win.FontFamily=new FontFamily("Microsoft YaHei UI");
            win.Foreground=Text;
            var panel=new Border{CornerRadius=new CornerRadius(25),Margin=new Thickness(12),BorderThickness=new Thickness(1),
                BorderBrush=Ink("#52FFFFFF"),Child=content,
                Background=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(Ink("#F127424A").Color,0),new GradientStop(Ink("#F31E273C").Color,.47),
                    new GradientStop(Ink("#F3212036").Color,1)},new Point(0,0),new Point(1,1)),
                Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=21,ShadowDepth=5,Opacity=.32}};
            win.Content=panel;
            return panel;
        }

        internal static Button Button(string label,bool primary)
        {
            var button=new Button{Content=label,Foreground=primary?Night:Text,Background=primary?Mint:Tint,
                Height=34,MinWidth=70,Padding=new Thickness(14,0,14,0),BorderBrush=primary?Brushes.Transparent:Stroke,
                FontSize=13,Style=GlassWeekWindow.CreateButtonStyle()};
            System.Windows.Automation.AutomationProperties.SetName(button,label);
            return button;
        }

        internal static DockPanel Heading(Window win,string title,string icon)
        {
            var bar=new DockPanel{Background=Brushes.Transparent,Margin=new Thickness(0,0,0,18)};
            var close=Button("×",false); close.MinWidth=0;close.Width=close.Height=28;close.FontSize=17;
            close.ToolTip="关闭";close.Click+=delegate{win.Close();}; DockPanel.SetDock(close,Dock.Right);bar.Children.Add(close);
            var glyph=new TextBlock{Text=icon,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=17,Foreground=Mint,
                VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            bar.Children.Add(new Border{Child=glyph,Width=34,Height=34,CornerRadius=new CornerRadius(12),
                Background=Ink("#1F85EEDD"),Margin=new Thickness(0,0,11,0)});
            bar.Children.Add(new TextBlock{Text=title,FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=Text,VerticalAlignment=VerticalAlignment.Center});
            bar.MouseLeftButtonDown+=delegate{if(!close.IsMouseOver && Mouse.LeftButton==MouseButtonState.Pressed)win.DragMove();};
            return bar;
        }

        private static readonly ControlTemplate Pop=Skin("ContextMenu",@"
          <Border Background='#F320293D' BorderBrush='#53FFFFFF' BorderThickness='1' CornerRadius='15' Padding='6' Margin='6'>
           <Border.Effect><DropShadowEffect BlurRadius='10' ShadowDepth='2' Opacity='0.28'/></Border.Effect>
           <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
          </Border>");
        private static ControlTemplate Row { get { return cachedRow.Value; } }
        private static readonly Lazy<ControlTemplate> cachedRow=new Lazy<ControlTemplate>(()=>
            Skin("MenuItem",@"
          <Border Name='row' Background='Transparent' CornerRadius='9' Padding='10,0' Height='34'>
           <DockPanel>
            <TextBlock Text='{TemplateBinding Tag}' FontFamily='Segoe MDL2 Assets' Foreground='#96EADA' FontSize='14' Width='26' VerticalAlignment='Center'/>
            <TextBlock Name='check' DockPanel.Dock='Right' Text='✓' Foreground='#96EADA' Margin='16,0,0,0' VerticalAlignment='Center' Visibility='Hidden'/>
            <TextBlock DockPanel.Dock='Right' Text='{TemplateBinding InputGestureText}' Foreground='#AAC2D4' VerticalAlignment='Center' FontSize='11'/>
            <ContentPresenter ContentSource='Header' VerticalAlignment='Center'/>
           </DockPanel>
          </Border>
          <ControlTemplate.Triggers>
           <Trigger Property='IsChecked' Value='True'><Setter TargetName='check' Property='Visibility' Value='Visible'/><Setter TargetName='row' Property='Background' Value='#148FF1DE'/></Trigger>
           <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='row' Property='Background' Value='#318FF1DE'/></Trigger>
           <Trigger Property='IsEnabled' Value='False'><Setter TargetName='row' Property='Opacity' Value='.45'/></Trigger>
          </ControlTemplate.Triggers>"));
        // Keep a non-null menu for WPF mouse and keyboard discovery.
        internal static void DeferredMenu(FrameworkElement target,Action<ContextMenu> populate)
        {
            var menu=Menu();
            target.ContextMenu=menu;
            ContextMenuEventHandler first=null;
            first=delegate {
                target.ContextMenuOpening-=first;
                populate(menu);
            };
            target.ContextMenuOpening+=first;
        }
        private static readonly Lazy<ControlTemplate> Divider=new Lazy<ControlTemplate>(
            ()=>Skin("Separator","<Border Height='1' Background='#22FFFFFF' Margin='10,4'/>"));
        internal static ContextMenu Menu()
        {
            var menu=new ContextMenu{Template=Pop,FontSize=13,FontFamily=new FontFamily("Microsoft YaHei UI"),Foreground=Text,
                Background=Brushes.Transparent,HasDropShadow=false,MinWidth=186};
            menu.Opened+=delegate {
                foreach(object o in menu.Items)
                {
                    var item=o as MenuItem;
                    if(item==null){
                        var split=o as Separator;
                        if(split!=null)split.Template=Divider.Value;
                        continue;
                    }
                    string name=Convert.ToString(item.Header);
                    item.Foreground=name.Contains("删除")?Error:Text;
                    item.Tag=name.Contains("新建")?"\uE710":name.Contains("浅色")?"\uE706":name.Contains("深色")?"\uE708":
                        name.Contains("自动")?"\uE7C1":name.Contains("排序")?"\uE8CB":name.Contains("删除")?"\uE74D":
                        name.Contains("顺延")?"\uE8B5":name.Contains("待办")?"\uE73A":name.Contains("停止")?"\uE711":"\uE70F";
                    item.Cursor=Cursors.Hand;
                    item.Template=Row;
                }
            };
            return menu;
        }

        internal static ControlTemplate Tabs { get { return cachedTabs.Value; } }
        private static readonly Lazy<ControlTemplate> cachedTabs=new Lazy<ControlTemplate>(()=>
            Skin("TabControl",@"
            <DockPanel><Border DockPanel.Dock='Top' Background='#400D1625' CornerRadius='14' Padding='3' Margin='0,0,0,12'>
              <UniformGrid Rows='1' IsItemsHost='True'/>
            </Border><ContentPresenter ContentSource='SelectedContent' Name='PART_SelectedContentHost'/></DockPanel>"));
        internal static ControlTemplate Tab { get { return cachedTab.Value; } }
        private static readonly Lazy<ControlTemplate> cachedTab=new Lazy<ControlTemplate>(()=>
            Skin("TabItem",@"
            <Border x:Name='box' TextElement.Foreground='#C9D7E2' CornerRadius='11' Height='33' Background='Transparent'>
             <ContentPresenter ContentSource='Header' VerticalAlignment='Center' HorizontalAlignment='Center'/>
            </Border><ControlTemplate.Triggers>
             <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Background' Value='#15FFFFFF'/></Trigger>
             <Trigger Property='IsSelected' Value='True'><Setter TargetName='box' Property='Background' Value='#338FF1DE'/><Setter TargetName='box' Property='TextElement.Foreground' Value='#9AF5E4'/></Trigger>
            </ControlTemplate.Triggers>"));
        internal static ControlTemplate Range { get { return cachedRange.Value; } }
        private static readonly Lazy<ControlTemplate> cachedRange=new Lazy<ControlTemplate>(()=>
            Skin("Slider",@"
            <Grid Background='Transparent'>
             <Border Height='4' CornerRadius='2' Background='#30FFFFFF'/>
             <Track Name='PART_Track'>
              <Track.DecreaseRepeatButton><RepeatButton Focusable='False' Command='Slider.DecreaseLarge'>
               <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'><Border Height='4' CornerRadius='2' Background='#85E3D2' Margin='0,0,-8,0'/></Border></ControlTemplate></RepeatButton.Template>
              </RepeatButton></Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton><RepeatButton Focusable='False' Opacity='0' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton>
              <Track.Thumb><Thumb Width='17' Height='17' Cursor='Hand'><Thumb.Template>
                <ControlTemplate TargetType='Thumb'><Ellipse Name='knob' Fill='#F2FFFD' Stroke='#82E2D0' StrokeThickness='2'/>
                  <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='knob' Property='Fill' Value='#85E3D2'/></Trigger></ControlTemplate.Triggers>
                </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
             </Track></Grid>"));
    }

    // Retain NotifyIcon's native dismissal, keyboard and submenu behaviour.
    internal sealed class TrayGlass : F.ToolStripProfessionalRenderer
    {
        static readonly D.Color Ink=D.Color.FromArgb(31,40,59), Mint=D.Color.FromArgb(148,238,220);
        private static G.GraphicsPath Round(D.Rectangle r,int radius)
        {
            int d=2*radius;var p=new G.GraphicsPath();
            p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
        internal static void Apply(F.ToolStripDropDownMenu menu)
        {
            float scale=1;
            using(var graphics=menu.CreateGraphics())scale=graphics.DpiX/96f;
            int edge=(int)(6*scale);
            menu.Font=new D.Font("Microsoft YaHei UI",9.5f);
            menu.Renderer=new TrayGlass(); menu.BackColor=Ink;menu.ForeColor=D.Color.WhiteSmoke;
            menu.Padding=new F.Padding(edge,edge,edge,edge);
            menu.ShowImageMargin=true;
            foreach(F.ToolStripItem i in menu.Items){
                if(i is F.ToolStripSeparator)continue;
                i.Padding=new F.Padding(5,edge,edge+5,edge);
                i.ForeColor=D.Color.WhiteSmoke;
                var sub=i as F.ToolStripMenuItem;
                if(sub!=null && sub.HasDropDownItems)Apply((F.ToolStripDropDownMenu)sub.DropDown);
            }
            Action round=delegate{
                if(menu.Width<32 || menu.Height<32)return;
                using(var shape=Round(menu.ClientRectangle,Math.Min(15,(int)(12*scale))))menu.Region=new D.Region(shape);
            };
            menu.SizeChanged+=delegate{round();};round();
        }
        protected override void OnRenderToolStripBackground(F.ToolStripRenderEventArgs e){e.Graphics.Clear(Ink);}
        protected override void OnRenderToolStripBorder(F.ToolStripRenderEventArgs e){}
        protected override void OnRenderImageMargin(F.ToolStripRenderEventArgs e){}
        protected override void OnRenderItemCheck(F.ToolStripItemImageRenderEventArgs e){}
        protected override void OnRenderArrow(F.ToolStripArrowRenderEventArgs e){e.ArrowColor=Mint;base.OnRenderArrow(e);}
        protected override void OnRenderSeparator(F.ToolStripSeparatorRenderEventArgs e)
        {
            using(var p=new D.Pen(D.Color.FromArgb(65,80,98)))e.Graphics.DrawLine(p,9,3,e.Item.Width-9,3);
        }
        protected override void OnRenderMenuItemBackground(F.ToolStripItemRenderEventArgs e)
        {
            if(!e.Item.Selected || e.Item.Height<18)return;
            e.Graphics.SmoothingMode=G.SmoothingMode.AntiAlias;
            using(var p=Round(new D.Rectangle(1,1,e.Item.Width-3,e.Item.Height-2),8))
            using(var b=new D.SolidBrush(D.Color.FromArgb(48,78,91)))e.Graphics.FillPath(b,p);
        }
        protected override void OnRenderItemText(F.ToolStripItemTextRenderEventArgs e)
        {
            var item=e.Item as F.ToolStripMenuItem;
            string t=e.Text;
            if(String.IsNullOrEmpty(t))return;
            bool check=item!=null && item.Checked;
            string glyph=check?"\uE73E":t.Contains("外观")?"\uE790":t.Contains("更新")?"\uE895":t.Contains("隐藏")?"\uE890":
              t.Contains("显示")?"\uE8A5":t.Contains("休眠")?"\uE708":t.Contains("退出")?"\uE7E8":t.Contains("收起")?"\uE921":"\uE765";
            var r=e.TextRectangle;
            e.TextRectangle=new D.Rectangle(r.Left+3,0,Math.Max(1,r.Width-1),e.Item.Height);
            e.TextFormat=(e.TextFormat & ~F.TextFormatFlags.Bottom)|F.TextFormatFlags.VerticalCenter|F.TextFormatFlags.SingleLine;
            using(var font=new D.Font("Segoe MDL2 Assets",10))
                F.TextRenderer.DrawText(e.Graphics,glyph,font,new D.Rectangle(0,0,Math.Max(24,r.Left),e.Item.Height),Mint,
                    F.TextFormatFlags.HorizontalCenter|F.TextFormatFlags.VerticalCenter|F.TextFormatFlags.NoPadding);
            e.TextColor=t=="退出"?D.Color.LightSalmon:check?Mint:D.Color.WhiteSmoke;
            base.OnRenderItemText(e);
            if(t.Contains("新版本"))using(var dot=new D.SolidBrush(D.Color.Salmon))
                e.Graphics.FillEllipse(dot,e.Item.Width-15,e.Item.Height/2-3,6,6);
        }
    }
}