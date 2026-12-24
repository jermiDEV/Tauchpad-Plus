<p align="center">
  <img src="docs/images/logo.png" width="72" height="72" alt="">
</p>
<h1 align="center">Tauchpad+</h1>
<p align="center">
  <strong>Turn a corner of your touchpad into an app shortcut.</strong><br>
  Hold to open Terminal. Double-tap to bring Mail forward. Leave the middle free for scrolling.
</p>
<p align="center">
  <img src="docs/images/badges.svg" width="374" alt="Windows 11 · .NET 10 · v2.0.0 · MIT">
</p>
<p align="center">
  <a href="https://github.com/jermiDEV/Tauchpad-Plus/releases/download/v2.0.0/TauchpadPlus-2.0.0-win-x64.zip"><img src="docs/images/download.svg" width="242" height="44" alt="Download for Windows x64"></a>
</p>
<p align="center">
  <strong>ASUS ASUF1203 touchpads only</strong> &nbsp;·&nbsp; Russian interface &nbsp;·&nbsp; .NET included
</p>
<p align="center">
  <a href="#quick-start">Quick start</a> &nbsp;·&nbsp;
  <a href="#shortcuts">Shortcuts</a> &nbsp;·&nbsp;
  <a href="https://github.com/jermiDEV/Tauchpad-Plus/releases/tag/v2.0.0">Release notes</a> &nbsp;·&nbsp;
  <a href="https://github.com/jermiDEV/Tauchpad-Plus/issues/new/choose">Report an issue</a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/dark.png">
    <source media="(prefers-color-scheme: light)" srcset="docs/images/light.png">
    <img src="docs/images/dark.png" width="100%" alt="Tauchpad+ editor with four sample zones for Terminal, Mail, Notes and Music. The center stays clear for pointer movement.">
  </picture>
</p>
<p align="center">
  <a href="docs/images/dark.png">Dark theme · Hold</a> &nbsp; / &nbsp;
  <a href="docs/images/light.png">Light theme · Double tap</a>
</p>

## Quick start

