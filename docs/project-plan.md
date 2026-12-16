# Project plan

Status on 15 December 2026: the new interface is finished and has replaced the old one. No version has been released yet. [What is left](#what-is-left) lists the checks to do first.

## Goal

Replace the WPF interface of [xenos1337/AirPlayServer](https://github.com/xenos1337/AirPlayServer) with a Blazor Hybrid one, and keep everything the app can do.

In scope:

- All pages and controls: home screen, session controls, settings, diagnostics and update prompts
- Unit tests for the logic behind them
- Installer, portable download, in-app updates and the GitHub build

Out of scope:

- Changes to the AirPlay protocol, video decoding or audio. These stay in the native C++ code.
- Playing web video (URL/HLS) sent by an app instead of the mirrored screen
- Platforms other than Windows x64

## Design decisions

| Decision | Reason |
|---|---|
| Keep the C++ receiver and replace only the interface | The interface already talks to it through a small C API (`AirPlayCore.h`), so the hard part stays untouched |
| Video and web page always sit side by side | Both are native windows. A web page cannot be drawn over the video |
| The window, tray icon, picture in picture and PIN prompt stay in WPF | They need direct control of Windows. The PIN prompt must be hidden from screen capture before the PIN appears |
| .NET 10 with the Blazor WebView package 9.0.120 | Version 10 of the package flickers while the window is resized ([dotnet/wpf#11291](https://github.com/dotnet/wpf/issues/11291)) |
| Keep the settings file format and location | People who used the earlier app keep their settings |
| Update only from the repository that built the release | A release can never replace itself with another project's app |

## Phases

| # | Phase | Result | Status |
|---|---|---|---|
| 1 | Prove the risky parts | Video plays beside a Blazor panel. Resizing, fullscreen, picture in picture, shortcuts and closing work | Done. Mirroring confirmed on a real iPhone |
| 2 | Extract the services | Session and window logic moved out of the main window, with unit tests | Done |
| 3 | Home screen | Receiver status, now playing, playback buttons, Bonjour and firewall help | Done |
| 4 | Session controls | Volume, quality, rotation, capture privacy, Screen Cast, picture in picture | Done |
| 5 | Settings, diagnostics and updates | Settings page, live diagnostics, update checks, tray icon, startup options | Done |
| 6 | Packaging | Installer, portable ZIP, updater and GitHub build work with the new app | Built and passing on GitHub. The installer and a real update are still to be tried |
| 7 | Switch over | Old interface and unused files removed, source code published in this repository | Done |

## What has been checked

| Area | How |
|---|---|
| Services | 102 unit tests |
| Updater | 8 scenarios on disposable copies, including bad downloads, locked files and rollback |
| Protocol, video and audio decoding | Native smoke tests and the headless adapter test |
| The app itself | Run with a simulated iPhone: mirroring, music, pause and resume, controls, settings, tray and diagnostics |
| Packaged app | Run from a separate folder with a simulated session |
| GitHub build | Passed for commit `e5e023c`, including the portable ZIP and the installer |

## What is left

Do these before the first release:

- [ ] Install with `AirPlayServer-Setup-x64.exe` on a clean PC, then uninstall it
- [ ] Mirror from a real iPhone or iPad with the final app: picture, sound, rotation, lock and unlock
- [ ] Mirror from a Mac
- [ ] Play music from a real app and check the cover art and playback buttons
- [ ] Connect with **Require PIN** turned on
- [ ] Share the clean feed in OBS and in Discord
- [ ] Use the tray icon's menu and **Start AirPlay Server when you sign in**
- [ ] Use the **Restart Bonjour service** button and the firewall **Allow** button
- [ ] Move the window between monitors with different scaling
- [ ] Publish the first release, then a second one, and update from the first to the second

## Risks

| Risk | What to do |
|---|---|
| The Blazor WebView package stays on 9.0.120 and stops getting fixes | Follow the linked issue. Move to a newer version once resizing no longer flickers |
| PIN approval is unreliable with macOS | The settings page warns about it. Leave the PIN off for a Mac that cannot connect |
| An Apple update changes AirPlay | Compare with the original project (`upstream` remote) and take over its fixes |
| PlayFair code is GPL-3.0 | Keep the source public with every release. Get legal advice before any closed-source use |
| The FFmpeg source link points to a release of the original project | Publish a copy in this repository in case that release disappears, then update the links in `THIRD_PARTY_NOTICES.md` and `build.yml` |

## Related documents

- [User manual](user-manual.md)
- [Development guide](development-guide.md)
- [How AirPlay Server works](../how-it-works.md)
- [Third-party notices](../THIRD_PARTY_NOTICES.md)
