using System;

namespace Tauchpad;

[Flags]
internal enum Edge { None=0, Left=1, Right=2, Top=4, Bottom=8 }

internal readonly record struct ZoneBox(double X,double Y,double W,double H)
{
    public const double Min=5;
    public const double Grid=2.5;
    internal static readonly double MaxX=Surface.Asus.Width, MaxY=Surface.Asus.Height;
    public static ZoneBox Corner(int i,double size)=>new(i%2==0?0:MaxX-size,i<2?0:MaxY-size,size,size);
    public ZoneBox Fit(bool circle)
    {
        double w=Math.Clamp(W,Min,MaxX),h=Math.Clamp(H,Min,MaxY);
        if(circle) w=h=Math.Min(w,h);
        return new(Math.Clamp(X,0,MaxX-w),Math.Clamp(Y,0,MaxY-h),w,h);
    }
    public bool Contains(double x,double y,bool circle)
    {
        double dx=(x-X)/W,dy=(y-Y)/H;
        if(!circle)return dx>=0 && dy>=0 && dx<=1.00000001 && dy<=1.00000001;
        return (dx-.5)*(dx-.5)+(dy-.5)*(dy-.5)<=.25000001;
    }
    private static double SnapAxis(double v,double max,bool snap)
    {
        if(snap && v<1.25) return 0;
        if(snap && max-v<1.25) return max;
        return Math.Clamp(snap?Math.Round(v/Grid)*Grid:v,0,max);
    }
    public ZoneBox Move(double dx,double dy,bool snap) =>
        new(SnapAxis(X+dx,MaxX-W,snap),SnapAxis(Y+dy,MaxY-H,snap),W,H);

    public static ZoneBox Draw(double ax,double ay,double bx,double by,bool snap)
    {
        ax=SnapAxis(ax,MaxX,snap); ay=SnapAxis(ay,MaxY,snap);
        bx=SnapAxis(bx,MaxX,snap); by=SnapAxis(by,MaxY,snap);
        return new ZoneBox(Math.Min(ax,bx),Math.Min(ay,by),Math.Abs(ax-bx),Math.Abs(ay-by)).Fit(false);
    }
    public ZoneBox Resize(Edge edges, double dx,double dy,bool snap,bool circle)
    {
        bool left=edges.HasFlag(Edge.Left),right=edges.HasFlag(Edge.Right);
        bool top=edges.HasFlag(Edge.Top),bottom=edges.HasFlag(Edge.Bottom);
        double w=left?X+W-SnapAxis(X+dx,MaxX,snap):right?SnapAxis(X+W+dx,MaxX,snap)-X:W;
        double h=top?Y+H-SnapAxis(Y+dy,MaxY,snap):bottom?SnapAxis(Y+H+dy,MaxY,snap)-Y:H;
        double maxW=left?X+W:right?MaxX-X:MaxX, maxH=top?Y+H:bottom?MaxY-Y:MaxY;
        w=Math.Clamp(w,Min,Math.Max(Min,maxW)); h=Math.Clamp(h,Min,Math.Max(Min,maxH));
        if(circle)
        {
            double length=!(left||right)?h:!(top||bottom)?w:Math.Abs(w-W)>=Math.Abs(h-H)?w:h;
            w=h=Math.Min(length,Math.Max(Min,Math.Min(maxW,maxH)));
        }
        double x=left?X+W-w:right?X:X+(W-w)/2;
        double y=top?Y+H-h:bottom?Y:Y+(H-h)/2;
        return new ZoneBox(x,y,w,h).Fit(circle);
    }
    public ZoneBox Size(double w,double h,bool circle) =>
        new ZoneBox(X+(W-w)/2,Y+(H-h)/2,w,h).Fit(circle);
}
