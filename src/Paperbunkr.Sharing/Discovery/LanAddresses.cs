using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Paperbunkr.Sharing.Server;

namespace Paperbunkr.Sharing.Discovery;

public sealed record NicSnapshot(
    string Name,
    string Description,
    NetworkInterfaceType Type,
    bool IsUp,
    bool HasGateway,
    IReadOnlyList<IPAddress> IPv4Addresses);

public static class LanAddresses
{
    private static readonly string[] VirtualMarkers =
    {
        "Hyper-V", "vEthernet", "VirtualBox", "VMware", "WSL", "Docker", "Npcap", "Bluetooth", "Virtual Adapter", "Loopback",
    };

    public static IReadOnlyList<IPAddress> Select(IEnumerable<NicSnapshot> adapters)
    {
        var candidates = adapters
            .Where(n => n.IsUp && n.Type is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .Where(n => !IsVirtual(n))
            .SelectMany(n => n.IPv4Addresses
                .Where(IsUsable)
                .Select(a => (Address: a, n.HasGateway, Rank: TypeRank(n.Type))))
            .ToList();

        var withGateway = candidates.Where(c => c.HasGateway).ToList();
        var chosen = withGateway.Count > 0 ? withGateway : candidates;
        return chosen.OrderBy(c => c.Rank).Select(c => c.Address).Distinct().ToList();
    }

    public static IReadOnlyList<IPAddress> Current()
    {
        try
        {
            return Select(NetworkInterface.GetAllNetworkInterfaces().Select(Snapshot));
        }
        catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException or InvalidOperationException)
        {
            return Array.Empty<IPAddress>();
        }
    }

    private static NicSnapshot Snapshot(NetworkInterface nic)
    {
        IPInterfaceProperties props = nic.GetIPProperties();
        bool hasGateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
        var v4 = props.UnicastAddresses.Select(u => u.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList();
        return new NicSnapshot(nic.Name, nic.Description, nic.NetworkInterfaceType, nic.OperationalStatus == OperationalStatus.Up, hasGateway, v4);
    }

    private static bool IsVirtual(NicSnapshot nic) =>
        VirtualMarkers.Any(m => nic.Name.Contains(m, StringComparison.OrdinalIgnoreCase) || nic.Description.Contains(m, StringComparison.OrdinalIgnoreCase));

    private static bool IsUsable(IPAddress address)
    {
        byte[] b = address.GetAddressBytes();
        bool selfAssigned = b[0] == 169 && b[1] == 254;
        return !IPAddress.IsLoopback(address) && !selfAssigned && PrivateNetwork.IsPrivateOrLoopback(address);
    }

    private static int TypeRank(NetworkInterfaceType type) => type switch
    {
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT => 0,
        NetworkInterfaceType.Wireless80211 => 1,
        _ => 2,
    };
}
