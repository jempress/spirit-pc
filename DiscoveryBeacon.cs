using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace Spirit;

/// <summary>
/// Periodically broadcasts a discovery beacon on the LAN so the phone app can find
/// this PC without the user typing an IP.
///
/// IMPORTANT: a generic send to 255.255.255.255 on a default-bound socket lets the OS
/// pick which network adapter it goes out on. On a machine with multiple active
/// adapters (e.g. WiFi + Ethernet both up), the OS can pick the "wrong" one — one not
/// on the same subnet as the phone — and the beacon silently never arrives. Toggling
/// an adapter forces a routing-table recompute, which is why that "fixed" it temporarily.
///
/// The robust fix: enumerate every active IPv4 interface and broadcast on *each one's*
/// own subnet directed-broadcast address (e.g. 192.168.100.255 for a /24), from a socket
/// explicitly bound to that interface's local IP. This way it doesn't matter which
/// adapter the OS would have guessed — we cover all of them every tick.
/// </summary>
public sealed class DiscoveryBeacon : IDisposable
{
    public const int BeaconPort = 6825; // separate from the TCP control port (6824)
    private const string BeaconPrefix = "SPIRIT_HERE";
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    private CancellationTokenSource? _cts;
    private Task? _loop;

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _loop = BroadcastLoopAsync(_cts.Token);
    }

    private async Task BroadcastLoopAsync(CancellationToken ct)
    {
        var payload = Encoding.ASCII.GetBytes($"{BeaconPrefix} {TcpServer.Port}");

        while (!ct.IsCancellationRequested)
        {
            foreach (var (localIp, broadcastIp) in GetActiveIPv4Interfaces())
            {
                try
                {
                    using var udp = new UdpClient(new IPEndPoint(localIp, 0));
                    udp.EnableBroadcast = true;
                    var endpoint = new IPEndPoint(broadcastIp, BeaconPort);
                    await udp.SendAsync(payload, payload.Length, endpoint);
                }
                catch (SocketException)
                {
                    // This interface may have gone down between enumeration and send —
                    // skip it this tick, the next tick re-enumerates fresh.
                }
            }

            try
            {
                await Task.Delay(Interval, ct);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Returns (localAddress, directedBroadcastAddress) for every "up" IPv4 interface
    /// that isn't loopback — typically your WiFi adapter and/or Ethernet adapter.
    /// Directed broadcast = (ip | ~subnetMask), e.g. 192.168.100.23/24 -> 192.168.100.255.
    /// </summary>
    private static IEnumerable<(IPAddress local, IPAddress broadcast)> GetActiveIPv4Interfaces()
    {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

            var props = nic.GetIPProperties();
            foreach (var addr in props.UnicastAddresses)
            {
                if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                if (addr.IPv4Mask == null) continue;

                var ipBytes = addr.Address.GetAddressBytes();
                var maskBytes = addr.IPv4Mask.GetAddressBytes();
                var broadcastBytes = new byte[4];
                for (int i = 0; i < 4; i++)
                    broadcastBytes[i] = (byte)(ipBytes[i] | (byte)~maskBytes[i]);

                yield return (addr.Address, new IPAddress(broadcastBytes));
            }
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
