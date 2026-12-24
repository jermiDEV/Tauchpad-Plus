using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Tauchpad;
public partial class MainWindow
{
    private sealed record Edit(Binding[] Items,int Selected);
    private readonly List<Edit> undo=[], redo=[];
    private string? group;
    private long groupAt;

    private void SetupEditor()
    {
        Pad.Pick=Select;
        Pad.OpenApp=slot=>{Select(slot); Choose(ChooseApp,new RoutedEventArgs());};
        Pad.Commit=CommitArea;
        Pad.Preview=DragReadout;
        Pad.Menu=ShowMenu;
        Pad.Disarm=()=>Drawing(false);
        SnapToggle.IsChecked=prefs.Snap;
        ZoneScroll.ScrollChanged+=(_,_)=>
        {
            ScrollKeys.Visibility=ZoneScroll.ExtentWidth>ZoneScroll.ActualWidth+ScrollKeys.ActualWidth+1 ? Visibility.Visible : Visibility.Collapsed;
            bool left=ZoneScroll.HorizontalOffset>1;
            bool right=ZoneScroll.ScrollableWidth-ZoneScroll.HorizontalOffset>1;
            ZoneScroll.OpacityMask=left || right ? new LinearGradientBrush(new GradientStopCollection {
                new GradientStop(left?Colors.Transparent:Colors.Black,0), new GradientStop(Colors.Black,.035),
                new GradientStop(Colors.Black,.965), new GradientStop(right?Colors.Transparent:Colors.Black,1)},
                new Point(0,.5),new Point(1,.5)):null;
        };
    }

