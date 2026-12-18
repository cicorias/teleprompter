# Easy Teleprompter

A simple teleprompter for Windows that floats over your other apps while you present in
Teams (or Zoom, Meet, and so on). Paste your script as Markdown, put the window under your
webcam, and read while you look at the camera. **The window is hidden from screen sharing,
screenshots and recordings**, so your audience only sees your slides.

![Easy Teleprompter presenting a script](docs/screenshot.png)

Built with WinUI 3 (Windows App SDK) and .NET. Runs on Windows 10 (2004+) and Windows 11, x64 and ARM64.

## Features

- **Hidden from screen share.** Uses `WDA_EXCLUDEFROMCAPTURE`, so the window stays out of
  Teams screen sharing (even a full-screen share), OBS, Snipping Tool and recordings. You
  can turn this off; the title bar turns orange to warn you that the window is visible.
- **Always on top.** You can resize it and drag it anywhere. It remembers its position.
- **Markdown scripts** with headings, lists, quotes, **bold**, *italic*, `code`, and
  `==highlighted cues==`.
- **Smooth auto-scroll** with a reading guide. Adjust the speed, text size and opacity.
- **Global hotkeys** let you play, pause, change speed and jump without leaving your
  meeting app.
- **Private.** No account, no network access, no data collection ([privacy policy](PRIVACY.md)).

## Install

**Microsoft Store (recommended).** Get
[Easy Teleprompter from the Microsoft Store](https://apps.microsoft.com/detail/9pfrzqn44z1d).
It's signed, installs per user, and updates automatically. You can also install it with
winget:

```powershell
winget install --id 9PFRZQN44Z1D --source msstore
```

**PowerShell one-liner.** Installs the latest release for your PC (x64 or ARM64) to
`%LOCALAPPDATA%\Programs\Teleprompter`, checks its SHA-256, and adds a Start menu shortcut.
No admin rights needed. Run it again to update.

```powershell
irm https://raw.githubusercontent.com/cicorias/teleprompter/main/install.ps1 | iex
```

To uninstall (your script and settings in `%LOCALAPPDATA%\Teleprompter` are kept):

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/cicorias/teleprompter/main/install.ps1))) -Uninstall
```

**Just the binary.** Every release has `Teleprompter-win-x64.zip` and
`Teleprompter-win-arm64.zip` (self-contained, nothing else to install). `curl.exe` and
`tar.exe` ship with Windows 10/11:

```powershell
curl.exe -LO https://github.com/cicorias/teleprompter/releases/latest/download/Teleprompter-win-x64.zip
mkdir Teleprompter; tar -xf Teleprompter-win-x64.zip -C Teleprompter
.\Teleprompter\Teleprompter.exe
```

Checksums are in `SHA256SUMS` on each [release](https://github.com/cicorias/teleprompter/releases).
The binaries are unsigned, so SmartScreen may warn you the first time you run a copy you
downloaded with a browser.

**From source:** see [Build](#build).

## Use

1. Click **Present/Edit** (or press **F5**) to switch to Edit mode, then paste your script.
2. Press **F5** to present, then **Space** to start scrolling. Read the line next to the
   blue marker.
3. Put the window just under your webcam so your eyes stay close to the lens.

Before you rely on it, check in a test call that your shared screen doesn't show the window.

### Keyboard shortcuts

| Action | Window focused | Any app (global) |
|---|---|---|
| Play / pause | Space | Ctrl+Alt+Space |
| Faster / slower | Up / Down | Ctrl+Alt+Up / Down |
| Jump back / forward | PgUp / PgDn | Ctrl+Alt+PgUp / PgDn |
| Back to top | Home | Ctrl+Alt+Home |
| Show / hide the window | | Ctrl+Alt+T |
| Text size | Ctrl + / Ctrl - | |
| Edit / present | F5 (Esc goes to Edit) | |

You can scroll with the mouse wheel while it plays, and auto-scroll continues from there.

### Markdown

| You write | You see |
|---|---|
| `# Heading` … `###### Heading` | Larger, colored heading |
| `- item`, `* item`, `1. item` | Bulleted or numbered list (indent 2 spaces to nest) |
| `> quote` | Indented italic text |
| `**bold**`, `*italic*`, `~~strike~~`, `` `code` `` | Inline styles |
| `==[pause]==` | Highlighted cue in yellow |
| ```` ``` ```` fenced block | Monospace text |
| `---` | Divider |
| `[text](url)` | Just the text (links aren't clickable) |

## Build

Requirements: Windows 10/11, the [.NET 10 SDK](https://dotnet.microsoft.com/download) or newer.
No Visual Studio needed.

```powershell
dotnet run --project Teleprompter -p:Platform=x64      # or ARM64
```

Development builds are unpackaged and self-contained. Settings go to
`%LOCALAPPDATA%\Teleprompter\settings.json`.

| Script | What it does |
|---|---|
| `tools\build-store.ps1` | Builds the Microsoft Store packages (`.msixupload`, x64 + ARM64); `-Wack` runs the App Certification Kit |
| `tools\test-msix.ps1` | Installs the packaged (Store) build locally and launches it; `-Remove` uninstalls it |
| `tools\store-screenshots.ps1` | Regenerates the screenshots in `docs/` |
| `tools\make-icons.ps1` | Regenerates the app logos in `Teleprompter/Assets` |

### Releases

CI ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)) publishes a GitHub release on
every push to `main`, and whenever you run the workflow by hand (**Actions › CI › Run
workflow**). The tag is the manifest version plus the run number, e.g. `v1.0.0.42`.
Manual runs from other branches create a prerelease, so "latest" always tracks `main`.
Each release has both zips, `install.ps1` and `SHA256SUMS`.

Publishing to the Microsoft Store is covered in [docs/microsoft-store.md](docs/microsoft-store.md).

## Project layout

```
Teleprompter/
  MainWindow.xaml(.cs)   window, toolbar, scrolling, hotkeys
  MarkdownRenderer.cs    Markdown -> RichTextBlock
  Settings.cs            load/save settings.json
  Native.cs              Win32 interop (capture exclusion, opacity, hotkeys)
  Package.appxmanifest   MSIX identity for the Store build
tools/                   build, packaging and screenshot scripts
docs/                    Store publishing guide and screenshots
```

## License

[MIT](LICENSE) © 2026 Shawn Cicoria
