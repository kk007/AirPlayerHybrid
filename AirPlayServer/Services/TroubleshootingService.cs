using System;
using System.Threading.Tasks;

namespace AirPlayServer.Services;

// Finds and fixes what keeps devices from connecting: Windows Firewall and a
// hung Bonjour service. Only used on the UI thread; the slow parts run on the
// thread pool.
internal sealed class TroubleshootingService(ISystemTools tools, IReceiverEngine engine)
{
    private int checkId;
    private int checksRunning;
    private bool stopped;

    public FirewallStatus Firewall { get; private set; }
    public bool ChangingFirewall { get; private set; }
    public bool RestartingBonjour { get; private set; }

    // Why the last fix did not work, until the next attempt.
    public string FirewallError { get; private set; } = "";
    public string BonjourError { get; private set; } = "";

    public bool FirewallProblem =>
        Firewall is FirewallStatus.Blocked or FirewallStatus.BlockedByRule or FirewallStatus.PublicNetwork;

    public event Action? Changed;

    // The receiver is about to be stopped and must not be restarted any more.
    public void Stop() => stopped = true;

    // Does nothing while devices are known to get through or a check is under way.
    public async Task CheckFirewallAsync()
    {
        if (Firewall != FirewallStatus.Allowed && checksRunning == 0 && !ChangingFirewall)
        {
            await ReadFirewallAsync();
        }
    }

    public async Task FixFirewallAsync()
    {
        if (ChangingFirewall)
        {
            return;
        }
        switch (Firewall)
        {
            case FirewallStatus.PublicNetwork:
                tools.OpenNetworkSettings();
                return;
            case FirewallStatus.BlockedByRule:
                tools.OpenFirewallRules();
                return;
        }

        ChangingFirewall = true;
        FirewallError = "";
        Changed?.Invoke();
        try
        {
            FirewallChange change = await Task.Run(tools.AllowThroughFirewall);
            if (change != FirewallChange.Declined)
            {
                // The rule only counts once the firewall is seen to let devices in.
                await ReadFirewallAsync();
                if (change == FirewallChange.Failed || Firewall is FirewallStatus.Blocked or FirewallStatus.BlockedByRule)
                {
                    FirewallError = "The receiver is still blocked. Allow it on private networks in the Windows Firewall settings.";
                }
            }
        }
        finally
        {
            ChangingFirewall = false;
            Changed?.Invoke();
        }
    }

    public async Task RestartBonjourAsync()
    {
        if (RestartingBonjour)
        {
            return;
        }
        RestartingBonjour = true;
        BonjourError = "";
        Changed?.Invoke();
        try
        {
            BonjourRestartResult result = await Task.Run(tools.RestartBonjour);
            if (result == BonjourRestartResult.Failed)
            {
                BonjourError = "The Bonjour service could not be restarted. Restart it in services.msc.";
            }
            else if (result == BonjourRestartResult.Restarted && !stopped)
            {
                engine.Restart();
            }
        }
        finally
        {
            RestartingBonjour = false;
            Changed?.Invoke();
        }
    }

    // When checks overlap, the one started last has the last word.
    private async Task ReadFirewallAsync()
    {
        int id = ++checkId;
        checksRunning++;
        FirewallStatus status;
        try
        {
            status = await Task.Run(tools.CheckFirewall);
        }
        finally
        {
            checksRunning--;
        }
        if (id == checkId)
        {
            Firewall = status;
            Changed?.Invoke();
        }
    }
}