    private Edit Snapshot()=>new(prefs.Zones.Select(z=>z.Copy()).ToArray(),index);
    private void Remember(string? key=null)
    {
        long now=Environment.TickCount64;
        bool groupEdit=key!=null && key==group && now-groupAt<550;
        groupAt=now; group=key; redo.Clear();
        if(!groupEdit)
        {
            if(undo.Count>=80)undo.RemoveAt(0);
            undo.Add(Snapshot());
        }
        HistoryButtons();
    }
    private void HistoryButtons(){UndoButton.IsEnabled=undo.Count>0; RedoButton.IsEnabled=redo.Count>0;}
    internal void History(bool forward)
    {
        Pad.Abort();
        var source=forward?redo:undo;
        if(source.Count==0)return;
        (forward?undo:redo).Add(Snapshot());
        var previous=source[^1]; source.RemoveAt(source.Count-1);
        gesture.Cancel(); prefs.Zones=previous.Items;
        LoadZones(previous.Selected);
        ScheduleSave();
    }
    private void UndoClick(object sender,RoutedEventArgs e)=>History(false);
    private void RedoClick(object sender,RoutedEventArgs e)=>History(true);
    private void LoadZones(int selected)
    {
        Pad.Apps=prefs.Zones.Select(b=>b.Path.Length>0?RunningApp.Describe(b.Path):null).ToArray();
        Select(selected);
    }
    internal void Select(int slot)
    {
        int before=index;
        ready=false; group=null; gesture.Cancel();
        index=Pad.Selected=prefs.Zones.Length==0?-1:Math.Clamp(slot,0,prefs.Zones.Length-1);
        Inspector.Visibility=index<0?Visibility.Collapsed:Visibility.Visible;
        Empty.Visibility=index<0?Visibility.Visible:Visibility.Collapsed;
        if(index>=0)
        {
            CornerName.Text=ZoneName(index);
            var app=Pad.Apps[index];
            AppName.Text=app?.Name??"Выбрать приложение";
            ChooseApp.ToolTip=app?.Hint??"Выбрать из запущенных или указать файл .exe";
            RemoveApp.Visibility=app!=null?Visibility.Visible:Visibility.Collapsed;
            AppIcon.Source=app?.Image;
            Folder.Visibility=AppIcon.Source==null?Visibility.Visible:Visibility.Collapsed;
            HoldMode.IsChecked=!Current.DoubleTap;
            TapMode.IsChecked=Current.DoubleTap;
            RectMode.IsChecked=!Current.Circle;
            CircleMode.IsChecked=Current.Circle;
            SetTimingRange(); Alpha.Value=100-Current.Opacity;
            ShowBox(Current.Box);
        }
        ready=true;
        RefreshEditor();
        if(index!=before && index>=0)Fade(Inspector,.72);
    }
    private void RefreshEditor()
    {
        if(index>=0)
        {
            EnabledToggle.IsChecked=Current.Active;
            EnabledToggle.IsEnabled=Current.Path.Length>0;
            EnabledToggle.ToolTip=EnabledToggle.IsEnabled?"Включить или отключить зону":"Сначала выберите приложение";
            ZoneDot.Fill=Palette.Paint(Palette.At(Current.Tint,prefs.Light));
            MakeSwatches(ZoneColors,Current.Tint,false);
        }
        UpdateLabels(); BuildChips(); HistoryButtons(); DragReadout(null);
    }
    private void UpdateLabels()
    {
        CountText.Text=$"Включено {prefs.Zones.Count(z=>z.Active)} из {prefs.Zones.Length}";
        if(index>=0)
        {
            TimeText.Text=(Current.DoubleTap?Current.TapIntervalMs:Current.HoldMs)+" мс";
            AlphaText.Text=(100-Current.Opacity)+" %";
        }
        Pad.Flash=-1; Pad.InvalidateVisual();
        UpdateFooter(); RefreshLive();
    }
    private void BuildChips()
    {
        ZoneChips.Children.Clear();
        for(int i=0;i<prefs.Zones.Length;i++)
        {
            int captured=i; var z=prefs.Zones[i];
            var app=Pad.Apps[i];
            var name=app?.Name??ZoneName(i);
            var content=new StackPanel{Orientation=Orientation.Horizontal};
            var dot=Palette.Paint(Palette.At(z.Tint,prefs.Light));
            content.Children.Add(new Ellipse{Width=8,Height=8,Fill=z.Active?dot:Brushes.Transparent,Stroke=dot,StrokeThickness=1.5,VerticalAlignment=VerticalAlignment.Center});
            content.Children.Add(new TextBlock{Text=name,FontSize=12.5,VerticalAlignment=VerticalAlignment.Center,
                MaxWidth=124,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(8,0,0,0)});
            var chip=new Button{Content=content,Margin=new Thickness(0,0,7,0),Padding=new Thickness(11,4,11,4),Height=32,
                Background=BrushFor(i==index?"AccentSoft":"Control"),BorderBrush=BrushFor(i==index?"AccentBorder":"Line"),
                Foreground=BrushFor(i==index?"Text":"Muted"),
                ToolTip=ZoneName(i)+" · "+(app?.Name??"Не назначено")+" · "+(z.Active?"Включена":"Отключена")};
            chip.Click+=(_,_)=>{ Select(captured); Pad.Focus(); };
            chip.MouseRightButtonUp+=(_,e)=>{Select(captured);ShowMenu(captured,new Point());e.Handled=true;};
            ZoneChips.Children.Add(chip);
        }
        Dispatcher.InvokeAsync(()=>
        {
            if(index>=0 && index<ZoneChips.Children.Count && ZoneChips.Children[index] is FrameworkElement b)
                b.BringIntoView();
        },System.Windows.Threading.DispatcherPriority.Loaded);
    }
    private void ScrollZones(object sender,MouseWheelEventArgs e)
    {
        ZoneScroll.ScrollToHorizontalOffset(ZoneScroll.HorizontalOffset-e.Delta); e.Handled=true;
    }
    private void LeftScroll(object sender,RoutedEventArgs e)=>ZoneScroll.ScrollToHorizontalOffset(ZoneScroll.HorizontalOffset-220);
    private void RightScroll(object sender,RoutedEventArgs e)=>ZoneScroll.ScrollToHorizontalOffset(ZoneScroll.HorizontalOffset+220);

