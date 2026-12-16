namespace AirPlayServer.Services;

// The real receiver in AirPlayCore.dll.
internal sealed class NativeReceiver(Settings settings, string hostName) : IReceiverEngine
{
    public unsafe bool Start(nint window, MainWindow target, int volume)
    {
        ApCallbacks callbacks = NativeCallbacks.Create(target);
        ApConfig config = settings.ToConfig(hostName, volume);
        return Native.Start(window, &callbacks, &config) != 0;
    }

    public ApStats GetStats() => Native.GetStats();

    public unsafe void ApplySettings(int volume)
    {
        ApConfig config = settings.ToConfig(hostName, volume);
        Native.SetConfig(&config);
    }

    public void SetCapturePrivacy(bool enabled) => Native.SetCapturePrivacy(enabled ? 1 : 0);

    public int Rotate() => Native.Rotate();

    public void ResetView() => Native.ResetView();

    public void Disconnect() => Native.Disconnect();

    public void Restart() => Native.RestartReceiver();

    public void SendCommand(string command) => Native.RemoteCommand(command);
}
