using System.Runtime.InteropServices;
using AkhilShield.Core.Models;

namespace AkhilShield.Core.Security;

public sealed class ScreenProtectionService
{
    public const uint WDA_NONE = 0x00000000;
    public const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowDisplayAffinity(IntPtr hWnd, out uint pdwAffinity);

    public ScreenProtectionState ApplyToWindow(IntPtr hwnd, bool enable, bool privateWindowOpen = false)
    {
        if (hwnd == IntPtr.Zero)
        {
            return new ScreenProtectionState
            {
                Status = SecurityStatus.Unavailable,
                Active = false,
                Scope = "Akhil Shield windows",
                ApiResult = "Invalid window handle (HWND = 0)",
                PrivateWindowOpen = privateWindowOpen
            };
        }

        uint targetAffinity = enable ? WDA_EXCLUDEFROMCAPTURE : WDA_NONE;
        bool ok = SetWindowDisplayAffinity(hwnd, targetAffinity);
        int lastError = ok ? 0 : Marshal.GetLastWin32Error();

        uint verifiedAffinity = WDA_NONE;
        bool verified = ok && GetWindowDisplayAffinity(hwnd, out verifiedAffinity);

        if (ok && verified && verifiedAffinity == targetAffinity)
        {
            return new ScreenProtectionState
            {
                Status = enable ? SecurityStatus.Protected : SecurityStatus.Limited,
                Active = enable,
                Scope = "Akhil Shield windows",
                ApiResult = enable
                    ? "SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE) verified"
                    : "SetWindowDisplayAffinity(WDA_NONE) verified",
                PrivateWindowOpen = privateWindowOpen
            };
        }

        return new ScreenProtectionState
        {
            Status = SecurityStatus.Attention,
            Active = false,
            Scope = "Akhil Shield windows",
            ApiResult = $"SetWindowDisplayAffinity failed (Win32 error {lastError})",
            PrivateWindowOpen = privateWindowOpen
        };
    }

    public ScreenProtectionState QueryWindow(IntPtr hwnd, bool privateWindowOpen = false)
    {
        if (hwnd == IntPtr.Zero)
        {
            return new ScreenProtectionState
            {
                Status = SecurityStatus.Unavailable,
                Active = false,
                ApiResult = "Window handle unavailable",
                PrivateWindowOpen = privateWindowOpen
            };
        }

        if (GetWindowDisplayAffinity(hwnd, out uint affinity))
        {
            bool active = affinity == WDA_EXCLUDEFROMCAPTURE;
            return new ScreenProtectionState
            {
                Status = active ? SecurityStatus.Protected : SecurityStatus.Limited,
                Active = active,
                Scope = "Akhil Shield windows",
                ApiResult = active ? "Verified: WDA_EXCLUDEFROMCAPTURE (0x11)" : $"Verified: 0x{affinity:X8}",
                PrivateWindowOpen = privateWindowOpen
            };
        }

        int err = Marshal.GetLastWin32Error();
        return new ScreenProtectionState
        {
            Status = SecurityStatus.Unavailable,
            Active = false,
            Scope = "Akhil Shield windows",
            ApiResult = $"GetWindowDisplayAffinity failed (Win32 error {err})",
            PrivateWindowOpen = privateWindowOpen
        };
    }
}
