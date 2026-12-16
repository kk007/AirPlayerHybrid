# Development guide

How to build, change, test and release AirPlay Server. Commands are for PowerShell, run from the repository folder.

## 1. Set up your PC

Install:

1. Visual Studio 2026 with the **Desktop development with C++** workload (v145 toolset) and a Windows 10 or 11 SDK
2. The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
3. [Bonjour for Windows](https://support.apple.com/kb/DL999)
4. The [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/), which Windows 11 includes

Then get the code:

```powershell
git clone https://github.com/kk007/AirPlayerHybrid.git
```

SDL2, FFmpeg and the other native libraries are already in `external/`.

## 2. Build

In Visual Studio:

1. Open `AirPlay.sln` and choose **Debug** and **x64**.
2. Right-click `AirPlayServer` and choose **Set as Startup Project**.
3. Press `Ctrl+B` to build or `F5` to run.

On the command line, use a Developer PowerShell for Visual Studio:

```powershell
msbuild AirPlay.sln -restore -p:Configuration=Debug -p:Platform=x64
```

The app is written to `x64\Debug\AirPlayServer.exe`. With Visual Studio 2022, add `-p:PlatformToolset=v143`.

Close a running AirPlay Server before you build, because it locks its files. The app must also be closed before another copy or the original app can run: they all use ports 5001 and 7001.

A build reads `wwwroot` from the source folder, so a build folder cannot be copied to another PC. See [Package](#6-package) for that.

## 3. Find your way around

| Folder | Contents |
|---|---|
| `AirPlayServer/Components/` | Blazor pages: `Home`, `SessionPanel`, `NowPlaying`, `SettingsPage`, `DiagnosticsPage`, `UpdateNotice` |
| `AirPlayServer/Services/` | State and logic behind the pages |
| `AirPlayServer/wwwroot/` | Styles and the script that forwards shortcut keys |
| `AirPlayServer/` | WPF window, video host, PIN prompt, settings file, updater, native calls |
| `AirPlayCore/` | C++ receiver, video rendering and sound |
| `airplay2dll/`, `AirPlayServerLib/`, `dnssd/` | AirPlay protocol, decoding and discovery |
| `installer/` | Inno Setup script |
| `tests/` | Unit, updater and native tests |

How a change on the device reaches the screen:

```text
Device → AirPlayServerLib → airplay2dll → AirPlayCore → NativeCallbacks
       → UI thread → ReceiverService → page renders again
```

The main services:

| Service | Job |
|---|---|
| `ReceiverService` | Session, receiver status, volume, track and cover art |
| `WindowController` | Fullscreen, picture in picture, fitting the window to the video |
| `TroubleshootingService` | Bonjour and firewall checks and fixes |
| `CaptureProtection` | Hiding the window from screen capture |
| `Navigation` | Which page is open |
| `SettingsEditor`, `SettingsSaver` | Checking settings and saving them a second after a change |
| `UpdateService` | Finding and installing updates |

[CLAUDE.md](../CLAUDE.md) has the details on threads, locks and shutdown order.

## 4. Make a change

### Rules

- Use services and pages on the UI thread only. Run slow work with `Task.Run`.
- Never block in a native callback.
- Nothing can be drawn over the video. Put new controls in the panel beside it.
- `ApConfig`, `ApStats` and `ApCallbacks` in `AirPlayCore.h` and `Native.cs` must match field for field.
- Use the color variables in `app.css`, so that light and dark mode both work.
- Warnings are errors in the app project.
- Delete code that a change replaces.
- Do not move `Microsoft.AspNetCore.Components.WebView.Wpf` to 10.x. It flickers while resizing.

### Example: add a setting

1. Add the field to `Settings.cs`, with its default, and read it in `Load` and write it in `Store`.
2. Add a `ToggleSwitch` to `SettingsPage.razor` that calls `Editor.Change(s => s.MySetting = on)`.
3. Use the setting where it matters.
4. Add a unit test for the behavior.
5. Describe it in the [user manual](user-manual.md).

### Inspect the page

The app turns off the browser shortcuts. To open the developer tools, start it with a debugging port:

```powershell
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--remote-debugging-port=9333'; .\x64\Debug\AirPlayServer.exe
```

Then open `edge://inspect` in Microsoft Edge and add `localhost:9333` under **Configure**. Close that PowerShell window afterwards, so later starts do not open the port.

### Collect a log

```powershell
.\x64\Debug\AirPlayServer.exe --debug
```

Logs are written to `%LOCALAPPDATA%\AirPlayServer\logs`.

### Command-line options

| Option | Effect |
|---|---|
| `--tray` | Start in the notification area. Used when the app starts at sign-in |
| `--minimized` | Start minimized |
| `--maximized` | Start maximized |
| `--debug` | Write a log |

The updater also uses `--apply-update`, `--after-update` and `--update-failed`. Do not use them yourself.

## 5. Test

Run the unit tests after every change:

```powershell
dotnet test tests/AirPlayServerTests/AirPlayServerTests.csproj -p:Platform=x64
```

They use fakes instead of the receiver, Windows and GitHub, so they need no device.

Before a release, build Release and run the rest:

```powershell
msbuild AirPlay.sln -restore -p:Configuration=Release -p:Platform=x64
```

```powershell
dotnet run --project tests/UpdateTests/UpdateTests.csproj -c Release -- x64/Release
```

```powershell
.\x64\Release\AirPlayLibSmokeTests.exe
```

```powershell
.\.github\scripts\Test-MirrorSimAdapter.ps1 -RuntimeDir AirPlayServer/bin/x64
```

Close AirPlay Server before the last one, because it needs the same ports.

Then try the app with a real device. [What is left](project-plan.md#what-is-left) in the project plan is a good checklist.

## 6. Package

GitHub packages the app on every push to `master` and every pull request. To get the files, open the run on the [Actions page](https://github.com/kk007/AirPlayerHybrid/actions) and download **AirPlayServer-Release** at the bottom. GitHub keeps it for 7 days.

To make a copy on your own PC that runs from any folder, build Release first, then:

```powershell
msbuild AirPlayServer/AirPlayServer.csproj -t:Publish -p:NoBuild=true -p:Configuration=Release -p:Platform=x64 -p:DebugType=none "-p:PublishDir=$PWD/out/"
```

```powershell
'AirPlayCore.dll','airplay2dll.dll','dnssd.dll','SDL2.dll','avcodec-62.dll','avutil-60.dll','swscale-9.dll','msys-2.0.dll' | ForEach-Object { Copy-Item "x64\Release\$_" out }
```

This copy is for testing only. It lacks the licence files that the GitHub build adds, and its version is 0.0.0, so it does not check for updates.

## 7. Release

1. Finish the checks in the [project plan](project-plan.md#what-is-left).
2. Check that the latest build of `master` passed on the Actions page.
3. Choose a version. Start at `v1.5.0` or higher: a clone can also contain the original project's tags up to `v1.4.0`.
4. Create the tag and push **only that tag**:

   ```powershell
   git tag v1.5.0
   ```

   ```powershell
   git push origin v1.5.0
   ```

   Do not use `git push --tags`. It would also push the original project's tags, and each of them could start a release.

5. Wait for **Build & Release**. It tests, packages and publishes the release with notes from the merged pull requests.
6. Download the installer from the release and try it.

Installed copies find the new version within a day. The tag must have the form `vX.Y.Z`, the release must not be a pre-release, and the repository must be public.

If a release is broken, fix it and publish a higher version. Copies that already updated do not go back to a lower one.

## 8. Take over changes from the original project

Add the original project once, unless `git remote` already lists `upstream`:

```powershell
git remote add upstream https://github.com/xenos1337/AirPlayServer.git
```

Then:

```powershell
git fetch upstream --no-tags
```

```powershell
git log --oneline master..upstream/master
```

Take over single commits with `git cherry-pick <commit>`. Changes to the native folders usually apply as they are. Changes to the old WPF windows have to be rewritten as Blazor components.

## Common problems

| Problem | Cause and fix |
|---|---|
| The build cannot write `AirPlayServer.exe` | The app is still running. Quit it from its tray icon |
| v145 build tools cannot be found | Install the v145 toolset, or build with `-p:PlatformToolset=v143` |
| "AirPlayCore.dll, or a file it needs, could not be loaded" | Build the whole solution, not only the app project |
| A copied app shows an empty window | The copy has no `wwwroot`. [Package](#6-package) it instead |
| The receiver stays offline | Another copy or the original app is using ports 5001 and 7001 |
