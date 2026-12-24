using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Tauchpad;
internal static class Palette
{
    internal const int Count=7;
    internal static readonly string[] Names=["Лаванда","Небо","Мята","Мандарин","Роза","Янтарь","Бирюза"];
    private static readonly string[] Dark=["#B1A2FF","#70BCFF","#59DDB0","#FF965E","#FF82AE","#FCD275","#65DCEB"];
    private static readonly string[] Light=["#6750D5","#146EC6","#057658","#B04812","#C72965","#986305","#007680"];
    private static readonly Color[][] Swatches=[Array.ConvertAll(Dark,Parse),Array.ConvertAll(Light,Parse)];
    internal static Color Parse(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
    internal static Color At(int i,bool light)=>Swatches[light?1:0][i];
    internal static Brush Paint(Color c)=>new SolidColorBrush(c);
    internal static Color Tint(Color c,byte opacity)=>Color.FromArgb(opacity,c.R,c.G,c.B);
}
public partial class MainWindow
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window,int attr,ref int value,int size);
    private void NativeFrame()
    {
        if(testing || !OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))return;
        var hwnd=new WindowInteropHelper(this).Handle;
        if(hwnd==0)return;
        int dark=prefs.Light?0:1,rounded=2;
        DwmSetWindowAttribute(hwnd,20,ref dark,4);
        DwmSetWindowAttribute(hwnd,33,ref rounded,4);
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22621))
        {
            int acrylic=3;
            if(DwmSetWindowAttribute(hwnd,38,ref acrylic,4)==0)
            {
                HwndSource.FromHwnd(hwnd).CompositionTarget.BackgroundColor=Colors.Transparent;
                Background=Brushes.Transparent;
            }
        }
    }
    private static RadialGradientBrush Glow(Color c,byte a,double x,double y,double rx,double ry)=>
        new(Palette.Tint(c,a),Palette.Tint(c,0)){Center=new Point(x,y),GradientOrigin=new Point(x,y),RadiusX=rx,RadiusY=ry};
    private Brush BrushFor(string key)=>(Brush)FindResource(key);
    internal void SetTheme()
    {
        bool light=prefs.Light;
        Color accent=Palette.At(prefs.Accent,light);
        Color partner=Palette.At((prefs.Accent+2)%Palette.Count,light);
        void Set(string key, string night,string day)=>Resources[key]=Palette.Paint(Palette.Parse(light?day:night));
        Set("Text","#F5F5FD","#181D32");
        Set("Muted","#A9B0C7","#555F79");
        Set("Subtle","#929AB4","#606B88");
        Set("Back","#EB0E101B","#EDF4F5FC");
        Set("Strip","#65121420","#70FFFFFF");
        Set("Glass","#B81D2132","#CAFFFFFF");
        Set("Popup","#FC202335","#FEFAFBFF");
        Set("Input","#8F101522","#CDEDF0F8");
        Set("Control","#14FFFFFF","#0C2A345E");
        Set("Line","#20FFFFFF","#21263759");
        Set("Rim","#506E749D","#507A85A9");
        Set("Tick","#657988B0","#687289AB");
        Set("GridDot","#647E8BB1","#86677CA6");
        Set("Track","#394159","#CFD4E5");
        Set("AccentInk","#111224","#FFFFFF");
        Set("Hover","#20FFFFFF","#132C315A");
        Set("Success","#61E8B9","#137659");
        Resources["Accent"]=Palette.Paint(accent);
        Resources["AccentSoft"]=Palette.Paint(Palette.Tint(accent,light?(byte)32:(byte)48));
        Resources["AccentBorder"]=Palette.Paint(Palette.Tint(accent,115));
        Resources["Aurora"]=Glow(accent,light?(byte)35:(byte)39,.04,.05,.66,.85);
        Resources["Dawn"]=Glow(partner,light?(byte)27:(byte)22,.79,.91,.75,.70);
        Resources["PadBase"]=new LinearGradientBrush(Palette.Parse(light?"#F5F8FF":"#22273A"),Palette.Parse(light?"#E2E9F7":"#131829"),75);
        Resources["PadSheen"]=Glow(accent,light?(byte)35:(byte)37,.82,.02,.78,1.02);
        Resources["PadBloom"]=Glow(partner,light?(byte)32:(byte)26,.01,.95,.67,1);
        NativeFrame();
        Pad.ResetPlate();
        MakeSwatches(AccentColors,prefs.Accent,true);
        ThemeButton.Content=light?"\uE708":"\uE706";
        ThemeButton.ToolTip=light?"Переключить на тёмную тему":"Переключить на светлую тему";
        LightMode.IsChecked=light; DarkMode.IsChecked=!light;
    }
    private void MakeSwatches(StackPanel parent,int chosen,bool accent)
    {
        parent.Children.Clear();
        for(int i=0;i<Palette.Count;i++)
        {
            int tint=i;
            var dot=new Ellipse{Width=19,Height=19,Fill=Palette.Paint(Palette.At(i,prefs.Light))};
            var ring=new Border{Width=29,Height=29,CornerRadius=new CornerRadius(15),Child=dot,
                BorderThickness=new Thickness(1.6),BorderBrush=i==chosen?BrushFor("Text"):Brushes.Transparent};
            var b=new Button{Content=ring,Padding=new Thickness(0),Width=33,Height=32,ToolTip=Palette.Names[i],
                Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,Margin=new Thickness(0,0,i==Palette.Count-1?0:11,0)};
            System.Windows.Automation.AutomationProperties.SetName(b,Palette.Names[i]);
            b.Click+=(_,_)=>{
                if(accent)
                {
                    if(prefs.Accent==tint)return;
                    prefs.Accent=tint; SetTheme(); RefreshEditor(); ScheduleSave();
                }
                else if(index>=0 && Current.Tint!=tint){Remember(); Current.Tint=tint; Changed();}
            };
            parent.Children.Add(b);
        }
    }
    private void ToggleTheme(object sender,RoutedEventArgs e)=>SetLight(!prefs.Light);
    private void PickTheme(object sender,RoutedEventArgs e)=>SetLight(sender==LightMode);
    private void SetLight(bool light)
    {
        if(light==prefs.Light)return;
        prefs.Light=light; SetTheme(); RefreshEditor(); ScheduleSave();
    }
    private void ToggleSnap(object sender,RoutedEventArgs e)
    {
        prefs.Snap=SnapToggle.IsChecked==true;
        Pad.ResetPlate(); ScheduleSave();
    }
    private static void Fade(UIElement element,double from=.45)
    {
        if(SystemParameters.ClientAreaAnimation)
            element.BeginAnimation(OpacityProperty,new DoubleAnimation(from,1,TimeSpan.FromMilliseconds(165)){FillBehavior=FillBehavior.Stop});
    }
    private void Dim(bool modal)
    {
        Workspace.IsEnabled=!modal;
        Workspace.Effect=modal && RenderCapability.Tier>0 ? new BlurEffect{Radius=10}:null;
        gesture.Cancel();
    }
    private void OpenSettings(object sender,RoutedEventArgs e)
    {
        Pad.Abort(); Settings.Visibility=Visibility.Visible; Dim(true); Fade(Settings);
        (prefs.Light?LightMode:DarkMode).Focus();
    }
    private void HideSettings(){Settings.Visibility=Visibility.Collapsed; Dim(false); SettingsButton.Focus();}
    private void CloseSettings(object sender,RoutedEventArgs e)=>HideSettings();
    private void OutsideSettings(object sender,MouseButtonEventArgs e){e.Handled=true;HideSettings();}
}
