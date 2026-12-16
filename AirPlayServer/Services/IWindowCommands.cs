namespace AirPlayServer.Services;

// What components can ask of the window. Anything about the receiver itself
// goes to ReceiverService.
internal interface IWindowCommands
{
    void HandleShortcut(int virtualKey, bool ctrl, bool shift, bool alt);
    void ToggleFullscreen();
    void TogglePictureInPicture();
    void HideControls();
    void Rotate();
    void Quit();
    // The monitor the window is on, in pixels.
    (int Width, int Height) GetMonitorSize();
}
