namespace AirPlayServer.Services;

// What ReceiverService needs from AirPlayCore. Tests replace it.
internal interface IReceiverEngine
{
    ApStats GetStats();
    // Hands over the current settings, with the volume in effect.
    void ApplySettings(int volume);
    void SetCapturePrivacy(bool enabled);
    int Rotate();
    void ResetView();
    void Disconnect();
    void Restart();
    void SendCommand(string command);
}
