using System;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace AirPlayServer.Services;

// The icon in the notification area, there for as long as the app runs.
internal sealed class TrayIcon : IDisposable
{
    private readonly Drawing.Icon? icon = LoadIcon();
    private readonly Forms.ContextMenuStrip menu = new();
    private readonly Forms.NotifyIcon notifyIcon;

    public TrayIcon(Action open, Action quit)
    {
        menu.Items.Add("Open", null, (_, _) => open());
        menu.Items.Add("Quit", null, (_, _) => quit());
        notifyIcon = new Forms.NotifyIcon
        {
            Icon = icon ?? Drawing.SystemIcons.Application,
            Text = App.ProductName,
            ContextMenuStrip = menu,
            Visible = true,
        };
        notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                open();
            }
        };
    }

    public void Dispose()
    {
        notifyIcon.Visible = false;
        notifyIcon.Dispose();
        menu.Dispose();
        icon?.Dispose();
    }

    // In the size the notification area shows, instead of a larger one scaled down.
    private static Drawing.Icon? LoadIcon()
    {
        if (Environment.ProcessPath is not string path)
        {
            return null;
        }
        try
        {
            return Drawing.Icon.ExtractIcon(path, 0, Forms.SystemInformation.SmallIconSize.Width);
        }
        catch (Exception)
        {
            // An icon is not worth failing over; Windows' stock one is used.
            return null;
        }
    }
}
