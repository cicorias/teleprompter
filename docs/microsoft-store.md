# Publishing to the Microsoft Store

The app is listed in the Store as **Easy Teleprompter**. It ships as two **MSIX** packages (x64 and ARM64), uploaded together
as `.msixupload` files. They're built unsigned, and the Store signs them during
certification, so you don't need a code-signing certificate.

## How the Store build differs

The same code runs packaged and unpackaged. `-p:StoreBuild=true` switches the project:

| | Dev build (`dotnet run`) | Store build (`tools\build-store.ps1`) |
|---|---|---|
| Packaging | None (plain exe) | MSIX (`Package.appxmanifest`) |
| Windows App SDK runtime | Bundled (self-contained) | Store framework package `Microsoft.WindowsAppRuntime.2`, installed automatically |
| .NET runtime | Bundled | Bundled (the Store has no shared .NET package) |
| Settings | `%LOCALAPPDATA%\Teleprompter\settings.json` | The package's private data folder (Windows redirects `%LOCALAPPDATA%`), removed on uninstall |

## One-time setup in Partner Center

Done. For reference:

1. **Reserved name:** **Easy Teleprompter** (Apps and games › New product › MSIX or PWA app).
2. **Product identity** (Product management › Product identity), copied into
   [`Teleprompter/Package.appxmanifest`](../Teleprompter/Package.appxmanifest):

   | Partner Center | Manifest |
   |---|---|
   | Package/Identity/Name | `<Identity Name="CedarLogicLLC.EasyTeleprompter">` |
   | Package/Identity/Publisher | `<Identity Publisher="CN=25F198AE-D197-4431-99E4-1A2D79724018">` |
   | Package/Properties/PublisherDisplayName | `<PublisherDisplayName>CedarLogic,LLC</PublisherDisplayName>` |

   Also from that page (not needed in the manifest):

   | | |
   |---|---|
   | Package Family Name | `CedarLogicLLC.EasyTeleprompter_1ya59q5zecbjw` |
   | Store ID | `9PFRZQN44Z1D` |
   | Store link (once live) | https://apps.microsoft.com/detail/9PFRZQN44Z1D |
   | winget (once live) | `winget install --id 9PFRZQN44Z1D --source msstore` |

   `DisplayName` (in `<Properties>` and in `<uap:VisualElements>`) is `Easy Teleprompter`,
   matching the reserved name. These values are public (every installed package shows
   them), so they're committed.

The exe, release zips and settings folder keep the shorter `Teleprompter` name; only the
name people see changed.

## Build the packages

```powershell
.\tools\build-store.ps1                   # version from the manifest
.\tools\build-store.ps1 -Version 1.0.1    # bump it first (then commit the manifest)
```

Output: `artifacts\AppPackages\Teleprompter_<version>_x64.msixupload` and `…_arm64.msixupload`.

- Every submission needs a **higher** version than the last. The 4th part must be `0`.
- CI also builds both packages on every push. Download the **store-msixupload** artifact
  from the workflow run.

### Test it locally first

With Windows **Developer Mode** on (Settings › System › For developers):

```powershell
.\tools\test-msix.ps1           # build the x64 Store layout, install it, launch it
.\tools\test-msix.ps1 -Remove   # uninstall it (also deletes its private data)
```

### Run the App Certification Kit

The Store runs the same checks during certification, so running them first saves a round
trip. The kit needs admin rights. It elevates with Windows `sudo` (one UAC prompt), or
with a normal elevation prompt if `sudo` isn't turned on:

```powershell
.\tools\build-store.ps1 -Wack
```

