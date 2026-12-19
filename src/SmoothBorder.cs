using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ChineseWeeklyPlanner
{
    // Uniform corners with curvature continuous across the straight segments.
    // The first three points lie on the incoming edge, so curvature starts at
    // zero. Reflecting the second half across the diagonal preserves curvature.
    internal sealed class SmoothBorder : Border
    {
        internal static StreamGeometry Outline(Size size, double reach, double thickness)
        {
            double pad=thickness/2;
            double l=pad,t=pad,r=size.Width-pad,b=size.Height-pad;
            double d=Math.Max(0,Math.Min(reach,Math.Min(r-l,b-t)*.5));
            var shape=new StreamGeometry();
            using(var g=shape.Open()){
                g.BeginFigure(new Point(l+d,t),true,true);
                Turn(g,new Point(r-d,t),new Vector(d,0),new Vector(0,d));
                Turn(g,new Point(r,b-d),new Vector(0,d),new Vector(-d,0));
                Turn(g,new Point(l+d,b),new Vector(-d,0),new Vector(0,-d));
                Turn(g,new Point(l,t+d),new Vector(0,-d),new Vector(d,0));
            }
            shape.Freeze();
            return shape;
        }

        private static void Turn(StreamGeometryContext g, Point start, Vector along, Vector inward)
        {
            g.LineTo(start,true,true);
            g.BezierTo(start+.46*along, start+.68*along,
                start+.84*along+.16*inward,true,true);
            g.BezierTo(start+along+.32*inward,start+along+.54*inward,
                start+along+inward,true,true);
        }

        protected override void OnRender(DrawingContext context)
        {
            double width=BorderThickness.Left;
            if(RenderSize.Width<=width || RenderSize.Height<=width)return;
            var pen=width>0 && BorderBrush!=null ? new Pen(BorderBrush,width) : null;
            context.DrawGeometry(Background,pen,Outline(RenderSize,CornerRadius.TopLeft,width));
        }
    }
}
