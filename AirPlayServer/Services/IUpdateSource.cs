using System;
using System.Threading;
using System.Threading.Tasks;

namespace AirPlayServer.Services;

// Where updates come from and how they are installed. Tests replace it.
internal interface IUpdateSource
{
    // False for local builds, which have no release to compare with.
    bool Supported { get; }
    Version CurrentVersion { get; }

    // The latest release if it is newer than this one.
    Task<UpdateInfo?> CheckAsync(CancellationToken cancellation);
    // Windows will ask for administrator permission to install.
    bool NeedsApproval();
    // Whether the receiver has been without any connection for this long.
    bool IsIdle(uint idleMs);
    IUpdatePackage CreatePackage();
    void LogError(Exception error);
}

// One attempt to install. Disposing it without a commit undoes the preparation.
internal interface IUpdatePackage : IDisposable
{
    Task PrepareAsync(UpdateInfo update, CancellationToken cancellation);
    // True once new connections are refused; the app then has to quit at once.
    bool TryCommit(uint idleMs);
}
