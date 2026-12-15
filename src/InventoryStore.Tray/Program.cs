using WinForms = System.Windows.Forms;

namespace InventoryStore.Tray;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        WinForms.Application.EnableVisualStyles();
        WinForms.Application.SetCompatibleTextRenderingDefault(false);
        WinForms.Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        using var mutex = new Mutex(true, "InventoryStoreTray-SingleInstance", out var isNew);
        if (!isNew)
        {
            MessageBox.Show(
                T("Inventory Store tray is already running."),
                "Inventory Store", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        WinForms.Application.Run(new TrayApplicationContext());
    }
}
