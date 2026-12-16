using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AirPlayServer.Services;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.Extensions.DependencyInjection;
using Drawing = System.Drawing;

namespace AirPlayServer;

public partial class MainWindow : Window, IWindowCommands
{
    private const double PanelWidth = 320;
    private const int VkEscape = 0x1B;
    private const int VkF1 = 0x70;

    private readonly Settings settings;
    private readonly NativeReceiver engine;
    private readonly ReceiverService receiver;
    private readonly WindowController window;
    private readonly TroubleshootingService troubleshooting;
    private readonly CaptureProtection capture;
    private readonly Navigation navigation;
    private readonly SettingsSaver saver;
    private readonly UpdateService updates;
    private readonly TrayIcon tray;
    private readonly DispatcherTimer statsTimer;
    private nint hwnd;
    private VideoHost? videoHost;
    private PinWindow? pinWindow;
    // Capture privacy opens the controls without touching the user's choice.
    private bool controlsForcedOpen;
    private bool capturePrivacy;
    private bool quitting;

    internal MainWindow(Settings settings, string hostName)
    {
        this.settings = settings;
        engine = new NativeReceiver(settings, hostName);
        receiver = new ReceiverService(engine, settings, settings.ReceiverName(hostName), TimeProvider.System);
        capture = new CaptureProtection(receiver, engine, hide =>
            Win32.SetWindowDisplayAffinity(hwnd, hide ? Win32.WdaExcludeFromCapture : Win32.WdaNone));
        capture.Changed += OnCaptureChanged;
        navigation = new Navigation(receiver);
        navigation.Changed += UpdateView;
        receiver.SessionChanged += OnSessionChanged;
        saver = new SettingsSaver(() =>
        {
            settings.TrySave(out string error);
            return error;
        });
        receiver.SettingsChanged += saver.Schedule;
        updates = new UpdateService(new GitHubUpdates(), settings, saver, TimeProvider.System, IsBusy, RestartForUpdate);
        tray = new TrayIcon(ShowFromTray, Quit);

        troubleshooting = new TroubleshootingService(new WindowsTools(), engine);

        ServiceCollection services = new();
        services.AddWpfBlazorWebView();
        services.AddSingleton(receiver);
        services.AddSingleton(troubleshooting);
        services.AddSingleton(capture);
        services.AddSingleton(navigation);
        services.AddSingleton(saver);
        services.AddSingleton(updates);
        services.AddSingleton(new SettingsEditor(settings, receiver, hostName, Native.IsValidName));
        services.AddSingleton<IWindowCommands>(this);

        InitializeComponent();
        WebView.Services = services.BuildServiceProvider();
        window = new WindowController(this, receiver, PipBar.Height);
        window.Changed += UpdateView;

        statsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        statsTimer.Tick += (_, _) => receiver.Refresh();
        IsVisibleChanged += (_, _) => OnShownOrHidden();
        StateChanged += (_, _) => OnShownOrHidden();
    }

    internal bool IsQuitting => quitting;

    private bool ControlsWanted => settings.ShowControls || controlsForcedOpen;

    private bool PanelWanted => ControlsWanted || navigation.DiagnosticsOpen;

    // An update has to wait for this.
    private bool IsBusy() =>
        receiver.Connected || pinWindow != null || navigation.SettingsOpen || !Win32.IsWindowEnabled(hwnd);

    internal bool StartReceiver()
    {
        hwnd = new WindowInteropHelper(this).EnsureHandle();
        window.Attach(hwnd);
        if (!engine.Start(hwnd, this, receiver.Volume))
        {
            return false;
        }

        // HwndHost asks for the child window as soon as it is in the window.
        videoHost = new VideoHost(Native.GetView()) { Visibility = Visibility.Collapsed };
        VideoArea.Children.Add(videoHost);
        capture.Update();
        CheckFirewall();
        updates.Schedule(UpdateService.FirstCheckDelay);
        // The user may be back from the firewall or network settings.
        Activated += (_, _) => CheckFirewall();
        return true;
    }

    private async void CheckFirewall()
    {
        if (!quitting)
        {
            await troubleshooting.CheckFirewallAsync();
        }
    }

    // Nobody sees the statistics of a hidden window.
    private void OnShownOrHidden()
    {
        bool shown = IsVisible && WindowState != WindowState.Minimized;
        if (!shown || quitting)
        {
            statsTimer.Stop();
        }
        else if (!statsTimer.IsEnabled)
        {
            receiver.Refresh();
            statsTimer.Start();
        }
        if (!IsVisible)
        {
            // Settings left open in the tray would hold up updates.
            navigation.ShowSettings(false);
        }
    }

    internal void ShowFromTray()
    {
        if (!quitting)
        {
            window.BringToFront();
        }
    }

    internal void FinishUpdate(UpdateInfo? attempted, bool failed) => updates.Finish(attempted, failed);

