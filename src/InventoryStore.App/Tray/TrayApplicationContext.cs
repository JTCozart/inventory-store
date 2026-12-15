using InventoryStore.App.Services;
using InventoryStore.App.Utilities;
using InventoryStore.Application.Interfaces.Services;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryStore.App.Tray;

public class TrayApplicationContext : ApplicationContext
{
    private static readonly int Port = InventoryStore.App.Utilities.ProxyOptions.EffectiveHttpPort;

    private readonly IServiceProvider _services;
    private readonly CancellationTokenSource _cts;
    private readonly TunnelService _tunnel;
    private readonly NotifyIcon _notifyIcon;
    private readonly SynchronizationContext _uiContext;
    private readonly System.Globalization.CultureInfo _language = System.Globalization.CultureInfo.CurrentUICulture;

    private ToolStripMenuItem _tunnelUrlItem = null!;

    public TrayApplicationContext(IServiceProvider services, CancellationTokenSource cts)
    {
        _services   = services;
        _cts        = cts;
        _tunnel     = services.GetRequiredService<TunnelService>();
        _uiContext  = SynchronizationContext.Current ?? new SynchronizationContext();

        _notifyIcon = CreateNotifyIcon();

        _tunnel.OnStateChanged += OnTunnelStateChanged;
    }

    private NotifyIcon CreateNotifyIcon()
    {
        var localIp = NetworkUtility.GetLocalIpAddress();
        var icon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = $"Inventory Store - {localIp}:{Port}",
            Visible = true,
            ContextMenuStrip = CreateContextMenu(localIp)
        };

        icon.DoubleClick += (_, _) => OpenBrowser();
        return icon;
    }

    private ContextMenuStrip CreateContextMenu(string localIp)
    {
        var menu = new ContextMenuStrip();

        menu.Items.Add(T("Open Inventory Store"), null, (_, _) => OpenBrowser());
        menu.Items.Add(new ToolStripSeparator());

        var networkItem = new ToolStripMenuItem(T("Network: {0}", $"http://{localIp}:{Port}")) { Enabled = false };
        menu.Items.Add(networkItem);

        _tunnelUrlItem = new ToolStripMenuItem(T("Tunnel: not running")) { Enabled = false };
        menu.Items.Add(_tunnelUrlItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(T("Reset Admin Password"), null, (_, _) => ResetAdminPassword());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(T("Exit"), null, (_, _) => ExitApplication());

        return menu;
    }

    private Task OnTunnelStateChanged()
    {
        _uiContext.Post(_ =>
        {
            // The callback runs with the language of whoever changed the tunnel.
            System.Globalization.CultureInfo.CurrentUICulture = _language;
            switch (_tunnel.State)
            {
                case TunnelService.TunnelState.Running:
                    _tunnelUrlItem.Text    = $"Tunnel: {_tunnel.PublicUrl}";
                    _tunnelUrlItem.Enabled = true;
                    _tunnelUrlItem.Click  -= CopyTunnelUrl;
                    _tunnelUrlItem.Click  += CopyTunnelUrl;
                    _notifyIcon.Text = T("Inventory Store - Tunnel active");
                    _notifyIcon.ShowBalloonTip(4000, T("Tunnel Active"),
                        T("Remote access: {0}", _tunnel.PublicUrl), ToolTipIcon.Info);
                    break;
                case TunnelService.TunnelState.Stopped:
                    _tunnelUrlItem.Text    = T("Tunnel: not running");
                    _tunnelUrlItem.Enabled = false;
                    _notifyIcon.Text = $"Inventory Store - {NetworkUtility.GetLocalIpAddress()}:{Port}";
                    break;
                case TunnelService.TunnelState.Downloading:
                    _tunnelUrlItem.Text    = T("Tunnel: downloading cloudflared…");
                    _tunnelUrlItem.Enabled = false;
                    break;
                case TunnelService.TunnelState.Starting:
                    _tunnelUrlItem.Text    = T("Tunnel: starting…");
                    _tunnelUrlItem.Enabled = false;
                    break;
                case TunnelService.TunnelState.Error:
                    _tunnelUrlItem.Text    = T("Tunnel error: {0}", _tunnel.Error);
                    _tunnelUrlItem.Enabled = false;
                    break;
            }
        }, null);

        return Task.CompletedTask;
    }

    private void CopyTunnelUrl(object? sender, EventArgs e)
    {
        if (_tunnel.PublicUrl is not null)
            Clipboard.SetText(_tunnel.PublicUrl);
    }

    private static void OpenBrowser()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = $"http://localhost:{Port}",
                UseShellExecute = true
            });
        }
        catch
        {
            MessageBox.Show(
                T("Could not open browser.") + "\r\n" + T("Local: {0}", $"http://localhost:{Port}") + "\r\n" + T("Network: {0}", $"http://{NetworkUtility.GetLocalIpAddress()}:{Port}"),
                "Inventory Store", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void ResetAdminPassword()
    {
        using var form = new ResetPasswordForm();
        if (form.ShowDialog() != DialogResult.OK) return;

        try
        {
            using var scope = _services.CreateScope();
            var authService = scope.ServiceProvider.GetRequiredService<IUserAuthService>();
            var username = authService.ResetAdminPasswordAsync(form.NewPassword).GetAwaiter().GetResult();

            MessageBox.Show(T("Password for '{0}' has been reset successfully.", username),
                T("Password Reset"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(T("Failed to reset password: {0}", ex.Message),
                T("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ExitApplication()
    {
        _tunnel.OnStateChanged -= OnTunnelStateChanged;

        if (_tunnel.State != TunnelService.TunnelState.Stopped)
            _tunnel.StopAsync(); // synchronous — cancels token, no blocking wait

        _notifyIcon.Visible = false;
        _cts.Cancel();
        System.Windows.Forms.Application.Exit();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tunnel.OnStateChanged -= OnTunnelStateChanged;
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        base.Dispose(disposing);
    }
}
