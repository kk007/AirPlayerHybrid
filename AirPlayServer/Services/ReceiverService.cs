using System;

namespace AirPlayServer.Services;

internal enum SessionChange
{
    Started,
    Ended,
    // The sender stopped sending video but stays connected.
    Paused,
    // The first video of the session is on screen.
    FirstFrame,
    // The video came back, or went on, with another size.
    Resized,
    // The video came back after a pause as it was.
    Resumed,
}

internal enum ReceiverStatus
{
    Starting,
    Ready,
    // Bonjour is missing, hung or dropped the registration.
    BonjourUnavailable,
    PortInUse,
    Failed,
}

// What the sender can be asked to do while it plays audio.
internal enum RemoteCommand
{
    PlayPause,
    Next,
    Previous,
    VolumeUp,
    VolumeDown,
}

// The state of the receiver and its session, without any knowledge of windows.
// Only used on the UI thread, which is also the thread Blazor renders on.
internal sealed class ReceiverService
{
    // Senders often report full volume, so every session starts at this or less.
    public const int ConnectVolume = 30;

    // Registering with Bonjour takes well under a second unless it hangs.
    public static readonly TimeSpan StartGrace = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan DisconnectNoticeTime = TimeSpan.FromMilliseconds(1400);
    // Track details and cover art can arrive this long before their session.
    public static readonly TimeSpan EarlyDetailsWindow = TimeSpan.FromSeconds(5);
    // A cover and the track details that belong to it arrive within this.
    public static readonly TimeSpan CoverArtTrackWindow = TimeSpan.FromSeconds(2);

    // Dropped frames are only worth a warning while it is still happening.
    public static readonly TimeSpan RecentDropWindow = TimeSpan.FromSeconds(5);
    // The clean feed starts within a frame, but shows up in later statistics.
    public static readonly TimeSpan CleanFeedGrace = TimeSpan.FromSeconds(2);

    // How long ending a session from here may take to come through.
    public static readonly TimeSpan SessionEndGrace = TimeSpan.FromSeconds(5);

    private readonly IReceiverEngine engine;
    private readonly Settings settings;
    private readonly TimeProvider clock;
    private DateTimeOffset startingSince;
    private DateTimeOffset? disconnectedAt;
    private DateTimeOffset? endRequestedAt;
    private DateTimeOffset? droppedAt;
    private DateTimeOffset? cleanFeedMissingSince;
    private DateTimeOffset? trackTime;
    private DateTimeOffset? coverArtTime;
    private int serverState = Native.ServerStarting;
    private bool receiverReported;
    private bool videoSeen;

    public ReceiverService(IReceiverEngine engine, Settings settings, string receiverName, TimeProvider clock)
    {
        this.engine = engine;
        this.settings = settings;
        this.clock = clock;
        ReceiverName = receiverName;
        Volume = StartVolume;
        startingSince = clock.GetUtcNow();
    }

    // The name devices see. SettingsEditor changes it.
    public string ReceiverName { get; set; }
    public bool Connected { get; private set; }
    public string SenderName { get; private set; } = "";
    public bool VideoReady { get; private set; }
    public bool Paused { get; private set; }
    public int VideoWidth { get; private set; }
    public int VideoHeight { get; private set; }
    public int Rotation { get; private set; }
    public string TrackTitle { get; private set; } = "";
    public string TrackArtist { get; private set; } = "";
    public string TrackAlbum { get; private set; } = "";
    // JPEG or PNG from the sender; NativeCallbacks has checked the signature.
    public byte[]? CoverArt { get; private set; }
    public ApStats Stats { get; private set; }

    // The volume in effect. The saved one only changes when the user moves the slider.
    public int Volume { get; private set; }

    // 0 is 30 fps, 1 is 60 fps and 2 is lowest latency.
    public int Quality => settings.QualityPreset;
    public bool ScreenCast => settings.ScreenCastEnabled;
    public bool HideInterface => settings.ScreenCastHideInterface;
    public bool CropToVideo => settings.ScreenCastCropToVideo;

