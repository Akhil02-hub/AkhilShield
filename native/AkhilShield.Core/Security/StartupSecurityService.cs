using AkhilShield.Core.Models;
using Microsoft.Win32;

namespace AkhilShield.Core.Security;

public sealed class StartupSecurityService
{
    private const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedRunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public List<StartupEntry> GetStartupItems()
    {
        var list = new List<StartupEntry>();

        ReadRunKey(Registry.CurrentUser, "HKCU\\Run", canDisable: true, list);
        ReadRunKey(Registry.LocalMachine, "HKLM\\Run", canDisable: false, list);
        ReadStartupFolder(list);

        return list.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public bool DisableUserStartupItem(string id, string location, string name)
    {
        if (location != "HKCU\\Run" || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        // Use Windows StartupApproved\Run instead of deleting the Run registry entry
        using var approvedKey = Registry.CurrentUser.CreateSubKey(StartupApprovedRunSubKey, writable: true);
        if (approvedKey == null) return false;

        // 12-byte StartupApproved disabled marker (0x03 followed by zeros)
        byte[] disabledMarker = new byte[12];
        disabledMarker[0] = 0x03;
        approvedKey.SetValue(name, disabledMarker, RegistryValueKind.Binary);
        return true;
    }

    private static void ReadRunKey(RegistryKey root, string label, bool canDisable, List<StartupEntry> target)
    {
        try
        {
            using var runKey = root.OpenSubKey(RunSubKey, writable: false);
            if (runKey == null) return;

            using var approvedKey = root.OpenSubKey(StartupApprovedRunSubKey, writable: false);

            foreach (string valueName in runKey.GetValueNames())
            {
                string rawCmd = runKey.GetValue(valueName)?.ToString() ?? string.Empty;
                string? exePath = ExtractExecutablePath(rawCmd);
                bool enabled = IsStartupApprovedEnabled(approvedKey, valueName);
                string? publisher = (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                    ? ProcessMonitorService.VerifyAuthenticode(exePath).Publisher
                    : null;

                target.Add(new StartupEntry
                {
                    Id = $"{label}:{valueName}",
                    Name = valueName,
                    Publisher = publisher,
                    FilePath = exePath ?? rawCmd,
                    Location = label,
                    Enabled = enabled,
                    CanDisable = canDisable
                });
            }
        }
        catch
        {
            // Ignore unreadable registry hives
        }
    }

    private static void ReadStartupFolder(List<StartupEntry> target)
    {
        try
        {
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if (!Directory.Exists(folder)) return;

            foreach (string file in Directory.GetFiles(folder))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (name.Equals("desktop", StringComparison.OrdinalIgnoreCase)) continue;

                target.Add(new StartupEntry
                {
                    Id = $"StartupFolder:{Path.GetFileName(file)}",
                    Name = name,
                    Publisher = null,
                    FilePath = file,
                    Location = "User Startup Folder",
                    Enabled = true,
                    CanDisable = false
                });
            }
        }
        catch
        {
            // Ignore folder access errors
        }
    }

    private static bool IsStartupApprovedEnabled(RegistryKey? approvedKey, string name)
    {
        if (approvedKey == null) return true;
        if (approvedKey.GetValue(name) is byte[] bytes && bytes.Length > 0)
        {
            // Windows StartupApproved: 0x02 / 0x06 = enabled, 0x03 / 0x07 = disabled
            return (bytes[0] & 0x01) == 0;
        }
        return true;
    }

    private static string? ExtractExecutablePath(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        string trimmed = command.Trim();
        if (trimmed.StartsWith('"'))
        {
            int end = trimmed.IndexOf('"', 1);
            return end > 1 ? trimmed[1..end] : trimmed;
        }
        int space = trimmed.IndexOf(' ');
        return space > 0 ? trimmed[..space] : trimmed;
    }
}
