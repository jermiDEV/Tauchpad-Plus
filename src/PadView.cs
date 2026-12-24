using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Globalization;

namespace Tauchpad;
public sealed class PadView : FrameworkElement
{
    internal Preferences Config = new();
    internal int Selected = -1;
    internal Action<int>? Pick, OpenApp;
    internal Action<int,ZoneBox>? Commit;
    internal Action<ZoneBox?>? Preview;
    internal Action<int,Point>? Menu;
    internal Action? Disarm;
    internal RunningApp?[] Apps = [];
    private static readonly DependencyProperty PulseProperty = DependencyProperty.Register("Pulse",typeof(double),typeof(PadView),
        new FrameworkPropertyMetadata(1d,FrameworkPropertyMetadataOptions.AffectsRender));
    private int flashZone=-1;
    internal int Flash
    {
        get=>flashZone;
        set
        {
            if(flashZone==value)return;
            flashZone=value;
            if(value>=0 && SystemParameters.ClientAreaAnimation)
                BeginAnimation(PulseProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(410))
                    {EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
            InvalidateVisual();
        }
    }
    internal int Tracking=-1;
    internal double Fraction;
    internal bool Armed;
    private readonly Finger[] fingers=new Finger[5];
    private int count,hover=-1,moving=-1;
    private Point start;
    private Edge edge;
    private ZoneBox original;
    private ZoneBox? ghost;
    private bool dragging;
    private const double W=680,H=350;
    private static readonly double ScaleX=W/ZoneBox.MaxX,ScaleY=H/ZoneBox.MaxY;
    private static readonly (double x,double y,Edge e)[] Anchors=[
        (0,0,Edge.Left|Edge.Top),(.5,0,Edge.Top),(1,0,Edge.Right|Edge.Top),
        (0,.5,Edge.Left),(1,.5,Edge.Right),(0,1,Edge.Left|Edge.Bottom),
        (.5,1,Edge.Bottom),(1,1,Edge.Right|Edge.Bottom)];
    private static Point Mm(Point p)=>new(p.X/ScaleX,p.Y/ScaleY);
    private static Rect RectOf(ZoneBox b)=>new(b.X*ScaleX,b.Y*ScaleY,b.W*ScaleX,b.H*ScaleY);
    internal int Hit(Point pt)
    {
        Point mm=Mm(pt);
        return Surface.Asus.Hit(new Finger(0,mm.X,mm.Y),Config.Zones);
    }
    private static Point Handle(Rect r,double x,double y) =>
        new(Math.Clamp(r.Left+x*r.Width,3,W-3),Math.Clamp(r.Top+y*r.Height,3,H-3));
    private Edge EdgeAt(Point p)
    {
        if(Selected<0 || Selected>=Config.Zones.Length)return Edge.None;
        var r=RectOf(Config.Zones[Selected].Box);
        foreach(var a in Anchors)
        {
            var d=p-Handle(r,a.x,a.y);
            if(Math.Abs(d.X)<=6 && Math.Abs(d.Y)<=6) return a.e;
        }
        if(Config.Zones[Selected].Circle)return Edge.None;
        r.Inflate(4,4);
        if(!r.Contains(p))return Edge.None;
        if(Math.Abs(p.X-r.Left-4)<4)return Edge.Left;
        if(Math.Abs(p.X-r.Right+4)<4)return Edge.Right;
        if(Math.Abs(p.Y-r.Top-4)<4)return Edge.Top;
        if(Math.Abs(p.Y-r.Bottom+4)<4)return Edge.Bottom;
        return Edge.None;
    }
    private static Cursor Pointer(Edge e)=>e switch
    {
        Edge.Top or Edge.Bottom=>Cursors.SizeNS,
        Edge.Left or Edge.Right=>Cursors.SizeWE,
        (Edge.Left|Edge.Top) or (Edge.Right|Edge.Bottom)=>Cursors.SizeNWSE,
        _=>Cursors.SizeNESW
    };
    public bool Editing=>dragging;
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        BeginEdit(e.GetPosition(this),e.ClickCount);
        if(dragging && !CaptureMouse()) Finish();
        e.Handled=true;
    }
    internal void BeginEdit(Point pt,int clicks=1)
    {
        edge=Armed?Edge.None:EdgeAt(pt);
        moving=Armed?-1:edge!=Edge.None?Selected:Hit(pt);
        if(moving>=0)
        {
            Pick?.Invoke(moving);
            original=Config.Zones[moving].Box;
            if(clicks==2 && edge==Edge.None){ OpenApp?.Invoke(moving); return; }
        }
        start=pt; ghost=null;
        dragging=true;
    }
    private void Drag(Point p)
    {
        if((p-start).Length<3 && ghost==null)return;
        var from=Mm(start); var to=Mm(p); var d=to-from;
        bool snap=Config.Snap && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        ghost=moving<0?ZoneBox.Draw(from.X,from.Y,to.X,to.Y,snap):
            edge==Edge.None?original.Move(d.X,d.Y,snap):
            original.Resize(edge,d.X,d.Y,snap,Config.Zones[moving].Circle);
        Preview?.Invoke(ghost);
        InvalidateVisual();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p=e.GetPosition(this);
        if(dragging){ Drag(p);return; }
        int i=Hit(p);
        if(i!=hover){hover=i;InvalidateVisual();}
        var cursor=EdgeAt(p);
        Cursor=Armed?Cursors.Cross:cursor!=Edge.None?Pointer(cursor):i>=0?Cursors.SizeAll:Cursors.Cross;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if(!dragging)return;
        EndEdit(e.GetPosition(this));
        e.Handled=true;
    }
    internal void EndEdit(Point p)
    {
        if(!dragging)return;
        Drag(p);
        var result=ghost;
        if(Armed && result==null)
        {
            var mm=Mm(start);
            result=new ZoneBox(mm.X-9,mm.Y-6,18,12).Fit(false);
        }
        int i=moving;
        Finish();
        if(result is {} box && (i<0 || box!=original))Commit?.Invoke(i,box);
    }
    private void Finish()
    {
        dragging=false;
        if(IsMouseCaptured)ReleaseMouseCapture();
        ghost=null;
        Preview?.Invoke(null);
        Disarm?.Invoke();
        InvalidateVisual();
    }
    internal void Abort() { if(dragging || Armed)Finish(); }
    protected override void OnLostMouseCapture(MouseEventArgs e){if(dragging)Finish();}
    protected override void OnMouseLeave(MouseEventArgs e){hover=-1;InvalidateVisual();}
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        Abort();
        var pt=e.GetPosition(this);int i=Hit(pt);
        if(i>=0)Pick?.Invoke(i);
        Menu?.Invoke(i,Mm(pt)); e.Handled=true;
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if(Selected<0 || dragging)return;
        if(e.Key==Key.Enter){OpenApp?.Invoke(Selected); e.Handled=true;return;}
        double step=Keyboard.Modifiers.HasFlag(ModifierKeys.Control)?.25:1;
        double dx=e.Key==Key.Left?-step:e.Key==Key.Right?step:0;
        double dy=e.Key==Key.Up?-step:e.Key==Key.Down?step:0;
        if(dx==0 && dy==0)return;
        var z=Config.Zones[Selected];
        var b=z.Box;
        var next=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?
            b.Size(Math.Max(ZoneBox.Min,b.W+(z.Circle?dx+dy:dx)),Math.Max(ZoneBox.Min,b.H+(z.Circle?dx+dy:dy)),z.Circle):
            b.Move(dx,dy,false);
        if(next!=b)Commit?.Invoke(Selected,next);
        e.Handled=true;
    }
    internal void Update(ReadOnlySpan<Finger> frame)
    {
        count=0;
        foreach(var f in frame) if(f.Down && count<fingers.Length)fingers[count++]=f;
        InvalidateVisual();
    }
    private DrawingGroup? plate;
    internal void ResetPlate(){plate=null; InvalidateVisual();}
    private Brush Ink(string key)=>(Brush)FindResource(key);
    private DrawingGroup Plate()
    {
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open())
        {
            var area=new Rect(0,0,W,H);
            var border=new RectangleGeometry(area,20,20);
            dc.PushClip(border);
            dc.DrawRectangle(Ink("PadBase"),null,area);
            dc.DrawRectangle(Ink("PadSheen"),null,area);
            dc.DrawRectangle(Ink("PadBloom"),null,area);
            var dot=Ink("GridDot");
            if(Config.Snap)
            {
                for(double x=ZoneBox.Grid;x<ZoneBox.MaxX-.75;x+=ZoneBox.Grid)
                    for(double y=ZoneBox.Grid;y<ZoneBox.MaxY-.75;y+=ZoneBox.Grid)
                    {
                        double r=x%10==0 && y%10==0?1.18:.78;
                        dc.DrawEllipse(dot,null,new Point(x*ScaleX,y*ScaleY),r,r);
                    }
            }
            var pen=new Pen(Ink("Tick"),1);
            for(double x=5;x<ZoneBox.MaxX;x+=5)
            {
                double h=x%10==0?8:4;
                dc.DrawLine(pen,new Point(x*ScaleX,H),new Point(x*ScaleX,H-h));
            }
            dc.DrawLine(new Pen(Ink("Tick"),1.4),new Point(W/2,H-42),new Point(W/2,H));
            dc.Pop();
            dc.DrawRoundedRectangle(null,new Pen(Ink("Rim"),1.2),new Rect(.6,.6,W-1.2,H-1.2),20,20);
        }
        return drawing;
    }
    private static Brush WithAlpha(Color c,double a) => new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(a,0,1)*255),c.R,c.G,c.B));
    private void Zone(DrawingContext dc,Binding z,int i,ZoneBox b)
    {
        var r=RectOf(b);
        r.Inflate(-1,-1);
        bool selected=i==Selected || i<0;
        bool flash=Flash==i && i>=0;
        bool pressed=Tracking==i && i>=0;
        var accent=Palette.At(z.Tint,Config.Light);
        var c=flash?Palette.At(2,Config.Light):accent;
        bool assigned=i>=0 && i<Apps.Length && Apps[i]!=null;
        double alpha=z.Opacity/100.0;
        if(!z.Active && !selected && i>=0)alpha*=.33;
        if(i==hover && i>=0)alpha+=.09;
        if(pressed||flash)alpha+=.2;
        double rad=Math.Min(14,Math.Min(r.Width,r.Height)*.28);
        Geometry shape=z.Circle?new EllipseGeometry(r):new RectangleGeometry(r,rad,rad);
        var pen=new Pen(WithAlpha(c,selected||pressed||flash?1:z.Active?.85:.58),selected||flash?2:1.35);
        if(!selected && !z.Active && i>=0)pen.DashStyle=new DashStyle([4,3],0);
        dc.DrawGeometry(WithAlpha(c,alpha),null,shape);
        dc.PushClip(shape);
        if(pressed)
        {
            double h=r.Height*Fraction;
            dc.DrawRectangle(WithAlpha(c,.48),null,new Rect(r.Left,r.Bottom-h,r.Width,h));
        }
        if(selected || z.Active)
        {
            var shine=new LinearGradientBrush(Color.FromArgb(36,255,255,255),Color.FromArgb(0,255,255,255),85);
            dc.DrawRectangle(shine,null,r);
        }
        dc.Pop();
        dc.DrawGeometry(null,pen,shape);
        double phase=flash?(double)GetValue(PulseProperty):1;
        if(phase<1)
        {
            var halo=r;
            halo.Inflate(2+phase*12,2+phase*12);
            var glow=new Pen(WithAlpha(c,.9*(1-phase)),2.5);
            if(z.Circle)dc.DrawEllipse(null,glow,new Point(halo.X+halo.Width/2,halo.Y+halo.Height/2),halo.Width/2,halo.Height/2);
            else dc.DrawRoundedRectangle(null,glow,halo,rad+8,rad+8);
        }
        var center=new Point(r.X+r.Width/2,r.Y+r.Height/2);
        if(assigned)
        {
            var app=Apps[i]!;
            dc.PushOpacity(z.Active?1:.6);
            bool showName=r.Width>114 && r.Height>67;
            double size=Math.Min(34,Math.Min(r.Width,r.Height)*.51);
            double y=center.Y-(showName?10:0);
            if(app.Image!=null)dc.DrawImage(app.Image,new Rect(center.X-size/2,y-size/2,size,size));
            else dc.DrawRoundedRectangle(null,new Pen(Ink("Text"),1.6),new Rect(center.X-8,y-7,16,14),3,3);
            if(showName)
            {
                var name=new FormattedText(app.Name,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                    new Typeface("Segoe UI Semibold"),12,Ink("Text"),VisualTreeHelper.GetDpi(this).PixelsPerDip)
                    {MaxTextWidth=r.Width-24,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis,TextAlignment=TextAlignment.Center};
                dc.DrawText(name,new Point(r.Left+12,y+size/2+3));
            }
            dc.Pop();
        }
        else
        {
            double half=Math.Min(7,Math.Min(r.Width,r.Height)*.16);
            var mark=new Pen(WithAlpha(c,.95),1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            dc.DrawLine(mark,new Point(center.X-half,center.Y),new Point(center.X+half,center.Y));
            dc.DrawLine(mark,new Point(center.X,center.Y-half),new Point(center.X,center.Y+half));
        }
    }
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawDrawing(plate??=Plate());
        var zones=Config.Zones;
        for(int i=0;i<zones.Length;i++)
            Zone(dc,zones[i],i,ghost!=null && moving==i?ghost.Value:zones[i].Box);
        if(ghost!=null && moving<0)Zone(dc,new Binding {Tint=Config.Accent},-1,ghost.Value);
        if(Selected>=0 && Selected<zones.Length && !(moving<0&&ghost!=null))
        {
            var z=zones[Selected]; var r=RectOf(ghost??z.Box);
            var outline=new Pen(WithAlpha(Palette.At(z.Tint,Config.Light),1),1.5);
            if(z.Circle)dc.DrawRectangle(null,new Pen(WithAlpha(Palette.At(z.Tint,Config.Light),.46),1){DashStyle=DashStyles.Dash},r);
            foreach(var a in Anchors)
            {
                var p=Handle(r,a.x,a.y);
                dc.DrawRoundedRectangle(Brushes.White,outline,new Rect(p.X-3.5,p.Y-3.5,7,7),2,2);
            }
        }
        for(int i=0;i<count;i++)
        {
            var p=new Point(Math.Clamp(fingers[i].X*ScaleX,8,W-8),Math.Clamp(fingers[i].Y*ScaleY,8,H-8));
            var color=Palette.At(Config.Accent,Config.Light);
            dc.DrawEllipse(WithAlpha(color,.34),new Pen(WithAlpha(color,.9),1.5),p,15,15);
            dc.DrawEllipse(Brushes.White,new Pen(WithAlpha(color,.8),1),p,5,5);
        }
    }
}
