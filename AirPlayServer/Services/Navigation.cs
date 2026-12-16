using System;

namespace AirPlayServer.Services;

// Which page is open on top of the home screen or the session panel.
internal sealed class Navigation
{
    private readonly ReceiverService receiver;

    public Navigation(ReceiverService receiver)
    {
        this.receiver = receiver;
        receiver.SessionChanged += change =>
        {
            if (change == SessionChange.FirstFrame)
            {
                // The video takes the place of the settings.
                ShowSettings(false);
            }
            else if (change == SessionChange.Ended)
            {
                ShowDiagnostics(false);
            }
        };
    }

    public bool SettingsOpen { get; private set; }
    public bool DiagnosticsOpen { get; private set; }

    public event Action? Changed;

    public void ShowSettings(bool open)
    {
        if (open != SettingsOpen && !(open && receiver.VideoShown))
        {
            SettingsOpen = open;
            Changed?.Invoke();
        }
    }

    // There is nothing to diagnose without a session.
    public void ShowDiagnostics(bool open)
    {
        if (open != DiagnosticsOpen && !(open && !receiver.Connected))
        {
            DiagnosticsOpen = open;
            Changed?.Invoke();
        }
    }
}
