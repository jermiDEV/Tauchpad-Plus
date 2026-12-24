# Contributing to Tauchpad+

## Build on Windows

Install the [Windows x64 .NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Run the following commands in PowerShell from the repository root.

```powershell
dotnet publish .\src\Tauchpad.csproj -c Release --self-contained false -p:DebugType=None --configfile .\NuGet.Config -o .\publish
.\publish\Tauchpad+.exe
```

This development build uses the installed .NET Desktop Runtime. Keep the files in `publish` together. If another copy is running, launching the executable opens the existing editor. Quit that copy from the tray first to try your own build.

To make a standalone executable like the one in [Releases](https://github.com/jermiDEV/Tauchpad-Plus/releases), allow the SDK to fetch Microsoft's Windows runtime packs from NuGet.

```powershell
dotnet publish .\src\Tauchpad.csproj -c Release -r win-x64 --self-contained true --source https://api.nuget.org/v3/index.json --configfile .\NuGet.Config -p:DebugType=None -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\artifacts\win-x64
```

## Run the tests

The [test suite](tests/Check.csproj) runs on Windows. The same offline checks run on GitHub Actions and work without the ASUS touchpad.

```powershell
dotnet build .\tests\Check.csproj -c Release --configfile .\NuGet.Config
.\tests\bin\Release\net10.0-windows\Check.exe --offline
```

This checks gestures, zone geometry, profile migration and the editor. Test images and temporary profiles go to `work/`, which Git ignores. Omit `--offline` on a supported laptop to test synthetic HID reports against the connected device's descriptor.

<details>
<summary><strong>Optional integration checks</strong></summary>

Run these separately with `Check.exe`. Some checks open, focus or minimize windows.

| Flag | What it checks |
| :--- | :--- |
| `--offline --launch` | Starts a child copy of the test runner and waits for confirmation. |
| `--offline --list` | Checks the running app list and icon handling. |
| `--offline --telegram` | Tests the picker with an open Microsoft Store version of Telegram Desktop. |
| `--smoke` | Checks touchpad connection, tray startup and reopening the editor. |
| `--foreground` / `--background` | Checks Telegram focus and restore from a visible or hidden test window. |
| `--observe-taps` / `--observe-corner` | Observes real touches in the second zone for up to 75 seconds. |

The focus and touch observation checks read a local profile at `Tauchpad+\settings.json` relative to the repository root. To use them, copy your saved profile there first. The focus checks require an enabled zone assigned to Telegram Desktop from the Microsoft Store. Touch observation leaves a running copy of Tauchpad+ free to respond to gestures.

</details>

## Where to start

| Change | Files |
| --- | --- |
| Identify a device and read its HID reports | [PadInput.cs](src/PadInput.cs) |
| Adjust recognition, timing or profile migration | [Model.cs](src/Model.cs), [Check.cs](tests/Check.cs) |
| Draw or edit zones | [PadView.cs](src/PadView.cs), [ZoneBox.cs](src/ZoneBox.cs), [EditorTests.cs](tests/EditorTests.cs) |
| Pick an app or restore a window | [RunningApp.cs](src/RunningApp.cs), [SystemActions.cs](src/SystemActions.cs) |

For a new touchpad, open a [hardware request](https://github.com/jermiDEV/Tauchpad-Plus/issues/new?template=hardware.yml) first. The reader selects ASUF1203 and the recognizer uses a 102.6 × 52.82 mm surface. Check the report layout, physical dimensions and contact coordinates before adding another controller.

## Submit a change

Keep each pull request focused on one behavior. Describe how to reproduce the original issue, what changes and which checks you ran. For gesture changes, include the gesture, timing and touchpad model. For visual changes, show both themes with sample assignments.

Use sample data in tests and screenshots. Local `settings.json` files can contain account names and executable paths.
