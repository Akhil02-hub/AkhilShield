using System.Windows.Forms;
using AkhilShield.Core.Storage;

namespace AkhilShield.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, "Local\\AkhilShield.Desktop.SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("Akhil Shield is already running.", "Akhil Shield", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();

        string appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AkhilShield");
        string dbPath = Path.Combine(appDataDir, "AkhilShield.db");

        using var db = new LocalDatabase(dbPath);
        Application.Run(new MainForm(db));
    }
}
