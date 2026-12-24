using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;

namespace Tauchpad;

internal sealed record RunningApp(string Target, string Name, ImageSource? Image)
{
    internal const string Prefix = "app:";
    public bool Packaged => IsPackage(Target);
    public string Detail => Packaged ? "Приложение Windows" : Path.GetFileName(Target);
    public string Hint => Packaged ? Name + " · Приложение Windows" : Target;
    public static bool IsPackage(string? target) => target != null &&
        Regex.IsMatch(target, @"\Aapp:[a-zA-Z0-9.-]+_[a-zA-Z0-9]+![a-zA-Z0-9.-]+\z", RegexOptions.CultureInvariant);
    public static bool IsTarget(string target) => IsPackage(target) ||
        (Path.IsPathFullyQualified(target) && Path.GetExtension(target).Equals(".exe", StringComparison.OrdinalIgnoreCase));
    public static string ShellName(string target) => IsPackage(target) ?
        @"shell:AppsFolder\" + target[Prefix.Length..] : throw new ArgumentException("Неверный идентификатор приложения.");

    private delegate bool WindowVisitor(nint window, nint state);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor visitor, nint state);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint command);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint window, int index);
    [DllImport("user32.dll")] private static extern int GetWindowTextLengthW(nint window);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window,int attr, out int value,int size);
    [DllImport("kernel32.dll")] private static extern nint OpenProcess(uint rights, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern int GetApplicationUserModelId(nint handle, ref uint n, StringBuilder value);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern bool QueryFullProcessImageNameW(nint handle,uint flags,StringBuilder name,ref uint n);

    private static (string? Target,string? Path) Identify(uint pid)
    {
        nint handle = OpenProcess(0x1000, false, pid);
        if (handle == 0) return default;
        try
        {
            var name = new StringBuilder(512);
            uint size = 512;
            string? id = GetApplicationUserModelId(handle, ref size, name)==0 ? Prefix + name : null;
            var exe = new StringBuilder(32768);
            size = 32768;
            string? path = QueryFullProcessImageNameW(handle, 0, exe, ref size) ? exe.ToString() : null;
            if (IsPackage(id)) return (id,path);
            if (path == null || !IsTarget(path) || path.Contains(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase)) return default;
            return (path,path);
        }
        finally { CloseHandle(handle); }
    }

    private static bool Eligible(nint hwnd)
    {
        if (!IsWindowVisible(hwnd)) return false;
        int style = GetWindowLongW(hwnd,-20);
        if ((style & 0x40000)==0 && ((style & 0x80)!=0 || GetWindow(hwnd,4)!=0)) return false;
        if (DwmGetWindowAttribute(hwnd,14,out int cloaked,4)==0 && cloaked!=0) return false;
        return GetWindowTextLengthW(hwnd)>0;
    }

    private static IEnumerable<nint> Windows()
    {
        var windows = new List<nint>();
        EnumWindows((hwnd,_) => { windows.Add(hwnd); return true; },0);
        return windows;
    }
    public static RunningApp[] List()
    {
        var apps = new Dictionary<string,RunningApp>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<uint>();
        foreach (var hwnd in Windows())
        {
            GetWindowThreadProcessId(hwnd,out uint pid);
            if (pid==Environment.ProcessId || visited.Contains(pid) || !Eligible(hwnd)) continue;
            visited.Add(pid);
            var (target,path) = Identify(pid);
            if (target==null || apps.ContainsKey(target)) continue;
            if (path != null && (Path.GetFileName(path).Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(path).Equals("Tauchpad+.exe",StringComparison.OrdinalIgnoreCase))) continue;
            apps[target] = Describe(target);
        }
        return apps.Values.OrderBy(x => x.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
    public static nint FindWindow(string target)
    {
        foreach (var hwnd in Windows())
        {
            GetWindowThreadProcessId(hwnd,out uint pid);
            if (pid==Environment.ProcessId || !Eligible(hwnd)) continue;
            var app = Identify(pid);
            if (string.Equals(app.Target,target,StringComparison.OrdinalIgnoreCase) ||
                string.Equals(app.Path,target,StringComparison.OrdinalIgnoreCase)) return hwnd;
        }
        return 0;
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(nint ctx, in Guid bhid, in Guid iid, out nint result);
        void GetParent(out IShellItem parent);
        void GetDisplayName(uint flags,[MarshalAs(UnmanagedType.LPWStr)] out string name);
    }
    [StructLayout(LayoutKind.Sequential)] private struct SizePx { public int Width, Height; }
    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        void GetImage(SizePx size, uint flags, out nint bitmap);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,PreserveSig=false)]
    private static extern void SHCreateItemFromParsingName(string path,nint bind,in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint handle);

    public static RunningApp Describe(string target)
    {
        string name = IsPackage(target) ? target[Prefix.Length..].Split('_')[0].Split('.')[^1] : Path.GetFileNameWithoutExtension(target);
        BitmapSource? image = null;
        IShellItem? item = null;
        try
        {
            if (IsPackage(target))
            {
                SHCreateItemFromParsingName(ShellName(target),0,typeof(IShellItem).GUID,out item);
                item.GetDisplayName(0,out string label);
                if (!string.IsNullOrWhiteSpace(label)) name = label;
                ((IShellItemImageFactory)item).GetImage(new SizePx{Width=48, Height=48},4,out nint bitmap);
                try { image = Imaging.CreateBitmapSourceFromHBitmap(bitmap,0,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions()); }
                finally { DeleteObject(bitmap); }
            }
            else
            {
                using var icon = System.Drawing.Icon.ExtractAssociatedIcon(target);
                if (icon != null) image=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            }
        }
        catch (Exception) { }
        finally { if (item != null) Marshal.ReleaseComObject(item); }
        image?.Freeze();
        return new(target,name,image);
    }
}
