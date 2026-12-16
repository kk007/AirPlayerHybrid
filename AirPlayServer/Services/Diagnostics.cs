using System;
using System.Runtime.InteropServices;

namespace AirPlayServer.Services;

// The receiver's statistics as text and curves. A value the receiver has no
// reading for is shown as NoValue, not as zero.
internal static class Diagnostics
{
    public const string NoValue = "--";

    // Without pacing there is no rate to aim for.
    public static bool Paced(in ApStats stats) => stats.TargetFps > 0 && float.IsFinite(stats.TargetFps);

    public static string Number(float value, string format, string unit = "") =>
        value > 0 ? value.ToString(format) + unit : NoValue;

    public static string DisplayFps(in ApStats stats) =>
        Number(stats.DisplayFps, "0.0", Paced(stats) ? $" / {stats.TargetFps:0}" : "");

    public static string Video(in ApStats stats) => stats.VideoWidth > 0 && stats.VideoHeight > 0
        ? $"{stats.VideoWidth} × {stats.VideoHeight}{AspectLabel((float)stats.VideoWidth / stats.VideoHeight)}" : NoValue;

    public static string Transferred(in ApStats stats) => stats.TotalBytes == 0 ? NoValue
        : stats.TotalBytes > 1UL << 30 ? $"{stats.TotalBytes / (double)(1UL << 30):0.00} GB"
        : $"{stats.TotalBytes / (double)(1UL << 20):0.0} MB";

    public static string Frames(in ApStats stats) => stats.TotalFrames == 0 ? NoValue
        : stats.DroppedFrames > 0 ? $"{stats.TotalFrames} | {stats.DroppedFrames} dropped"
        : $"{stats.TotalFrames} | stable";

    public static string Uptime(in ApStats stats)
    {
        if (!(stats.ConnectionSeconds > 0))
        {
            return NoValue;
        }
        int total = (int)stats.ConnectionSeconds;
        int hours = total / 3600;
        int minutes = total % 3600 / 60;
        int seconds = total % 60;
        return hours > 0 ? $"{hours}h {minutes:00}m {seconds:00}s"
            : minutes > 0 ? $"{minutes}m {seconds:00}s" : $"{seconds}s";
    }

    public static string SampleRate(in ApStats stats) => stats.AudioStreamRate <= 0 ? "No audio"
        : stats.AudioStreamRate == stats.AudioDeviceRate ? $"{stats.AudioStreamRate} Hz"
        : $"{stats.AudioStreamRate} Hz, resampled to {stats.AudioDeviceRate} Hz";

    public static unsafe string Renderer(ApStats stats) =>
        Marshal.PtrToStringAnsi((nint)stats.Renderer) is { Length: > 0 } name ? name : NoValue;

    // SVG points in a box of 100 by 100 for a history that starts at oldest.
    public static string Curve(ReadOnlySpan<float> history, int oldest, float maximum)
    {
        int count = history.Length;
        string[] points = new string[count];
        for (int i = 0; i < count; i++)
        {
            // The index comes from outside; keep it inside whatever it is.
            float sample = history[((oldest + i) % count + count) % count];
            float value = float.IsFinite(sample) ? Math.Clamp(sample / maximum, 0, 1) : 0;
            points[i] = FormattableString.Invariant($"{i * 100f / (count - 1):0.##},{100 - value * 100:0.##}");
        }
        return string.Join(' ', points);
    }

    // The histories in the order the page shows them.
    public static unsafe string[] Curves(ApStats stats) =>
    [
        Curve(new(stats.FrameTimeHistory, Native.HistorySize), stats.HistoryIndex, 33),
        Curve(new(stats.BitrateHistory, Native.HistorySize), stats.HistoryIndex, 50),
        Curve(new(stats.SourceFpsHistory, Native.HistorySize), stats.HistoryIndex, 80),
        Curve(new(stats.DisplayFpsHistory, Native.HistorySize), stats.HistoryIndex, 80),
        Curve(new(stats.LatencyHistory, Native.HistorySize), stats.HistoryIndex, 33),
        Curve(new(stats.AudioQueueHistory, Native.HistorySize), stats.HistoryIndex, 20),
    ];

    private static string AspectLabel(float ratio) => ratio switch
    {
        > 1.76f and < 1.78f => " | 16:9",
        > 1.59f and < 1.61f => " | 16:10",
        > 1.32f and < 1.34f => " | 4:3",
        > 2.32f and < 2.35f => " | 21:9",
        _ => "",
    };
}
