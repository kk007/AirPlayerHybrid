# User manual

AirPlay Server shows the screen of your iPhone, iPad or Mac on your Windows PC and plays its sound.

![Home screen waiting for a device](images/home.png)

## Contents

- [Install](#install)
- [Connect a device](#connect-a-device)
- [Control a session](#control-a-session)
- [Play music](#play-music)
- [Share in OBS or Discord](#share-in-obs-or-discord)
- [Settings](#settings)
- [Keyboard and mouse](#keyboard-and-mouse)
- [Updates](#updates)
- [Solve problems](#solve-problems)
- [Uninstall](#uninstall)

## Install

You need Windows 10 or 11 (64-bit), and the PC and device on the same network.

1. Install [Bonjour for Windows](https://support.apple.com/kb/DL999). Devices use it to find your PC.
2. On Windows 10, install the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) if you do not have it. Windows 11 includes it.
3. Open the [latest release](https://github.com/kk007/AirPlayerHybrid/releases/latest) and download one of these:
   - **`AirPlayServer-Setup-x64.exe`** (recommended): installs the app, installs .NET if needed and allows the app through Windows Firewall on private networks.
   - **`AirPlayServer-Portable-x64.zip`**: extract it to a folder and run `AirPlayServer.exe`. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64) first.

The release page is empty until the first version is published.

If Bonjour or WebView2 is missing, the app tells you when it starts and offers to open the download page.

## Connect a device

1. Start AirPlay Server and wait until the home screen says **Ready**.
2. On your iPhone or iPad, open Control Center and tap **Screen Mirroring**. On a Mac, open **Screen Mirroring** in Control Center.
3. Choose the name shown on the home screen. It is your PC's name unless you changed it.

The video replaces the home screen. If you lock the device, the app shows **Mirroring paused** and continues when you unlock it.

To stop, choose **Stop Mirroring** on the device or **Disconnect** in the app. Closing the window during a session also ends it and returns to the home screen. Close the window again to quit.

### Use a PIN

Turn on **Require PIN** in the settings if others share your network.

1. When a device connects, the app asks **Allow this AirPlay connection?** Choose **Allow** only if you expect it.
2. The app shows a 4-digit PIN. Enter it on the device.

PIN approval is unreliable with Macs. Turn it off if a Mac cannot connect.

## Control a session

The controls are in a panel to the right of the video. Press `H` to hide or show them.

| Control | What it does |
|---|---|
| **Fullscreen** | Fills the screen. Press `Esc` to leave |
| **Picture in picture** | Small window above your other apps. Drag it by the strip at the top |
| **Rotate** | Turns the video 90 degrees clockwise |
| **Reset view** | Undoes zoom and rotation |
| **Hide from screen capture** | You still see the window, but recordings and shared screens do not. Turns off when the session ends |
| **Screen Cast mode** | Opens a separate window with only the video. See [Share in OBS or Discord](#share-in-obs-or-discord) |
| **Quality** | **30 fps** for the fewest frames, **60 fps** for smooth motion, **Low latency** for the fastest response |
| **Output volume** | Volume on this PC |
| **Diagnostics** | Live frame rate, bitrate and delay |
| **Disconnect** | Ends the session |

Every session starts at 30% volume or lower, so a device at full volume does not startle you.

## Play music

You can send only sound, without mirroring:

1. Play something in an app such as Apple Music or Spotify.
2. Tap the AirPlay icon in the player and choose your PC.

The home screen shows the track, artist and cover art. Use **Volume on this PC** for the sound from your speakers. If the device allows it, you can also skip tracks, play, pause and change the device's own volume.

## Share in OBS or Discord

**Screen Cast mode** opens a window called **AirPlay Receiver - Clean Feed** with the video and no controls.

1. Connect a device and turn on **Screen Cast mode**.
2. Select the clean feed:
   - **OBS:** add a **Window Capture** source with the Windows 10/11 capture method, choose **AirPlay Receiver - Clean Feed** and turn off **Capture Cursor**.
   - **Discord:** choose **Share Your Screen**, then **Applications**, then **AirPlay Receiver - Clean Feed**.

| Option | What it does |
|---|---|
| **Hide interface from screen capture** | Keeps the main window out of recordings of your whole screen. On by default with Screen Cast |
| **Crop clean feed to video** | Removes the black bars around the video |

The clean feed exists only while a device is sending video. **Hide from screen capture** turns it black until you turn that off again.

These options hide the window from normal capture tools. They are not copy protection, and they cannot stop someone filming your monitor.

## Settings

![Settings page](images/settings.png)

Choose **Settings** on the home screen. Changes are saved automatically. Press `Esc` to go back. Settings are not available while a device is mirroring.

| Setting | What it does |
|---|---|
| **Receiver name** | The name devices see. Leave it empty to use your PC's name |
| **AirPlay resolution** | Screen size offered to a Mac. Reconnect the Mac after changing it |
| **Enter fullscreen when a device connects** | Starts every session in fullscreen |
| **Hide to system tray when closing the window** | Keeps the app running when you close it. Use **Quit** to exit |
| **Hide to system tray after disconnecting** | Hides the window when the device ends the session |
| **Start AirPlay Server when you sign in** | Starts hidden in the system tray |
| **Allow update checks** | Looks for a new version once a day |
| **Update automatically in the background when idle** | Installs new versions without asking |
| **Require PIN** | Asks you before a device can connect |
| **Hide PIN from screen capture** | Keeps the PIN out of recordings |

In the system tray, click the icon to open the app, or right-click it for **Open** and **Quit**. The window also comes back when a device connects.

## Keyboard and mouse

| Key or action | What it does |
|---|---|
| `F` or double-click the video | Fullscreen |
| `Esc` | Leave fullscreen or the settings |
| `P` | Picture in picture |
| `H` | Show or hide the controls |
| `R` | Rotate the video |
| `Ctrl+Shift+H` | Hide from screen capture |
| `F1` | Diagnostics, while a device is connected |
| Mouse wheel | Zoom the video, up to 5 times |
| Drag while zoomed | Move the picture |

## Updates

When a new version is available, the home screen shows it with its release notes:

- **Update now** installs it once no device is connected, then restarts the app.
- **Later** asks again at the next check.
- **Skip this version** stays quiet until a newer version appears.

Windows may ask for permission if the app is installed for all users. If an update fails, your old version keeps working and you can try again.

## Solve problems

### The app does not appear on the device

1. Check that the home screen says **Ready**.
2. Put both on the same Wi-Fi network. Guest networks often keep devices apart.
3. Turn off any VPN on the PC and the device.
4. Turn Wi-Fi on the device off and on again.

### The device finds the PC but cannot connect

This is usually Windows Firewall. Open AirPlay Server and look for a notice on the home screen:

| Notice | What to do |
|---|---|
| **Windows Firewall is blocking the receiver** | Choose **Allow** and confirm |
| **This network is set to Public** | Choose **Network settings** and set the network to **Private**, if you trust it |
| **A Windows Firewall rule blocks the receiver** | Choose **Firewall rules** and delete the inbound rules that block `AirPlayServer.exe` |

### The home screen says "Receiver unavailable"

| Reason shown | What to do |
|---|---|
| Bonjour is not responding | Choose **Restart Bonjour service** |
| Another app is using the AirPlay ports | Close other AirPlay receivers. This one then starts by itself |

### The video stutters

1. Use 5 GHz Wi-Fi or connect the PC by cable.
2. Choose **60 fps** instead of **Low latency**, or try **30 fps**.
3. Press `F1` and watch **Bitrate** and **Frame time**. Sudden jumps usually mean a weak network.

### There is no sound

1. Turn up **Output volume** in the controls. Sessions start at 30% or lower.
2. Turn up the volume on the device.
3. Check the output device in the Windows sound settings.

### The window is black in screenshots

**Hide from screen capture** or **Screen Cast mode** is on. Turn it off, or record the clean feed instead.

### Report a problem

1. Quit AirPlay Server.
2. Start it with logging. This is the path for an installed copy:

   ```powershell
   & "$env:ProgramFiles\AirPlay Server\AirPlayServer.exe" --debug
   ```

3. Repeat the problem, then quit the app.
4. Find the log in `%LOCALAPPDATA%\AirPlayServer\logs`.
5. Describe the problem on the [Issues page](https://github.com/kk007/AirPlayerHybrid/issues). Issues are public and logs contain device names and network details, so read the log before you attach it.

## Uninstall

- **Installed copy:** open Windows **Settings → Apps → Installed apps** and uninstall **AirPlay Server**.
- **Portable copy:** turn off **Start AirPlay Server when you sign in**, quit the app and delete its folder.

Your settings stay on the PC. To remove them as well, delete these folders:

- `%APPDATA%\AirPlayServer`
- `%LOCALAPPDATA%\AirPlayServer`

Bonjour, .NET and WebView2 are separate programs. Other apps may need them, so they are not removed.