    public bool DroppingFrames => Connected && Elapsed(droppedAt) < RecentDropWindow;

    // The clean feed should be there by now, but is not.
    public bool CleanFeedMissing => cleanFeedMissingSince != null && Elapsed(cleanFeedMissingSince) > CleanFeedGrace;

    public bool VideoShown => Connected && VideoReady;

    // Music sent to the receiver arrives without any video.
    public bool PlayingAudioOnly => Connected && !VideoReady && Stats.AudioStreamRate > 0;

    // The sender takes SendCommand commands.
    public bool CanRemoteControl => Connected && Stats.RemoteControl != 0;

    // The session that just ended is still worth a mention.
    public bool JustDisconnected => !Connected && Elapsed(disconnectedAt) < DisconnectNoticeTime;

    // The user ended the session here rather than on the device. A request that
    // came to nothing is soon forgotten, so it cannot count for a later session.
    public bool EndedHere => Elapsed(endRequestedAt) < SessionEndGrace;

    // The size of the video as it is shown, after rotation.
    public (int Width, int Height) ShownSize =>
        Rotation is 90 or 270 ? (VideoHeight, VideoWidth) : (VideoWidth, VideoHeight);

    public ReceiverStatus Status => serverState switch
    {
        Native.ServerRunning => ReceiverStatus.Ready,
        Native.ServerStarting => Elapsed(startingSince) < StartGrace
            ? ReceiverStatus.Starting : ReceiverStatus.BonjourUnavailable,
        _ => Stats.ServerError switch
        {
            Native.ServerErrorBonjour => ReceiverStatus.BonjourUnavailable,
            Native.ServerErrorPortInUse => ReceiverStatus.PortInUse,
            _ => ReceiverStatus.Failed,
        },
    };

    private int StartVolume => Math.Min(settings.LocalVolume, ConnectVolume);

    // Something the interface shows has changed.
    public event Action? Changed;

    // A setting was changed. Raised before Changed.
    public event Action? SettingsChanged;

    // The session moved on. Raised once the state is up to date, before Changed.
    public event Action<SessionChange>? SessionChanged;

    public void OnConnectionChanged(bool connected, string senderName)
    {
        SenderName = senderName;
        if (connected == Connected)
        {
            Changed?.Invoke();
            return;
        }
        Connected = connected;
        // AirPlayCore resets the view on every connection change.
        Rotation = 0;
        VideoReady = false;
        Paused = false;
        videoSeen = false;
        droppedAt = null;
        cleanFeedMissingSince = null;
        if (connected)
        {
            disconnectedAt = null;
            // Anything older than this was not sent for this session.
            if (Elapsed(trackTime) > EarlyDetailsWindow)
            {
                SetTrack("", "", "");
            }
            if (Elapsed(coverArtTime) > EarlyDetailsWindow)
            {
                CoverArt = null;
            }
        }
        else
        {
            disconnectedAt = clock.GetUtcNow();
            trackTime = null;
            coverArtTime = null;
            SetTrack("", "", "");
            CoverArt = null;
            // Audio of the next session can start before its connection is
            // reported, so the volume is lowered already.
            Volume = StartVolume;
            engine.ApplySettings(Volume);
        }
        Raise(connected ? SessionChange.Started : SessionChange.Ended);
        endRequestedAt = null;
    }

    // A resume needs nothing here; the first frame after it brings the video back.
    public void OnSenderPausedChanged(bool paused)
    {
        if (!Connected || !paused || Paused)
        {
            return;
        }
        Paused = true;
        VideoReady = false;
        Raise(SessionChange.Paused);
    }

    // The first frame of a session, of a new size or after a pause is on screen.
    public void OnVideoSizeChanged(int width, int height)
    {
        if (!Connected)
        {
            return;
        }
        SessionChange change = !videoSeen ? SessionChange.FirstFrame
            : width != VideoWidth || height != VideoHeight ? SessionChange.Resized
            : SessionChange.Resumed;
        VideoWidth = width;
        VideoHeight = height;
        videoSeen = true;
        VideoReady = true;
        Paused = false;
        Raise(change);
    }

