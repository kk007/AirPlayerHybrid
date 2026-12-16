using System;
using System.Globalization;
using System.Text;

namespace AirPlayServer.Services;

// Checks and applies what the user enters on the settings page. Changes apply
// at once; the receiver restarts with a new name, resolution or PIN policy when
// it is idle.
internal sealed class SettingsEditor
{
    private readonly ReceiverService receiver;
    private readonly string hostName;
    private readonly Func<string, bool> isValidName;

    public SettingsEditor(Settings settings, ReceiverService receiver, string hostName, Func<string, bool> isValidName)
    {
        Current = settings;
        this.receiver = receiver;
        this.hostName = hostName;
        this.isValidName = isValidName;
        DefaultName = isValidName(hostName) ? hostName : Settings.FallbackReceiverName;
    }

    public Settings Current { get; }

    // The name in effect while the user has not set one.
    public string DefaultName { get; }

    public bool DefaultIsHostName => DefaultName == hostName;

    public void Change(Action<Settings> change)
    {
        change(Current);
        receiver.ApplySettings();
    }

    // Returns what is wrong with a name the receiver cannot use. The last good
    // one then stays in effect.
    public string SetName(string text)
    {
        string name = string.IsNullOrWhiteSpace(text) ? "" : text;
        if (Encoding.UTF8.GetByteCount(name) > Native.NameMaxBytes)
        {
            return $"Too long. A name can have {Native.NameMaxBytes} plain letters, or fewer with accents, other scripts or emoji.";
        }
        if (name.Length > 0 && !isValidName(name))
        {
            return "Not supported. A name cannot contain Chinese or control characters.";
        }
        if (name != Current.DeviceName)
        {
            receiver.ReceiverName = name.Length > 0 ? name : DefaultName;
            Change(settings => settings.DeviceName = name);
        }
        return "";
    }

    // Only a complete, valid pair is applied. False if this is not one.
    public bool SetCustomSize(string widthText, string heightText)
    {
        if (!TryReadSize(widthText, heightText, out int width, out int height))
        {
            return false;
        }
        if (width != Current.CustomWidth || height != Current.CustomHeight)
        {
            Change(settings => (settings.CustomWidth, settings.CustomHeight) = (width, height));
        }
        return true;
    }

    public static bool IsValidSize(string width, string height) => TryReadSize(width, height, out _, out _);

    private static bool TryReadSize(string widthText, string heightText, out int width, out int height)
    {
        height = 0;
        return TryReadDimension(widthText, Settings.MinReceiverWidth, Settings.MaxReceiverWidth, out width) &&
            TryReadDimension(heightText, Settings.MinReceiverHeight, Settings.MaxReceiverHeight, out height);
    }

    private static bool TryReadDimension(string text, int minimum, int maximum, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
        value >= minimum && value <= maximum && value % 2 == 0;
}