Leave the machine alone while it runs: the kit installs, launches and removes the package.
Reports are kept in `artifacts\wack\`.

## Submission

| Section | What to enter |
|---|---|
| **Packages** | Upload both `.msixupload` files. Device family: *Windows 10/11 Desktop*. |
| **Pricing and availability** | Free (or your choice). All markets. |
| **Properties** | Category: *Productivity*. Privacy policy URL: `https://github.com/cicorias/teleprompter/blob/main/PRIVACY.md`. Support: `https://github.com/cicorias/teleprompter/issues`. |
| **Age ratings** | Complete the questionnaire (no user content, no purchases, no data collection, no online interaction). |
| **Store listing** | See below. |
| **Submission options › restricted capabilities** | Paste the [`runFullTrust` justification](#runfulltrust-justification). |
| **Submission options › notes for certification** | Paste the [notes for testers](#notes-for-certification). |

### Store listing

**Description**

> Present with confidence in Teams, Zoom and other meeting apps without anyone seeing your
> notes.
>
> Easy Teleprompter is a lightweight window that floats above your other apps. Put it right
> under your webcam so your eyes stay on the lens. It's hidden from screen sharing,
> screenshots and recordings, so your audience sees your slides and never your script.
>
> Paste your script as Markdown. Headings, lists, bold, italic and quotes all display, and
> cues like [pause] or [next slide] stand out in yellow. Press Space to start a smooth
> auto-scroll, change the speed and text size as you go, and use global hotkeys to play,
> pause and jump without leaving your meeting app.
>
> No account, no internet connection, and no data collection.

**Features** (one per line)

- Hidden from screen share, screenshots and recordings
- Always-on-top window you can place under your webcam
- Paste scripts as Markdown: headings, lists, bold, italic, quotes
- Highlighted cues for pauses and slide changes
- Smooth auto-scroll with adjustable speed and text size
- Global hotkeys work while your meeting app has focus
- Adjustable opacity; remembers your script and window position
- Works offline, no account, no data collection

**Search terms**: teleprompter, prompter, autocue, speaker notes, presentation, script, teams

**Screenshots** (desktop minimum 1366 × 768): upload the 1920 × 1080 captures in
[`docs/store/`](store/). They're real captures of the app window on a plain background.
Regenerate them after UI changes with `.\tools\store-screenshots.ps1` (quit the app
first; it uses a throwaway settings folder, so your script isn't touched). The script turns
**Hidden from share** off, because with it on the window captures as solid black.

| | | |
|---|---|---|
| ![Presenting](store/1-presenting.png) | ![Cues](store/2-cues.png) | ![Editing](store/3-edit.png) |
| Presenting | Highlighted cues | Editing Markdown |

**Logos**: `docs/store/StoreLogo-300x300.png` (1:1 box art) and `StoreLogo-1080x1080.png`.
The current logos are generated placeholders (`tools\make-icons.ps1`). Replace them with
designed artwork any time, keeping the same file names and sizes.

## runFullTrust justification

Partner Center asks for this on the **Submission options** page once the uploaded package
declares the capability. Paste:

```text
Easy Teleprompter is a desktop (Win32 / WinUI 3) app built with the Windows App SDK; packaged desktop apps require runFullTrust to run. It shows a scrolling script in an always-on-top window for presenters, and uses Win32 APIs to:
- exclude its window from screen capture (SetWindowDisplayAffinity with WDA_EXCLUDEFROMCAPTURE), so the presenter's notes aren't shown in a meeting screen share;
- set the window's opacity (layered window);
- register system-wide hotkeys (RegisterHotKey: Ctrl+Alt+Space, Ctrl+Alt+Up/Down, Ctrl+Alt+PgUp/PgDn, Ctrl+Alt+Home, Ctrl+Alt+T) so the presenter can control scrolling while the meeting app has focus.
It makes no network connections, collects no data, does not run elevated, and only reads and writes its own settings file in the user's local app data folder.
```

## Notes for certification

```text
Easy Teleprompter is a teleprompter overlay for presenters. By default it excludes its own window from screen capture (SetWindowDisplayAffinity with WDA_EXCLUDEFROMCAPTURE), which is the app's purpose: the presenter's script stays hidden from meeting screen shares. Screenshots of the app will therefore come out black unless you turn off the "Hidden from share" toggle in the toolbar.

To test: launch the app, press F5 to switch between Edit and Present mode, paste any text in Edit mode, switch to Present, then press Space to start scrolling. Global hotkeys (Ctrl+Alt+Space, Ctrl+Alt+Up/Down, Ctrl+Alt+PgUp/PgDn, Ctrl+Alt+Home, Ctrl+Alt+T) control it while another app has focus.

No account, network access or test credentials are needed.
```

## About `runFullTrust`

Every desktop (Win32) app in the Store declares the `runFullTrust` restricted capability.
It means "this is a normal desktop app" rather than a sandboxed UWP app, and it's what lets
Easy Teleprompter exclude its window from capture and register global hotkeys. Partner Center
asks you to justify any restricted capability, and submissions that use one get a manual
review, which can add a day or two to certification. That's the normal situation for any
packaged desktop app, and the justification above covers it.

## Certification kit results

The last local run of the App Certification Kit (`.\tools\build-store.ps1 -Wack`, 1.0.0.0,
x64) **passed** overall. One **optional** test reported issues, which don't block
certification:

- *Blocked executables*: .NET runtime and Windows App SDK files (`coreclr.dll`,
  `System.Diagnostics.Process.dll`, `WinRT.Runtime.dll` and others) reference
  `CreateProcessW` / `ShellExecuteW` or contain strings like `cmd`, `reg` and `bash`.
  `Teleprompter.exe` references `ShellExecuteW` because the standard .NET app host can open
  the ".NET is missing" download page. The app never starts a process or a shell.

## Updates

1. Make changes and test with `dotnet run` and `.\tools\test-msix.ps1`.
2. Run `.\tools\build-store.ps1 -Version x.y.z` and commit the manifest.
3. In Partner Center: **Update** the submission › Packages › replace both packages ›
   update the release notes › **Submit**.

## Checklist for the first submission

- [x] Reserve the name (Easy Teleprompter); set `Identity Name` and `DisplayName` in `Package.appxmanifest`
- [ ] `.\tools\build-store.ps1 -Wack` passes
- [ ] Packages: both `.msixupload` files
- [ ] Properties: Productivity, privacy policy URL, support URL
- [ ] Age ratings questionnaire
- [ ] Store listing: description, features, search terms, 3 screenshots, logos
- [ ] Submission options: `runFullTrust` justification and notes for certification
- [ ] Submit
