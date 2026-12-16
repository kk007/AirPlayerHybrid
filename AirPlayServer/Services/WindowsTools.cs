using System;

namespace AirPlayServer.Services;

internal sealed class WindowsTools : ISystemTools
{
    public FirewallStatus CheckFirewall() =>
        Environment.ProcessPath is string program ? Firewall.Check(program) : FirewallStatus.Unknown;

    public FirewallChange AllowThroughFirewall() =>
        Environment.ProcessPath is string program ? Firewall.AllowProgram(program) : FirewallChange.Failed;

    public BonjourRestartResult RestartBonjour() => BonjourService.Restart();

    public void OpenFirewallRules() => App.OpenExternal(Firewall.RulesConsole);

    public void OpenNetworkSettings() => App.OpenExternal("ms-settings:network-status");
}