    // The exit code tells the updater how to start the new version.
    private void RestartForUpdate() => Quit((int)(!IsVisible ? UpdateInstaller.Restart.Tray : WindowState switch
    {
        WindowState.Minimized => UpdateInstaller.Restart.Minimized,
        WindowState.Maximized => UpdateInstaller.Restart.Maximized,
        _ => UpdateInstaller.Restart.Normal,
    }));

    // From a page or menu, which still has to finish handling the click.
    public void Quit() => Dispatcher.BeginInvoke(() => Quit(0));

    internal void Quit(int exitCode)
    {
        if (quitting)
        {
            return;
        }
        quitting = true;
        try
        {
            statsTimer.Stop();
            troubleshooting.Stop();
            updates.Stop();
            pinWindow?.Close();
            // Nobody can act on a failed save any more; it is only logged.
            if (!saver.SaveNow())
            {
                App.LogError("settings", saver.Error);
            }
            // Detach WPF from the video window before AirPlayCore destroys it.
            videoHost?.Dispose();
            Native.Stop();
        }
        finally
        {
            tray.Dispose();
            Application.Current.Shutdown(exitCode);
        }
    }

    // NativeCallbacks queues these on the UI thread, so one can still arrive
    // after the receiver has been stopped.
    internal void OnConnectionChanged(bool connected, string deviceName) =>
        Forward(() => receiver.OnConnectionChanged(connected, deviceName));

    internal void OnSenderPausedChanged(bool paused) =>
        Forward(() => receiver.OnSenderPausedChanged(paused));

    internal void OnVideoSizeChanged(int width, int height) =>
        Forward(() => receiver.OnVideoSizeChanged(width, height));

    internal void OnTrackInfoChanged(string title, string artist, string album) =>
        Forward(() => receiver.OnTrackInfoChanged(title, artist, album));

    internal void OnCoverArtChanged(byte[] image) =>
        Forward(() => receiver.OnCoverArtChanged(image));

    private void Forward(Action action)
    {
        if (!quitting)
        {
            action();
        }
    }

    // What a change of the session means for the window.
    private void OnSessionChanged(SessionChange change)
    {
        switch (change)
        {
            case SessionChange.Started:
                window.BringToFront();
                break;
            case SessionChange.Ended:
                window.EndSession();
                // A session the user ended from this window leaves it open.
                if (settings.HideToTrayOnDisconnect && !receiver.EndedHere)
                {
                    Hide();
                }
                break;
            case SessionChange.FirstFrame when settings.AutoFullscreenOnConnect && !window.Fullscreen:
                window.ToggleFullscreen();
                break;
            case SessionChange.FirstFrame or SessionChange.Resized when window.PictureInPicture:
                window.ResizePipToAspect();
                break;
            case SessionChange.FirstFrame or SessionChange.Resized
                when !window.Fullscreen && !settings.ScreenCastEnabled:
                window.FitToVideo(PanelWanted ? PanelWidth : ShowControlsStrip.Width);
                break;
        }
        UpdateView();
    }

    // The controls open with capture privacy so that it can be turned off again;
    // nobody watching a capture can see how. The user's own choice for the
    // panel applies again afterwards.
    private void OnCaptureChanged()
    {
        if (capturePrivacy != capture.Privacy)
        {
            capturePrivacy = capture.Privacy;
            controlsForcedOpen = capturePrivacy;
            if (capturePrivacy)
            {
                navigation.ShowDiagnostics(false);
            }
        }
        UpdateView();
    }

    internal void OnPinRequest(int generation, string remoteAddress, string pin)
    {
        if (quitting)
        {
            return;
        }
        pinWindow?.Close();
        window.BringToFront();
        PinWindow prompt = new(generation, remoteAddress, pin, settings.HidePin) { Owner = this };
        prompt.Closed += (_, _) =>
        {
            if (pinWindow == prompt)
            {
                pinWindow = null;
            }
        };
        pinWindow = prompt;
        prompt.Show();
    }

    internal void OnPinClosed(int generation)
    {
        if (pinWindow?.Generation == generation)
        {
            pinWindow.CloseRetired();
        }
    }

    // Keys come from WPF, the native video window or the web view, whichever
    // has the focus.
    public void HandleShortcut(int virtualKey, bool ctrl, bool shift, bool alt)
    {
        if (quitting || alt)
        {
            return;
        }
        if (ctrl)
        {
            // What is on can also be turned off while the device has paused.
            if (shift && virtualKey == 'H' && (capture.Privacy || receiver.VideoShown))
            {
                capture.SetPrivacy(!capture.Privacy);
            }
            return;
        }
        if (virtualKey == VkEscape)
        {
            if (window.Fullscreen)
            {
                ToggleFullscreen();
            }
            else
            {
                navigation.ShowSettings(false);
            }
            return;
        }
        if (shift)
        {
            return;
        }
        switch (virtualKey)
        {
            case 'F':
                ToggleFullscreen();
                break;
            case 'P':
                TogglePictureInPicture();
                break;
            case VkF1 when !window.PictureInPicture:
                navigation.ShowDiagnostics(!navigation.DiagnosticsOpen);
                break;
            // H leaves diagnostics for the controls, then toggles the controls.
            case 'H' when receiver.VideoShown && !window.PictureInPicture:
                SetControlsWanted(navigation.DiagnosticsOpen || !ControlsWanted);
                break;
            case 'R' when receiver.VideoShown:
                Rotate();
                break;
        }
    }

