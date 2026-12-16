using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace AirPlayServer.Services;

// Looks for updates once a day or when asked, offers them on the page and
// installs them while the receiver is idle. busy says whether the user or a
// session needs the app; restart quits it for an update that is ready.
internal sealed class UpdateService
{
    public static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);
    // A device that just left may come back; only a background update waits for it.
    public const uint ReconnectGraceMs = 3 * 60 * 1000;

    private readonly IUpdateSource source;
    private readonly Settings settings;
    private readonly SettingsSaver saver;
    private readonly TimeProvider clock;
    private readonly Func<bool> busy;
    private readonly Action restart;
    private readonly DispatcherTimer timer = new();
    private CancellationTokenSource? work;
    private bool background;
    private bool stopped;

    public UpdateService(IUpdateSource source, Settings settings, SettingsSaver saver, TimeProvider clock,
        Func<bool> busy, Action restart)
    {
        this.source = source;
        this.settings = settings;
        this.saver = saver;
        this.clock = clock;
        this.busy = busy;
        this.restart = restart;
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            await CheckAsync(manual: false);
        };
    }

    public TimeSpan IdlePollInterval { get; init; } = TimeSpan.FromSeconds(2);

    public bool Supported => source.Supported;
    public Version CurrentVersion => source.CurrentVersion;
    public bool Enabled => Supported && settings.CheckForUpdates;

    // The update on offer, whether an earlier attempt at it failed and whether
    // Windows will ask for permission.
    public UpdateInfo? Available { get; private set; }
    public bool AvailableFailed => Available != null && Available.Tag == settings.FailedVersion;
    public bool NeedsApproval { get; private set; }

    public string Status { get; private set; } = "";
    // The user asked for what is going on; background work is not shown as such.
    public bool Working => work != null && !background;
    public bool Installing { get; private set; }

    // The version this copy was just updated to, until the user has seen it.
    public string UpdatedVersion => settings.UpdatedVersion;

    public event Action? Changed;

    public void Schedule(TimeSpan delay)
    {
        timer.Stop();
        if (!stopped && Enabled)
        {
            timer.Interval = delay;
            timer.Start();
        }
    }

    public void Stop()
    {
        stopped = true;
        timer.Stop();
        work?.Cancel();
    }

    public void SetOptions(bool check, bool automatic)
    {
        settings.CheckForUpdates = check;
        settings.AutoUpdate = automatic;
        saver.Schedule();
        if (!check || (background && !automatic))
        {
            work?.Cancel();
            Available = null;
            Status = "";
        }
        Schedule(FirstCheckDelay);
        Changed?.Invoke();
    }

    public async Task CheckAsync(bool manual)
    {
        // An explicit check replaces even a background download waiting to install.
        if (stopped || !Enabled || (work != null && !(manual && background)))
        {
            return;
        }
        using CancellationTokenSource mine = Begin(inBackground: !manual);
        TimeSpan next = CheckInterval;
        UpdateInfo? install = null;
        Report("Checking for updates…");
        try
        {
            UpdateInfo? found = await source.CheckAsync(mine.Token);
            mine.Token.ThrowIfCancellationRequested();
            Available = null;
            if (found == null)
            {
                Status = "You’re up to date.";
            }
            else if (!manual && found.Tag == settings.IgnoredVersion)
            {
                Status = "";
            }
            else
            {
                Status = $"{found.Tag} is available.";
                NeedsApproval = source.NeedsApproval();
                if (!manual && settings.AutoUpdate && !NeedsApproval && found.Tag != settings.FailedVersion)
                {
                    install = found;
                }
                else
                {
                    Available = found;
                }
            }
        }
        catch (Exception e)
        {
            if (!mine.IsCancellationRequested)
            {
                source.LogError(e);
                Status = "Couldn’t check for updates. Try again later.";
                next = RetryInterval;
            }
        }
        if (!End(mine))
        {
            return;
        }
        if (!mine.IsCancellationRequested)
        {
            settings.LastUpdateCheck = clock.GetUtcNow();
            saver.Schedule();
            Schedule(next);
        }
        Changed?.Invoke();
        if (install != null)
        {
            await InstallAsync(install, inBackground: true);
        }
    }

    public Task InstallAsync() =>
        Available is UpdateInfo update && !stopped && !Working ? InstallAsync(update, inBackground: false) : Task.CompletedTask;

    // Offered again by the next check.
    public void Later()
    {
        Available = null;
        Report("");
    }

    public void Skip()
    {
        if (Available != null)
        {
            settings.IgnoredVersion = Available.Tag;
            saver.Schedule();
            Later();
        }
    }

    public void DismissUpdated()
    {
        settings.UpdatedVersion = "";
        saver.Schedule();
        Changed?.Invoke();
    }

    // Called after a restart for an update that was attempted.
    public void Finish(UpdateInfo? attempted, bool failed)
    {
        if (attempted == null || !Supported)
        {
            return;
        }
        Schedule(CheckInterval);
        if (!failed && attempted.Version == CurrentVersion)
        {
            settings.FailedVersion = "";
            settings.UpdatedVersion = attempted.Tag;
            saver.Schedule();
            Changed?.Invoke();
        }
        else if (attempted.Version > CurrentVersion && settings.CheckForUpdates)
        {
            OfferRetry(attempted);
        }
    }

    private async Task InstallAsync(UpdateInfo update, bool inBackground)
    {
        using CancellationTokenSource mine = Begin(inBackground);
        uint grace = inBackground ? ReconnectGraceMs : 0;
        Available = null;
        Installing = true;
        bool failed = false;
        try
        {
            Report($"Waiting for the receiver to be idle before updating to {update.Tag}…");
            await WaitForIdleAsync(grace, mine.Token);
            Report($"Downloading and verifying {update.Tag}…");
            using IUpdatePackage package = source.CreatePackage();
            await package.PrepareAsync(update, mine.Token);
            Report($"Ready to install {update.Tag} when the receiver is idle.");
            do
            {
                await WaitForIdleAsync(grace, mine.Token);
                if (!saver.SaveNow())
                {
                    throw new IOException(saver.Error);
                }
            }
            while (!package.TryCommit(grace));
            // Nothing may come between the commit and the end of the app.
            restart();
        }
        catch (Exception e)
        {
            if (!mine.IsCancellationRequested)
            {
                source.LogError(e);
                failed = true;
            }
        }
        if (!End(mine))
        {
            return;
        }
        Status = "";
        if (failed && !stopped)
        {
            OfferRetry(update);
        }
        Changed?.Invoke();
    }

    // Marked as failed, so that a receiver left alone does not keep trying.
    private void OfferRetry(UpdateInfo update)
    {
        settings.FailedVersion = update.Tag;
        saver.Schedule();
        NeedsApproval = source.NeedsApproval();
        Available = update;
        Changed?.Invoke();
    }

    private async Task WaitForIdleAsync(uint grace, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        while (busy() || !source.IsIdle(grace))
        {
            await Task.Delay(IdlePollInterval, cancellation);
        }
    }

    private CancellationTokenSource Begin(bool inBackground)
    {
        work?.Cancel();
        work = new CancellationTokenSource();
        background = inBackground;
        Installing = false;
        return work;
    }

    // False if other work has taken over in the meantime.
    private bool End(CancellationTokenSource mine)
    {
        if (work != mine)
        {
            return false;
        }
        work = null;
        background = false;
        Installing = false;
        return true;
    }

    private void Report(string status)
    {
        Status = status;
        Changed?.Invoke();
    }
}
