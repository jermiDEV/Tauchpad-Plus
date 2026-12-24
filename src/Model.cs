using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tauchpad;

internal sealed class Binding
{
    public string Path { get; set; } = "";
    public bool Enabled { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? Millimeters { get; set; }
    public ZoneBox Box { get; set; }
    public bool Circle { get; set; }
    public int Tint { get; set; }
    public int Opacity { get; set; } = 32;
    public bool DoubleTap { get; set; }
    public int TapIntervalMs { get; set; } = 300;
    public int HoldMs { get; set; } = 400;
    public bool Active => Enabled && !string.IsNullOrEmpty(Path);
    public Binding Copy() => (Binding)MemberwiseClone();
}

internal sealed class Preferences
{
    public Binding[] Zones { get; set; } = Enumerable.Range(0,4)
        .Select(i=>new Binding { Box=ZoneBox.Corner(i,13), Tint=i }).ToArray();
    public bool Paused { get; set; }
    public bool Snap { get; set; } = true;
    public bool Light { get; set; }
    public int Accent { get; set; }
    public static Preferences Load(string file)
    {
        if (!File.Exists(file)) return new();
        string json=File.ReadAllText(file);
        using var doc=JsonDocument.Parse(json);
        var p=JsonSerializer.Deserialize<Preferences>(json) ?? throw new InvalidDataException();
        if (!doc.RootElement.TryGetProperty(nameof(Zones),out _))
        {
            if (!doc.RootElement.TryGetProperty("Corners",out var legacy) || legacy.GetArrayLength()!=4)
                throw new InvalidDataException();
            p.Zones=legacy.Deserialize<Binding[]>()!;
            for(int i=0;i<4;i++)
            {
                var old=p.Zones[i] ?? throw new InvalidDataException();
                old.Box=ZoneBox.Corner(i,Math.Clamp(old.Millimeters??13,9,20));
                old.Millimeters=null;
                old.Tint=i;
            }
        }
        if(p.Zones==null) throw new InvalidDataException();
        p.Accent=Math.Clamp(p.Accent,0,Palette.Count-1);
        foreach (var b in p.Zones)
        {
            if (b == null || b.Path == null || (b.Path.Length != 0 && !RunningApp.IsTarget(b.Path)))
                throw new InvalidDataException();
            b.Box=b.Box.Fit(b.Circle);
            b.Tint=Math.Clamp(b.Tint,0,Palette.Count-1);
            b.Opacity=Math.Clamp(b.Opacity,0,100);
            b.TapIntervalMs = Math.Clamp(b.TapIntervalMs, 150, 600);
            b.HoldMs = Math.Clamp(b.HoldMs, 300, 1200);
        }
        return p;
    }
    public void Save(string file)
    {
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions {
            WriteIndented = true, IgnoreReadOnlyProperties = true }));
        File.Move(file + ".tmp", file, true);
    }
}

internal readonly record struct Finger(uint Id, double X, double Y, bool Down = true, bool Confident = true);
internal readonly record struct Surface(double Width, double Height)
{
    public static readonly Surface Asus = new(102.6, 52.82);
    public int Hit(Finger p, Binding[] zones, bool preview=true)
    {
        for(int i=zones.Length-1;i>=0;i--)
        {
            var z=zones[i];
            if((preview || z.Active) && z.Box.Contains(p.X,p.Y,z.Circle))return i;
        }
        return -1;
    }
}

internal sealed class Gesture(Preferences settings, Surface surface)
{
    public const double SlopMm = 2.7;
    public const int MaxTapMs = 250;
    private Finger origin;
    private bool tracking, previewAtStart, tapMode, secondTap;
    private long started, last;
    private int firstZone = -1;
    private long firstLift;
    public int Candidate { get; private set; } = -1;
    public bool Tracking => tracking;
    public bool Tapping => Candidate >= 0 && tapMode;
    public bool SecondTap => secondTap && Tapping;
    public int WaitingAt(long now) => firstZone >= 0 && firstZone < settings.Zones.Length && now >= firstLift &&
        now - firstLift <= settings.Zones[firstZone].TapIntervalMs ? firstZone : -1;
    public double Progress(long now)
    {
        if (Candidate < 0) return WaitingAt(now) >= 0 ? 0.5 : 0;
        if (tapMode) return secondTap ? 0.75 : 0.25;
        return Math.Clamp((now - started) / (double)settings.Zones[Candidate].HoldMs, 0, 1);
    }
    public void Cancel()
    {
        Candidate = firstZone = -1;
        secondTap = false;
    }
    public void Reset() { tracking = false; Cancel(); }

    public int Update(ReadOnlySpan<Finger> contacts, bool button, long now, bool preview, bool leftDown = false)
    {
        if (contacts.Length == 0) { Reset(); return -1; }
        bool down = false;
        foreach (var item in contacts) down |= item.Down;
        var p = contacts[0];
        bool newContact = !tracking && down;
        if (newContact)
        {
            tracking = true;
            origin = p;
            started = last = now;
            Candidate = surface.Hit(p, settings.Zones, preview);
            tapMode = Candidate >= 0 && settings.Zones[Candidate].DoubleTap;
            secondTap = tapMode && WaitingAt(now) == Candidate && preview == previewAtStart;
            firstZone = -1;
            previewAtStart = preview;
        }
        if (!tracking) return -1;
        bool mouseDrag = leftDown && (!tapMode || (newContact && !secondTap));
        if (contacts.Length != 1 || button || mouseDrag || (p.Down && !p.Confident) || p.Id != origin.Id ||
            preview != previewAtStart || now < last || now - started > (tapMode ? MaxTapMs : 6000) ||
            Math.Pow(p.X - origin.X, 2) + Math.Pow(p.Y - origin.Y, 2) > SlopMm * SlopMm ||
            Candidate != surface.Hit(p, settings.Zones, preview))
            Cancel();
        last = now;
        if (down) return -1;
        int result = Candidate;
        bool pair = secondTap;
        Reset();
        if (result < 0) return -1;
        var zone = settings.Zones[result];
        if (zone.DoubleTap != tapMode || (!preview && (settings.Paused || !zone.Active))) return -1;
        if (!tapMode) return now - started >= zone.HoldMs ? result : -1;
        if (pair) return result;
        firstZone = result;
        firstLift = now;
        return -1;
    }
}
