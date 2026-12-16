using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace AirPlayServer.Services;

// Fullscreen, picture in picture and fitting the window to the video.
internal sealed class WindowController(Window owner, ReceiverService receiver, double pipBarHeight)
{
    private const double PipLongEdge = 420;
    private const double PipMinLongEdge = 240;
    private const double PipEdgeMargin = 24;

    // Restored when leaving fullscreen or picture in picture.
    private WindowStyle savedStyle;
    private ResizeMode savedResizeMode;
    private WindowState savedState;
    private Rect savedBounds;
    private Win32.Rect savedNormalPosition;
    private double savedMinWidth;
    private double savedMinHeight;

    // The window before the session's video was first fitted into it, where
    // the latest fit left it, and whether only the fits have moved it since.
    private Win32.Rect? preSessionRect;
    private double preSessionScale;
    private Win32.Rect fittedRect;
    private bool fitsUntouched;

    private nint hwnd;

    // The view has to be laid out for the new mode.
    public event Action? Changed;

    public bool Fullscreen { get; private set; }
    public bool PictureInPicture { get; private set; }

    private double DpiScale => VisualTreeHelper.GetDpi(owner).DpiScaleX;

    public void Attach(nint window)
    {
        hwnd = window;
        HwndSource.FromHwnd(window).AddHook(WndProc);
    }

    public void BringToFront()
    {
        owner.Show();
        if (owner.WindowState == WindowState.Minimized)
        {
            Win32.ShowWindow(hwnd, Win32.SwRestore);
        }
        // Activate() alone can lose to the Windows foreground lock.
        if (!owner.Topmost)
        {
            owner.Topmost = true;
            owner.Topmost = false;
        }
        owner.Activate();
    }

    // Back to a normal window, as it was before the session.
    public void EndSession()
    {
        SetPictureInPicture(false);
        if (Fullscreen)
        {
            ToggleFullscreen();
        }
        RestorePreSessionSize();
    }

    public void ToggleFullscreen()
    {
        if (PictureInPicture)
        {
            SetPictureInPicture(false);
        }
        if (!Fullscreen)
        {
            SaveWindowState();
            Fullscreen = true;
            // A borderless window only covers the taskbar when it is maximized
            // after the style change.
            owner.WindowState = WindowState.Normal;
            owner.WindowStyle = WindowStyle.None;
            owner.ResizeMode = ResizeMode.NoResize;
            owner.WindowState = WindowState.Maximized;
        }
        else
        {
            Fullscreen = false;
            RestoreWindowState();
        }
        Changed?.Invoke();
    }

    private void SaveWindowState()
    {
        savedStyle = owner.WindowStyle;
        savedResizeMode = owner.ResizeMode;
        savedState = owner.WindowState == WindowState.Minimized ? WindowState.Normal : owner.WindowState;
        savedBounds = owner.WindowState == WindowState.Normal ? new Rect(owner.Left, owner.Top, owner.Width, owner.Height) : owner.RestoreBounds;
        savedNormalPosition = Win32.GetNormalPosition(hwnd);
        savedMinWidth = owner.MinWidth;
        savedMinHeight = owner.MinHeight;
    }

    private void RestoreWindowState()
    {
        if (owner.WindowState == WindowState.Minimized)
        {
            // It stays minimized and opens as it was when the user restores it.
            owner.WindowStyle = savedStyle;
            owner.ResizeMode = savedResizeMode;
            owner.MinWidth = savedMinWidth;
            owner.MinHeight = savedMinHeight;
            Win32.SetMinimizedRestore(hwnd, savedNormalPosition, savedState == WindowState.Maximized);
            return;
        }
        owner.WindowState = WindowState.Normal;
        owner.WindowStyle = savedStyle;
        owner.ResizeMode = savedResizeMode;
        owner.MinWidth = savedMinWidth;
        owner.MinHeight = savedMinHeight;
        owner.Left = savedBounds.Left;
        owner.Top = savedBounds.Top;
        owner.Width = savedBounds.Width;
        owner.Height = savedBounds.Height;
        Win32.KeepOnDesktop(hwnd);
        owner.WindowState = savedState;
    }

    public void SetPictureInPicture(bool enabled)
    {
        if (PictureInPicture == enabled || (enabled && !receiver.VideoShown))
        {
            return;
        }
        if (enabled)
        {
            if (Fullscreen)
            {
                ToggleFullscreen();
            }
            SaveWindowState();
            PictureInPicture = true;
            owner.WindowState = WindowState.Normal;
            owner.WindowStyle = WindowStyle.None;
            owner.ResizeMode = ResizeMode.CanResize;
            owner.MinWidth = 0;
            owner.MinHeight = 0;
            owner.Topmost = true;
            owner.Title = $"{App.ProductName} - Picture in picture";
            Changed?.Invoke();
            SizePip(PipLongEdge, true);
        }
        else
        {
            PictureInPicture = false;
            owner.Topmost = false;
            owner.Title = App.ProductName;
            RestoreWindowState();
            Changed?.Invoke();
        }
    }

