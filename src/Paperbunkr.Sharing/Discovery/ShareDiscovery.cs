using System.Net;
using Makaretu.Dns;

namespace Paperbunkr.Sharing.Discovery;

public sealed record DiscoveredHost(string InstanceId, string DisplayName, int ProtocolVersion, string Address, int Port);

public static class ShareDiscovery
{
    public const string ServiceType = "_paperbunkr._tcp";

    internal const string KeyInstance = "id";
    internal const string KeyName = "name";
    internal const string KeyVersion = "v";

    public static IReadOnlyDictionary<string, string> BuildTxt(string instanceId, string displayName) => new Dictionary<string, string>
    {
        [KeyInstance] = instanceId,
        [KeyName] = displayName,
        [KeyVersion] = ProtocolVersion.Current.ToString(),
    };

    public static int AddressPreference(IPAddress address)
    {
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return 3;
        }

        byte[] b = address.GetAddressBytes();
        if (b[0] == 169 && b[1] == 254)
        {
            return 4;
        }

        return Server.PrivateNetwork.IsPrivateOrLoopback(address) ? 0 : 2;
    }

    public static DiscoveredHost? TryParse(IEnumerable<string> txt, string address, int port)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string entry in txt)
        {
            int eq = entry.IndexOf('=');
            if (eq > 0)
            {
                map[entry[..eq]] = entry[(eq + 1)..];
            }
        }

        if (!map.TryGetValue(KeyInstance, out string? id) || string.IsNullOrWhiteSpace(id)
            || !map.TryGetValue(KeyVersion, out string? v) || !int.TryParse(v, out int version)
            || port is < 1 or > 65535 || string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        map.TryGetValue(KeyName, out string? name);
        return new DiscoveredHost(id, string.IsNullOrWhiteSpace(name) ? address : name, version, address, port);
    }

    public sealed class Advertiser : IDisposable
    {
        private readonly ServiceDiscovery? _discovery;
        private readonly ServiceProfile? _profile;

        public Advertiser(string instanceId, string displayName, int port)
        {
            try
            {
                IReadOnlyList<System.Net.IPAddress> lan = LanAddresses.Current();
                _profile = new ServiceProfile(SafeInstanceName(displayName, instanceId), ServiceType, (ushort)port, lan.Count > 0 ? lan : null);
                foreach (var pair in BuildTxt(instanceId, displayName))
                {
                    _profile.AddProperty(pair.Key, pair.Value);
                }

                _discovery = new ServiceDiscovery();
                _discovery.Advertise(_profile);
                IsAdvertising = true;
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                _discovery?.Dispose();
                _discovery = null;
            }
        }

        public bool IsAdvertising { get; }

        public string? Error { get; }

        public void Dispose()
        {
            try
            {
                if (_profile is not null)
                {
                    _discovery?.Unadvertise(_profile);
                }
            }
            catch (Exception)
            {
            }

            _discovery?.Dispose();
        }

        private static string SafeInstanceName(string displayName, string instanceId)
        {
            string clean = new string(displayName.Where(c => !char.IsControl(c) && c != '.').ToArray()).Trim();
            if (clean.Length == 0)
            {
                clean = "Paperbunkr";
            }

            string suffix = " (" + instanceId[..Math.Min(4, instanceId.Length)] + ")";
            return (clean.Length > 40 ? clean[..40] : clean) + suffix;
        }
    }

    public static async Task<IReadOnlyList<DiscoveredHost>> BrowseAsync(TimeSpan duration, CancellationToken cancellationToken = default)
    {
        var found = new Dictionary<string, DiscoveredHost>();
        try
        {
            using var mdns = new MulticastService();
            using var discovery = new ServiceDiscovery(mdns);

            discovery.ServiceInstanceDiscovered += (_, e) =>
            {
                mdns.SendQuery(e.ServiceInstanceName, type: DnsType.SRV);
                mdns.SendQuery(e.ServiceInstanceName, type: DnsType.TXT);
            };

            mdns.AnswerReceived += (_, e) =>
            {
                try
                {
                    var records = e.Message.Answers.Concat(e.Message.AdditionalRecords).ToList();
                    foreach (SRVRecord srv in records.OfType<SRVRecord>().Where(r => r.Name.ToString().Contains(ServiceType, StringComparison.OrdinalIgnoreCase)))
                    {
                        var txt = records.OfType<TXTRecord>().Where(t => t.Name == srv.Name).SelectMany(t => t.Strings).ToList();
                        IPAddress? ip = records.OfType<AddressRecord>().Where(a => a.Name == srv.Target).Select(a => a.Address)
                            .OrderBy(AddressPreference).FirstOrDefault();
                        string address = ip?.ToString() ?? srv.Target.ToString().TrimEnd('.');
                        DiscoveredHost? host = TryParse(txt, address, srv.Port);
                        if (host is not null)
                        {
                            lock (found)
                            {
                                found[host.InstanceId] = host;
                            }
                        }
                    }
                }
                catch (Exception)
                {
                }
            };

            mdns.Start();
            discovery.QueryServiceInstances(ServiceType);
            await Task.Delay(duration, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
        }

        lock (found)
        {
            return found.Values.OrderBy(h => h.DisplayName).ToList();
        }
    }
}