1. **Check the touchpad.** Open Device Manager and look for `ASUF1203` in the touchpad's hardware IDs under **Properties → Details**. Tauchpad+ was built for the ASUS TUF Gaming A15 FA506NF. Other configurations can use a different controller.
2. **[Download the Windows x64 ZIP](https://github.com/jermiDEV/Tauchpad-Plus/releases/download/v2.0.0/TauchpadPlus-2.0.0-win-x64.zip)** and extract it to a folder you can write to. The package includes the .NET runtime.
3. **Run `Tauchpad+.exe`.** Look for a green dot beside the device name. You can now try gestures in the editor.

## Your first zone

Try a **600 ms hold in the top-left corner** for Terminal. This leaves the middle of the pad free for everyday pointing and scrolling.

1. **Pick a spot.** Start with one of the four empty corners, or drag across a blank part of the diagram to draw a new zone.
2. **Choose an app.** Double-click the zone. If Terminal is open, select it from the list. You can also choose a running Microsoft Store app or browse to an `.exe`. Assigning the app enables the zone.
3. **Set the gesture.** In the right panel, choose the left option for **Hold** and set the slider to **600 ms**. The right option selects **Double tap**.
4. **Preview it.** Keep the editor focused. Rest one finger inside the zone, wait for the progress bar to fill, then lift. The zone flashes when the gesture matches.
5. **Use it.** Click the large button at the bottom right to send Tauchpad+ to the tray. Repeat the gesture. Tauchpad+ opens Terminal or brings its existing window forward once.

| Gesture | Timing per zone | When the app opens |
| :--- | :--- | :--- |
| **Hold** | Set the minimum hold to 300–1,200 ms. The default is 400 ms. | When you lift your finger after the threshold |
| **Double tap** | Each tap lasts up to 250 ms. Set the maximum gap between taps to 150–600 ms. The default is 300 ms. | When you lift after the second tap in the same zone |

> [!TIP]
> Windows still handles normal touchpad input. A double tap can also double-click whatever is under the pointer. Test over empty space or use **Hold** to avoid that extra click.

## Customize the layout

- **◩ Shape and size.** Drag a zone to move it or pull a handle to resize it. Switch between rectangles and circles. The four fields give X, Y, width and height in millimeters, measured from the top left. For circles, either size field sets the diameter.
- **⊞ Alignment.** Snap to the 2.5 mm grid and the edges, or hold <kbd>Alt</kbd> while dragging for free placement. The minimum size is 5 mm.
- **◫ Overlap.** Press <kbd>N</kbd> to draw over another zone. The topmost enabled zone wins. Right-click a zone to bring it to the front, duplicate it or disable it.
- **◐ Appearance.** Use the sun or moon button to switch themes. Pick one of seven accent colors in settings. Each zone has its own color and transparency.

### Shortcuts

Click the diagram to focus it before using the arrow keys or <kbd>Enter</kbd>.

| Keys | Action |
| :--- | :--- |
| <kbd>N</kbd> | Toggle drawing mode. Click once to place an 18 × 12 mm rectangle. |
| <kbd>Enter</kbd> | Open the app picker for the selected zone |
| <kbd>↑</kbd> <kbd>↓</kbd> <kbd>←</kbd> <kbd>→</kbd> | Move by 1 mm |
| <kbd>Shift</kbd> + arrow | Resize by 1 mm |
| <kbd>Ctrl</kbd> + either arrow shortcut | Use 0.25 mm steps |
| <kbd>Ctrl</kbd> + <kbd>D</kbd> / <kbd>Delete</kbd> | Duplicate / delete the selected zone |
| <kbd>Ctrl</kbd> + <kbd>Z</kbd> / <kbd>Ctrl</kbd> + <kbd>Y</kbd> | Undo / redo a zone edit |
| <kbd>Esc</kbd> | Cancel a drag, drawing operation or numeric edit |

## Tray and settings

Closing the editor sends Tauchpad+ to the system tray. Click the tray icon to reopen it. Right-click to pause launches or quit. To start directly in the tray, run `.\Tauchpad+.exe --tray` from the extracted folder.

Tauchpad+ saves changes to `settings.json` beside the executable. This file can contain local paths to your apps. Keep it private and back it up before upgrading from the old four-corner format. The first save converts it to the new zone format.

**Start with Windows** is optional. It adds a per-user `Tauchpad+` entry under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Turn it off and quit from the tray before moving or deleting the app folder.

## Troubleshooting

<details>
<summary><strong>The zone flashes, but nothing opens</strong></summary>

The active editor previews gestures, including those on disabled zones. Check the app assignment and the zone switch, send the editor to the tray, and make sure launches are unpaused. Allow 800 ms between launches.

</details>

<details>
<summary><strong>The touchpad or gesture is not detected</strong></summary>

Look for the green device indicator in the title bar. Check that the touchpad is enabled in Windows and that its hardware ID includes `ASUF1203`.

Start inside the zone and keep one finger still. A physical click, a second finger, moving more than 2.7 mm, leaving the zone or holding longer than six seconds cancels the gesture. Sliding into a zone from outside also skips activation.

</details>

<details>
<summary><strong>An app is missing or stays behind another window</strong></summary>

Open the app's main window and refresh the picker. Apps hidden in the tray can be missing from the list. For desktop apps you can also select the executable directly.

Tauchpad+ tries to restore a minimized window and give it focus once. Switching to another window can interrupt the request. Windows may also limit focus changes for elevated apps or protected dialogs.

</details>

## Contributing

[Report a bug or suggest a feature](https://github.com/jermiDEV/Tauchpad-Plus/issues/new/choose) · [Request support for another touchpad](https://github.com/jermiDEV/Tauchpad-Plus/issues/new?template=hardware.yml)

See the [contributor guide](CONTRIBUTING.md) to build the app, run the tests or work on touchpad support.

[![Windows build and tests](https://github.com/jermiDEV/Tauchpad-Plus/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/jermiDEV/Tauchpad-Plus/actions/workflows/windows.yml)

## License

[MIT](LICENSE) © 2026 Tauchpad+ contributors.
