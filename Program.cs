using System.Net;
using System.Net.Sockets;

namespace Spirit;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayAppContext());
    }
}

/// <summary>
/// ApplicationContext (not a Form) — keeps this a pure tray app with no window
/// flashing on startup. NotifyIcon is the only UI surface.
/// </summary>
public sealed class TrayAppContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly TcpServer _server;
    private readonly DiscoveryBeacon _beacon;
    private readonly ToolStripMenuItem _statusItem;

    public TrayAppContext()
    {
        _server = new TcpServer();
        _server.ConnectionChanged += OnConnectionChanged;
        _beacon = new DiscoveryBeacon();

        var menu = new ContextMenuStrip();
        _statusItem = new ToolStripMenuItem("Status: waiting for phone...") { Enabled = false };
        var ipItem = new ToolStripMenuItem($"This PC: {GetLocalIPv4()}:{TcpServer.Port}") { Enabled = false };
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitApp());

        menu.Items.Add(_statusItem);
        menu.Items.Add(ipItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _trayIcon = new NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            Text = "Spirit",
            Visible = true,
            ContextMenuStrip = menu
        };

        _server.Start();
        _beacon.Start();
    }

    private void OnConnectionChanged(bool connected)
    {
        // NotifyIcon callbacks can arrive off the UI thread; menu item updates need
        // to be marshaled back, but ToolStripMenuItem.Text set is generally safe here
        // since it's not a Control directly — still, keep this in mind if you add
        // anything Control-based later (use _trayIcon.ContextMenuStrip.Invoke).
        _statusItem.Text = connected ? "Status: connected" : "Status: waiting for phone...";
    }

    private static string GetLocalIPv4()
    {
        foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
        {
            if (ip.AddressFamily == AddressFamily.InterNetwork)
                return ip.ToString();
        }
        return "unknown";
    }

    private void ExitApp()
    {
        _server.Dispose();
        _beacon.Dispose();
        _trayIcon.Visible = false;
        Application.Exit();
    }
}
