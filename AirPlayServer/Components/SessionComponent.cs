using System;
using AirPlayServer.Services;
using Microsoft.AspNetCore.Components;

namespace AirPlayServer.Components;

// Renders again whenever anything the services hold has changed.
public abstract class SessionComponent : ComponentBase, IDisposable
{
    [Inject]
    private protected ReceiverService Receiver { get; set; } = null!;

    [Inject]
    private protected TroubleshootingService Troubleshooting { get; set; } = null!;

    [Inject]
    private protected CaptureProtection Capture { get; set; } = null!;

    [Inject]
    private protected Navigation Navigation { get; set; } = null!;

    [Inject]
    private protected SettingsSaver Saver { get; set; } = null!;

    [Inject]
    private protected UpdateService Updates { get; set; } = null!;

    [Inject]
    private protected IWindowCommands Commands { get; set; } = null!;

    protected override void OnInitialized()
    {
        Receiver.Changed += Render;
        Troubleshooting.Changed += Render;
        Capture.Changed += Render;
        Navigation.Changed += Render;
        Saver.Changed += Render;
        Updates.Changed += Render;
    }

    public virtual void Dispose()
    {
        Receiver.Changed -= Render;
        Troubleshooting.Changed -= Render;
        Capture.Changed -= Render;
        Navigation.Changed -= Render;
        Saver.Changed -= Render;
        Updates.Changed -= Render;
        GC.SuppressFinalize(this);
    }

    // Volumes and levels run from 0 to 1.
    private protected static int Percent(float value) => (int)(Math.Clamp(value, 0f, 1f) * 100f + 0.5f);

    private void Render() => _ = InvokeAsync(StateHasChanged);
}