    private double PipAspect()
    {
        (int width, int height) = receiver.ShownSize;
        return width > 0 && height > 0 ? (double)width / height : 16.0 / 9;
    }

    // Sizes the picture-in-picture video area so its long edge is longEdge DIPs
    // at the video's aspect ratio. The window is either placed in the work
    // area's bottom-right corner or kept centered where it is.
    private void SizePip(double longEdge, bool placeBottomRight)
    {
        double aspect = PipAspect();
        double scale = DpiScale;
        double videoWidthDips = aspect >= 1 ? longEdge : longEdge * aspect;
        double videoHeightDips = aspect >= 1 ? longEdge / aspect : longEdge;
        Win32.Rect window = Win32.GetWindowRect(hwnd);
        Win32.Rect client = Win32.GetClientRect(hwnd);
        int outerWidth = (int)Math.Round(videoWidthDips * scale) + window.Width - client.Width;
        int outerHeight = (int)Math.Round((videoHeightDips + pipBarHeight) * scale) + window.Height - client.Height;

        int x;
        int y;
        if (placeBottomRight)
        {
            Win32.Rect work = Win32.GetWorkArea(hwnd);
            int margin = (int)Math.Round(PipEdgeMargin * scale);
            x = Math.Max(work.Left, work.Right - outerWidth - margin);
            y = Math.Max(work.Top, work.Bottom - outerHeight - margin);
        }
        else
        {
            x = window.Left + (window.Width - outerWidth) / 2;
            y = window.Top + (window.Height - outerHeight) / 2;
        }
        Win32.SetWindowPos(hwnd, 0, x, y, outerWidth, outerHeight, Win32.SwpNoZOrder | Win32.SwpNoActivate);
    }

    public void ResizePipToAspect()
    {
        double scale = DpiScale;
        Win32.Rect client = Win32.GetClientRect(hwnd);
        double longEdge = Math.Max(client.Width / scale, client.Height / scale - pipBarHeight);
        SizePip(Math.Max(longEdge, PipMinLongEdge), false);
    }

    // Fits the window to the video within 95% x 80% of the monitor's work area,
    // keeping the window's center where the user left it. sideWidth is what the
    // view is about to show beside the video, which is not laid out yet.
    public void FitToVideo(double sideWidth)
    {
        (int shownWidth, int shownHeight) = receiver.ShownSize;
        if (shownWidth <= 0 || shownHeight <= 0 || owner.WindowState != WindowState.Normal)
        {
            return;
        }
        double scale = DpiScale;
        Win32.Rect work = Win32.GetWorkArea(hwnd);
        Win32.Rect window = Win32.GetWindowRect(hwnd);
        Win32.Rect client = Win32.GetClientRect(hwnd);
        int chromeWidth = window.Width - client.Width + (int)Math.Round(sideWidth * scale);
        int chromeHeight = window.Height - client.Height;

        int maxWidth = Math.Max(1, work.Width * 95 / 100 - chromeWidth);
        int maxHeight = Math.Max(1, work.Height * 80 / 100 - chromeHeight);
        int targetWidth = maxWidth;
        int targetHeight = (int)((long)targetWidth * shownHeight / shownWidth);
        if (targetHeight > maxHeight)
        {
            targetHeight = maxHeight;
            targetWidth = (int)((long)targetHeight * shownWidth / shownHeight);
        }

        int outerWidth = Math.Clamp(targetWidth + chromeWidth, Math.Min((int)Math.Round(owner.MinWidth * scale), work.Width), work.Width);
        int outerHeight = Math.Clamp(targetHeight + chromeHeight, Math.Min((int)Math.Round(owner.MinHeight * scale), work.Height), work.Height);
        int x = Math.Clamp((window.Left + window.Right - outerWidth) / 2, work.Left, work.Right - outerWidth);
        int y = Math.Clamp((window.Top + window.Bottom - outerHeight) / 2, work.Top, work.Bottom - outerHeight);
        if (preSessionRect == null)
        {
            preSessionRect = window;
            preSessionScale = scale;
            fitsUntouched = true;
        }
        else if (!window.Matches(fittedRect))
        {
            fitsUntouched = false;
        }
        Win32.SetWindowPos(hwnd, 0, x, y, outerWidth, outerHeight, Win32.SwpNoZOrder | Win32.SwpNoActivate);
        fittedRect = Win32.GetWindowRect(hwnd);
    }

