using System;
using System.Windows.Threading;

namespace AirPlayServer.Services;

// Writes the settings file a moment after the last change. save returns why it
// failed, or nothing.
internal sealed class SettingsSaver
{
    private readonly Func<string> save;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public SettingsSaver(Func<string> save)
    {
        this.save = save;
        timer.Tick += (_, _) => SaveNow();
    }

    // Why the settings on disk are out of date, until a save succeeds.
    public string Error { get; private set; } = "";

    public event Action? Changed;

    public void Schedule()
    {
        timer.Stop();
        timer.Start();
    }

    public bool SaveNow()
    {
        timer.Stop();
        string error = save();
        if (error != Error)
        {
            Error = error;
            Changed?.Invoke();
        }
        return error.Length == 0;
    }
}