    private static string Mm(double value)=>value.ToString("0.##",CultureInfo.GetCultureInfo("ru-RU"));
    private void ShowBox(ZoneBox b)
    {
        PosX.Text=Mm(b.X); PosY.Text=Mm(b.Y); SizeW.Text=Mm(b.W); SizeH.Text=Mm(b.H);
    }
    private void DragReadout(ZoneBox? box)
    {
        if(box is {} b)
        {
            Hint.Text=$"X {Mm(b.X)}    Y {Mm(b.Y)}     ·     {Mm(b.W)} × {Mm(b.H)} мм";
            Hint.Foreground=BrushFor("Accent");
            return;
        }
        Hint.Text=Pad.Armed?"Протяните мышью по схеме или щёлкните для вставки. Esc отменяет действие.":
            "Нарисуйте зону мышью или перетащите границу существующей зоны.";
        Hint.Foreground=BrushFor(Pad.Armed?"Accent":"Muted");
    }
    private void Drawing(bool active)
    {
        Pad.Armed=active;
        Pad.Cursor=active?Cursors.Cross:Cursors.Arrow;
        DrawGlyph.Text=active?"\uE711":"\uE710"; DrawLabel.Text=active?"Отмена":"Новая зона";
        DragReadout(null);
    }
    private void Arm(object sender,RoutedEventArgs e){Drawing(!Pad.Armed);Pad.Focus();}
    internal void CommitArea(int slot,ZoneBox box)
    {
        if(slot<0)
        {
            Remember();
            var z=new Binding{Box=box.Fit(false),Tint=prefs.Zones.Length%Palette.Count};
            prefs.Zones=[..prefs.Zones,z];
            Pad.Apps=[..Pad.Apps,null];
            Select(prefs.Zones.Length-1);
        }
        else
        {
            if(slot!=index)Select(slot);
            box=box.Fit(Current.Circle);
            if(Current.Box==box)return;
            Remember();
            Current.Box=box;
            ShowBox(box); gesture.Cancel(); UpdateLabels();
        }
        ScheduleSave();
    }
    private void NumberLost(object sender,KeyboardFocusChangedEventArgs args)
    {
        if(!ready||index<0||sender is not TextBox field)return;
        ApplyNumber(field);
    }
    internal void ApplyNumber(TextBox field)
    {
        var b=Current.Box;
        double old=field==PosX?b.X:field==PosY?b.Y:field==SizeW?b.W:b.H;
        if(field.Text==Mm(old))return;
        if(!double.TryParse(field.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double v) ||
            !double.IsFinite(v)) {ShowBox(b);return;}
        v=Math.Clamp(v,0,ZoneBox.MaxX);
        ZoneBox next;
        if(field==PosX)next=b with {X=v};
        else if(field==PosY)next=b with {Y=v};
        else
        {
            double w=field==SizeW || Current.Circle?v:b.W;
            double h=field==SizeH || Current.Circle?v:b.H;
            next=(b with {W=w,H=h}).Fit(Current.Circle);
            if(b.X+b.W>=ZoneBox.MaxX-.01)next=next with {X=ZoneBox.MaxX-next.W};
            if(b.Y+b.H>=ZoneBox.MaxY-.01)next=next with {Y=ZoneBox.MaxY-next.H};
        }
        CommitArea(index,next); ShowBox(Current.Box);
    }
    private void NumberKey(object sender,KeyEventArgs e)
    {
        if(e.Key is not(Key.Enter or Key.Escape))return;
        if(e.Key==Key.Escape)ShowBox(Current.Box);
        Pad.Focus(); e.Handled=true;
    }
    private void ShapeChanged(object sender,RoutedEventArgs e)
    {
        if(ready && index>=0)Shape(sender==CircleMode);
    }
    internal void Shape(bool circle)
    {
        if(Current.Circle==circle)return;
        Remember();
        Current.Circle=circle;
        if(circle)
        {
            double d=Math.Min(Current.Box.W,Current.Box.H);
            Current.Box=Current.Box.Size(d,d,true);
        }
        Select(index); ScheduleSave();
    }
    internal void RemoveZone()
    {
        if(index<0)return;
        Remember(); gesture.Cancel();
        prefs.Zones=prefs.Zones.Where((_,i)=>i!=index).ToArray();
        Pad.Apps=Pad.Apps.Where((_,i)=>i!=index).ToArray();
        Select(index); ScheduleSave(); Pad.Focus();
    }
    private void DeleteClick(object sender,RoutedEventArgs e)=>RemoveZone();
    private void Duplicate()
    {
        if(index<0)return;
        Remember();
        var copy=Current.Copy();
        copy.Box=copy.Box.Move(copy.Box.X+copy.Box.W+5>ZoneBox.MaxX?-5:5,copy.Box.Y+copy.Box.H+5>ZoneBox.MaxY?-5:5,false);
        copy.Tint=(copy.Tint+1)%Palette.Count;
        prefs.Zones=[..prefs.Zones,copy];
        Pad.Apps=[..Pad.Apps,Pad.Apps[index]];
        Select(prefs.Zones.Length-1); ScheduleSave();
    }
    private void RaiseZone()
    {
        if(index<0 || index==prefs.Zones.Length-1)return;
        Remember();
        var z=Current; var app=Pad.Apps[index];
        prefs.Zones=[..prefs.Zones.Where((_,i)=>i!=index),z];
        Pad.Apps=[..Pad.Apps.Where((_,i)=>i!=index),app];
        Select(prefs.Zones.Length-1); ScheduleSave();
    }
    private void ShowMenu(int slot,Point pt)
    {
        var menu=new ContextMenu{Background=BrushFor("Popup"),Foreground=BrushFor("Text"),BorderBrush=BrushFor("Line"),
            Padding=new Thickness(6),PlacementTarget=Pad,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
        void Item(string text,Action action,string shortcut="",bool enabled=true)
        {
            var item=new MenuItem{Header=text,InputGestureText=shortcut,IsEnabled=enabled,
                Foreground=BrushFor("Text"),Style=(Style)FindResource("ZoneMenuItem")};
            item.Click+=(_,_)=>action(); menu.Items.Add(item);
        }
        if(slot>=0)
        {
            Item("Выбрать приложение",()=>Choose(ChooseApp,new RoutedEventArgs()),"Enter");
            Item(Current.Circle?"Сделать прямоугольником":"Сделать кругом",()=>Shape(!Current.Circle));
            Item(Current.Active?"Отключить":"Включить",()=>{Remember(); Current.Enabled=!Current.Enabled; Changed();},"",Current.Path.Length>0);
            Item("Поверх других зон",RaiseZone,"",slot!=prefs.Zones.Length-1);
            Item("Дублировать",Duplicate,"Ctrl+D");
            Item("Удалить зону",RemoveZone,"Del");
        }
        else
        {
            Item("Новая зона",()=>CommitArea(-1,new ZoneBox(pt.X-9,pt.Y-6,18,12)));
            Item("Отменить",()=>History(false),"Ctrl+Z",undo.Count>0);
        }
        configuring=true;gesture.Cancel();
        menu.Closed+=(_,_)=>{configuring=false;gesture.Cancel();};
        menu.IsOpen=true;
    }
    private void Shortcuts(object sender,KeyEventArgs e)
    {
        if(Picker.Visibility==Visibility.Visible)return;
        if(Settings.Visibility==Visibility.Visible)
        {
            if(e.Key==Key.Escape){HideSettings();e.Handled=true;}
            return;
        }
        if(Keyboard.FocusedElement is TextBox)return;
        if(e.Key==Key.Escape){ Pad.Abort(); e.Handled=true;return; }
        if(Pad.Editing)return;
        bool ctrl=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if(ctrl&&e.Key==Key.Z)History(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        else if(ctrl&&e.Key==Key.Y)History(true);
        else if(ctrl&&e.Key==Key.D)Duplicate();
        else if(e.Key==Key.Delete)RemoveZone();
        else if(e.Key==Key.N)Arm(sender,e);
        else return;
        e.Handled=true;
    }
}