    // Undoes FitToVideo when the session ends. A window that is still
    // where the fits left it goes back to exactly where it was; one the user
    // has moved or resized since gets its old size around its center.
    private void RestorePreSessionSize()
    {
        if (preSessionRect is not Win32.Rect before)
        {
            return;
        }
        preSessionRect = null;
        if (owner.WindowState != WindowState.Normal)
        {
            return;
        }
        Win32.Rect now = Win32.GetWindowRect(hwnd);
        // It may be on a monitor with a different scale by now.
        double rescale = DpiScale / preSessionScale;
        int width = (int)Math.Round(before.Width * rescale);
        int height = (int)Math.Round(before.Height * rescale);
        bool untouched = fitsUntouched && rescale == 1 && now.Matches(fittedRect);
        int x = untouched ? before.Left : now.Left + (now.Width - width) / 2;
        int y = untouched ? before.Top : now.Top + (now.Height - height) / 2;
        Win32.SetWindowPos(hwnd, 0, x, y, width, height, Win32.SwpNoZOrder | Win32.SwpNoActivate);
        Win32.KeepOnDesktop(hwnd);
    }

    private unsafe nint WndProc(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == Win32.WmSizing && PictureInPicture)
        {
            ConstrainPipRect((int)wParam, (Win32.Rect*)lParam);
            handled = true;
            return 1;
        }
        return 0;
    }

    // Keeps the picture-in-picture video area at the video's aspect ratio while
    // the user drags an edge or corner.
    private unsafe void ConstrainPipRect(int edge, Win32.Rect* rect)
    {
        double aspect = PipAspect();
        double scale = DpiScale;
        Win32.Rect window = Win32.GetWindowRect(hwnd);
        Win32.Rect client = Win32.GetClientRect(hwnd);
        int chromeWidth = window.Width - client.Width;
        int chromeHeight = window.Height - client.Height + (int)Math.Round(pipBarHeight * scale);
        int width = rect->Width - chromeWidth;
        int height = rect->Height - chromeHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        bool left = edge is Win32.WmszLeft or Win32.WmszTopLeft or Win32.WmszBottomLeft;
        bool right = edge is Win32.WmszRight or Win32.WmszTopRight or Win32.WmszBottomRight;
        bool top = edge is Win32.WmszTop or Win32.WmszTopLeft or Win32.WmszTopRight;
        bool bottom = edge is Win32.WmszBottom or Win32.WmszBottomLeft or Win32.WmszBottomRight;

        int widthFromHeight = (int)(height * aspect + 0.5);
        int heightFromWidth = (int)(width / aspect + 0.5);
        bool driveFromWidth = !top && !bottom;
        if ((left || right) && (top || bottom))
        {
            driveFromWidth = Math.Abs(heightFromWidth - height) <= Math.Abs(widthFromHeight - width);
        }
        int adjustedWidth = driveFromWidth ? width : widthFromHeight;
        int adjustedHeight = driveFromWidth ? heightFromWidth : height;
        int minimumLongEdge = (int)Math.Round(PipMinLongEdge * scale);
        int minimumWidth = aspect >= 1 ? minimumLongEdge : (int)(minimumLongEdge * aspect + 0.5);
        int minimumHeight = aspect >= 1 ? (int)(minimumLongEdge / aspect + 0.5) : minimumLongEdge;
        if (adjustedWidth < minimumWidth || adjustedHeight < minimumHeight)
        {
            adjustedWidth = minimumWidth;
            adjustedHeight = minimumHeight;
        }
        adjustedWidth += chromeWidth;
        adjustedHeight += chromeHeight;

        if (left)
        {
            rect->Left = rect->Right - adjustedWidth;
        }
        else if (right)
        {
            rect->Right = rect->Left + adjustedWidth;
        }
        else
        {
            int centerX = (rect->Left + rect->Right) / 2;
            rect->Left = centerX - adjustedWidth / 2;
            rect->Right = rect->Left + adjustedWidth;
        }
        if (top)
        {
            rect->Top = rect->Bottom - adjustedHeight;
        }
        else if (bottom)
        {
            rect->Bottom = rect->Top + adjustedHeight;
        }
        else
        {
            int centerY = (rect->Top + rect->Bottom) / 2;
            rect->Top = centerY - adjustedHeight / 2;
            rect->Bottom = rect->Top + adjustedHeight;
        }
    }
}