    // Can arrive just ahead of the connection it belongs to.
    public void OnTrackInfoChanged(string title, string artist, string album)
    {
        trackTime = clock.GetUtcNow();
        SetTrack(title, artist, album);
        Changed?.Invoke();
    }

    public void OnCoverArtChanged(byte[] image)
    {
        coverArtTime = clock.GetUtcNow();
        CoverArt = image;
        Changed?.Invoke();
    }

    // Called a few times a second while the interface is open.
    public void Refresh()
    {
        ulong dropped = Stats.DroppedFrames;
        Stats = engine.GetStats();
        if (Stats.DroppedFrames > dropped)
        {
            droppedAt = clock.GetUtcNow();
        }
        cleanFeedMissingSince = VideoShown && ScreenCast && Stats.CleanFeedReady == 0
            ? cleanFeedMissingSince ?? clock.GetUtcNow() : null;
        // The snapshot is blank until the receiver reports for the first time,
        // which reads as offline for no reason.
        receiverReported |= Stats.ServerState != Native.ServerOffline ||
            Stats.ServerError != Native.ServerErrorNone || Elapsed(startingSince) >= StartGrace;
        if (receiverReported && Stats.ServerState != serverState)
        {
            serverState = Stats.ServerState;
            if (serverState == Native.ServerStarting)
            {
                startingSince = clock.GetUtcNow();
            }
        }
        Changed?.Invoke();
    }

    public void SetVolume(int volume)
    {
        Volume = Math.Clamp(volume, 0, 100);
        settings.LocalVolume = Volume;
        ApplySettings();
    }

    public void SetQuality(int preset)
    {
        settings.QualityPreset = Math.Clamp(preset, 0, 2);
        ApplySettings();
    }

    public void SetScreenCast(bool enabled, bool hideInterface, bool cropToVideo)
    {
        settings.ScreenCastEnabled = enabled;
        settings.ScreenCastHideInterface = hideInterface;
        settings.ScreenCastCropToVideo = cropToVideo;
        ApplySettings();
    }

    public void Rotate()
    {
        Rotation = engine.Rotate();
        Changed?.Invoke();
    }

    public void ResetView()
    {
        engine.ResetView();
        Rotation = 0;
        Changed?.Invoke();
    }

    public void Disconnect()
    {
        if (Connected)
        {
            endRequestedAt = clock.GetUtcNow();
            engine.Disconnect();
        }
    }

    public void SendCommand(RemoteCommand command)
    {
        if (!CanRemoteControl)
        {
            return;
        }
        engine.SendCommand(command switch
        {
            RemoteCommand.PlayPause => "playpause",
            RemoteCommand.Next => "nextitem",
            RemoteCommand.Previous => "previtem",
            RemoteCommand.VolumeUp => "volumeup",
            RemoteCommand.VolumeDown => "volumedown",
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        });
    }

    // Hands changed settings to the receiver.
    public void ApplySettings()
    {
        engine.ApplySettings(Volume);
        SettingsChanged?.Invoke();
        Changed?.Invoke();
    }

    private void SetTrack(string title, string artist, string album)
    {
        // A new track drops the previous cover, unless the cover arrived a
        // moment ago: then it already belongs to this track.
        if ((title != TrackTitle || artist != TrackArtist || album != TrackAlbum) &&
            Elapsed(coverArtTime) > CoverArtTrackWindow)
        {
            CoverArt = null;
        }
        TrackTitle = title;
        TrackArtist = artist;
        TrackAlbum = album;
    }

    private TimeSpan Elapsed(DateTimeOffset? since) =>
        since is DateTimeOffset time ? clock.GetUtcNow() - time : TimeSpan.MaxValue;

    private void Raise(SessionChange change)
    {
        SessionChanged?.Invoke(change);
        Changed?.Invoke();
    }
}
