using System.Runtime.InteropServices;
using AkhilShield.Core.Models;

namespace AkhilShield.Core.Security;

public sealed class InputSafetyService
{
    public InputSafetyState Assess(DefenderState defender, ProcessMonitorState processMonitor)
    {
        if (defender.Status == SecurityStatus.Unavailable)
        {
            return new InputSafetyState
            {
                Status = SecurityStatus.Limited,
                Summary = "Defender status unavailable. User-mode app cannot provide kernel keystroke encryption."
            };
        }

        if (defender.RealTimeProtectionEnabled == true && processMonitor.NeedsReviewCount == 0)
        {
            return new InputSafetyState
            {
                Status = SecurityStatus.Protected,
                Summary = "Defender real-time protection is active and no running processes are flagged for review. Keystrokes are never logged."
            };
        }

        if (defender.RealTimeProtectionEnabled != true)
        {
            return new InputSafetyState
            {
                Status = SecurityStatus.Attention,
                Summary = "Microsoft Defender real-time protection is disabled. Enable Defender or use Windows Hello / passkeys."
            };
        }

        return new InputSafetyState
        {
            Status = SecurityStatus.Limited,
            Summary = $"{processMonitor.NeedsReviewCount} process(es) need review. Inspect Process Monitor for unverified background binaries."
        };
    }
}

public sealed class ClipboardPrivacyService
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    public bool ClearClipboardNow()
    {
        if (!OpenClipboard(IntPtr.Zero))
            return false;

        try
        {
            return EmptyClipboard();
        }
        finally
        {
            CloseClipboard();
        }
    }
}
