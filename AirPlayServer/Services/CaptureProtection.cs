using System;

namespace AirPlayServer.Services;

// Keeps the window out of screen captures: for as long as the user wants
// privacy during a session, or whenever Screen Cast hides the interface.
// exclude applies it to the window and says whether Windows went along.
internal sealed class CaptureProtection
{
    private readonly ReceiverService receiver;
    private readonly IReceiverEngine engine;
    private readonly Func<bool, bool> exclude;
    private bool excluded;

    public CaptureProtection(ReceiverService receiver, IReceiverEngine engine, Func<bool, bool> exclude)
    {
        this.receiver = receiver;
        this.engine = engine;
        this.exclude = exclude;
        receiver.SettingsChanged += Update;
        receiver.SessionChanged += change =>
        {
            if (change == SessionChange.Ended)
            {
                SetPrivacy(false);
            }
        };
    }

    // Also turns the clean feed black.
    public bool Privacy { get; private set; }

    // Windows refused to hide the window the last time it was asked to.
    public bool Failed { get; private set; }

    public event Action? Changed;

    public void SetPrivacy(bool enabled)
    {
        if (enabled == Privacy || (enabled && !receiver.Connected))
        {
            return;
        }
        Privacy = enabled;
        if (!Apply() && enabled)
        {
            // Privacy that does not hide the window must not look as if it did.
            Privacy = false;
            Apply();
        }
        else
        {
            engine.SetCapturePrivacy(enabled);
        }
        Changed?.Invoke();
    }

    // Brings the window in line with the settings.
    public void Update()
    {
        Apply();
        Changed?.Invoke();
    }

    private bool Apply()
    {
        bool wanted = Privacy || (receiver.ScreenCast && receiver.HideInterface);
        if (wanted == excluded)
        {
            return !wanted || !Failed;
        }
        if (exclude(wanted))
        {
            excluded = wanted;
            Failed = false;
            return true;
        }
        Failed |= wanted;
        return false;
    }
}
