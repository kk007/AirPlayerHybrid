using System.Collections.Generic;
using AirPlayServer;
using AirPlayServer.Services;

namespace AirPlayServerTests;

internal sealed class FakeEngine : IReceiverEngine
{
    private int rotation;

    public ApStats Stats { get; set; }
    public int Volume { get; private set; } = -1;
    public int Disconnects { get; private set; }
    public int Restarts { get; private set; }
    public List<string> Commands { get; } = [];

    public ApStats GetStats() => Stats;
    public int SettingsApplied { get; private set; }
    public bool CapturePrivacy { get; private set; }

    public void ApplySettings(int volume)
    {
        Volume = volume;
        SettingsApplied++;
    }

    public void SetCapturePrivacy(bool enabled) => CapturePrivacy = enabled;
    public int Rotate() => rotation = (rotation + 90) % 360;
    public void ResetView() => rotation = 0;
    public void Disconnect() => Disconnects++;
    public void Restart() => Restarts++;
    public void SendCommand(string command) => Commands.Add(command);
}