    // Also called by NativeCallbacks for a double-click on the video.
    public void ToggleFullscreen()
    {
        if (!quitting)
        {
            window.ToggleFullscreen();
        }
    }

    public void TogglePictureInPicture()
    {
        window.SetPictureInPicture(!window.PictureInPicture);
        if (window.PictureInPicture)
        {
            navigation.ShowDiagnostics(false);
        }
    }

    public unsafe (int Width, int Height) GetMonitorSize()
    {
        int width;
        int height;
        Native.GetMonitorSize(hwnd, &width, &height);
        return (width, height);
    }

    public void HideControls() => SetControlsWanted(false);

    public void Rotate()
    {
        receiver.Rotate();
        if (window.PictureInPicture)
        {
            window.ResizePipToAspect();
        }
    }

    private void SetControlsWanted(bool wanted)
    {
        controlsForcedOpen = false;
        settings.ShowControls = wanted;
        saver.Schedule();
        navigation.ShowDiagnostics(false);
        UpdateView();
    }

    private void UpdateView()
    {
        bool video = receiver.VideoShown;
        bool web = !video || (PanelWanted && !window.PictureInPicture);
        bool videoHidden = videoHost is { Visibility: Visibility.Visible } && !video;
        bool webHidden = WebView.Visibility == Visibility.Visible && !web;

        VideoColumn.Width = video ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        WebColumn.Width = !web ? new GridLength(0)
            : video ? new GridLength(PanelWidth) : new GridLength(1, GridUnitType.Star);
        WebView.Visibility = web ? Visibility.Visible : Visibility.Collapsed;
        if (videoHost != null)
        {
            videoHost.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        }
        ShowControlsStrip.Visibility = video && !web && !window.PictureInPicture && !window.Fullscreen ? Visibility.Visible : Visibility.Collapsed;
        PipBar.Visibility = window.PictureInPicture ? Visibility.Visible : Visibility.Collapsed;
        // A native child window keeps the keyboard focus when it is hidden, and
        // every key would be lost in it.
        if (IsActive && webHidden)
        {
            SetFocus(Native.GetView());
        }
        else if (IsActive && videoHidden)
        {
            WebView.WebView.Focus();
        }
    }

    [LibraryImport("user32.dll")]
    private static partial nint SetFocus(nint target);

    private void WebView_Initializing(object? sender, BlazorWebViewInitializingEventArgs e)
    {
        // The default is a folder next to the exe, which is read-only when
        // installed under Program Files.
        e.UserDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AirPlayServer", "WebView2");
        // Shown until the page has painted.
        if (TryFindResource("ApplicationBackgroundBrush") is SolidColorBrush { Color: Color color })
        {
            WebView.WebView.DefaultBackgroundColor = Drawing.Color.FromArgb(255, color.R, color.G, color.B);
        }
    }

    private void WebView_Initialized(object? sender, BlazorWebViewInitializedEventArgs e)
    {
        var web = e.WebView.CoreWebView2.Settings;
        web.AreBrowserAcceleratorKeysEnabled = false;
        web.AreDefaultContextMenusEnabled = false;
        web.IsZoomControlEnabled = false;
        web.IsPinchZoomEnabled = false;
        web.IsStatusBarEnabled = false;
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (quitting)
        {
            return;
        }
        e.Cancel = true;
        if (receiver.Connected)
        {
            // Closing during a session ends it and returns to the home screen.
            receiver.Disconnect();
        }
        else if (settings.MinimizeOnClose)
        {
            Hide();
        }
        else
        {
            Quit();
        }
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.IsRepeat)
        {
            return;
        }
        ModifierKeys modifiers = Keyboard.Modifiers;
        HandleShortcut(KeyInterop.VirtualKeyFromKey(e.Key == Key.System ? e.SystemKey : e.Key),
            (modifiers & ModifierKeys.Control) != 0,
            (modifiers & ModifierKeys.Shift) != 0,
            (modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) != 0);
    }

    private void PipBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Mouse.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void ExitPip_Click(object sender, RoutedEventArgs e) => window.SetPictureInPicture(false);

    private void ShowControls_Click(object sender, RoutedEventArgs e) => SetControlsWanted(true);
}
