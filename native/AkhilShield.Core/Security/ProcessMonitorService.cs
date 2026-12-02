using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using AkhilShield.Core.Models;

namespace AkhilShield.Core.Security;

public sealed class ProcessMonitorService
{
    private readonly ConcurrentDictionary<string, FileTrustInfo> _fileCache = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr processHandle, int processInformationClass, ref ProcessBasicInformation processInformation, int processInformationLength, out int returnLength);

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, IntPtr pWVTData);

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public IntPtr Reserved1;
        public IntPtr PebBaseAddress;
        public IntPtr Reserved2_0;
        public IntPtr Reserved2_1;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint cbStruct;
        public IntPtr pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    public List<ProcessEntry> CaptureRunningProcesses(HashSet<string> allowlistedHashes, HashSet<string> allowlistedPaths)
    {
        var results = new List<ProcessEntry>();
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                string? exePath = TryGetExecutablePath(proc.Id);
                int? ppid = TryGetParentPid(proc.Id);
                string? startUtc = null;
                try { startUtc = proc.StartTime.ToUniversalTime().ToString("O"); } catch { }

                FileTrustInfo? trust = null;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    trust = _fileCache.GetOrAdd(exePath, InspectFile);
                }

                bool allowlisted = (trust?.Sha256 != null && allowlistedHashes.Contains(trust.Sha256))
                                || (!string.IsNullOrEmpty(exePath) && allowlistedPaths.Contains(exePath));

                string riskLabel = ClassifyRisk(proc.ProcessName, exePath, trust, allowlisted);

                results.Add(new ProcessEntry
                {
                    Pid = proc.Id,
                    ParentPid = ppid,
                    Name = proc.ProcessName,
                    ExecutablePath = exePath,
                    IsSigned = trust?.IsSigned ?? false,
                    SignatureStatus = trust?.SignatureStatus ?? "Unavailable",
                    Publisher = trust?.Publisher,
                    Sha256 = trust?.Sha256,
                    StartTimeUtc = startUtc,
                    RunningState = "Running",
                    RiskLabel = riskLabel,
                    Allowlisted = allowlisted
                });
            }
            catch
            {
                // Skip transient processes that exit during enumeration
            }
            finally
            {
                proc.Dispose();
            }
        }

        return results
            .OrderByDescending(p => p.RiskLabel == "Detection reported")
            .ThenByDescending(p => p.RiskLabel == "Needs review")
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string ClassifyRisk(string processName, string? exePath, FileTrustInfo? trust, bool allowlisted)
    {
        if (allowlisted) return "Trusted";
        if (string.IsNullOrEmpty(exePath))
        {
            return IsCoreWindowsProcess(processName) ? "Trusted" : "Unknown";
        }

        if (trust != null && trust.IsSigned)
        {
            return "Trusted";
        }

        // Non-alarmist multi-indicator rule: unsigned + user-writable temp/download location => Needs review
        if (IsTempOrDownloadLocation(exePath))
        {
            return "Needs review";
        }

        return "Unknown";
    }

    public FileTrustInfo InspectFile(string filePath)
    {
        string? sha256 = ComputeSha256(filePath);
        var (isSigned, sigStatus, publisher) = VerifyAuthenticode(filePath);
        return new FileTrustInfo(sha256, isSigned, sigStatus, publisher);
    }

    public static (bool IsSigned, string Status, string? Publisher) VerifyAuthenticode(string filePath)
    {
        try
        {
            IntPtr filePtr = Marshal.StringToCoTaskMemUni(filePath);
            try
            {
                var fileInfo = new WinTrustFileInfo
                {
                    cbStruct = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
                    pcwszFilePath = filePtr
                };
                IntPtr pFileInfo = Marshal.AllocCoTaskMem(Marshal.SizeOf<WinTrustFileInfo>());
                Marshal.StructureToPtr(fileInfo, pFileInfo, false);

                try
                {
                    var wtData = new WinTrustData
                    {
                        cbStruct = (uint)Marshal.SizeOf<WinTrustData>(),
                        dwUIChoice = 2, // WTD_UI_NONE
                        fdwRevocationChecks = 0, // WTD_REVOKE_NONE (fast local check)
                        dwUnionChoice = 1, // WTD_CHOICE_FILE
                        pFile = pFileInfo,
                        dwStateAction = 0, // WTD_STATEACTION_IGNORE
                        dwProvFlags = 0x00000080 // WTD_CACHE_ONLY_URL_RETRIEVAL
                    };

                    IntPtr pWtData = Marshal.AllocCoTaskMem(Marshal.SizeOf<WinTrustData>());
                    Marshal.StructureToPtr(wtData, pWtData, false);
                    try
                    {
                        int hr = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, pWtData);
                        if (hr == 0)
                        {
                            string? publisher = ExtractSignerName(filePath);
                            return (true, "Valid Authenticode", publisher);
                        }
                        return (false, hr == unchecked((int)0x800B0100) ? "Unsigned" : $"Untrusted (0x{hr:X8})", null);
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(pWtData);
                    }
                }
                finally
                {
                    Marshal.FreeCoTaskMem(pFileInfo);
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(filePtr);
            }
        }
        catch
        {
            return (false, "Verification error", null);
        }
    }

    private static string? ExtractSignerName(string filePath)
    {
        try
        {
#pragma warning disable SYSLIB0057
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(filePath));
#pragma warning restore SYSLIB0057
            return cert.GetNameInfo(X509NameType.SimpleName, false);
        }
        catch
        {
            return null;
        }
    }

    private static string? ComputeSha256(string filePath)
    {
        try
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            byte[] hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetExecutablePath(int pid)
    {
        IntPtr handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            uint size = (uint)sb.Capacity;
            return QueryFullProcessImageName(handle, 0, sb, ref size) ? sb.ToString() : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static int? TryGetParentPid(int pid)
    {
        IntPtr handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var pbi = new ProcessBasicInformation();
            int status = NtQueryInformationProcess(handle, 0, ref pbi, Marshal.SizeOf<ProcessBasicInformation>(), out _);
            return status == 0 ? pbi.InheritedFromUniqueProcessId.ToInt32() : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static bool IsTempOrDownloadLocation(string path)
    {
        string lower = path.ToLowerInvariant();
        return lower.Contains("\\appdata\\local\\temp\\") ||
               lower.Contains("\\windows\\temp\\") ||
               lower.Contains("\\downloads\\");
    }

    private static bool IsCoreWindowsProcess(string name)
    {
        return name.Equals("System", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Idle", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Registry", StringComparison.OrdinalIgnoreCase)
            || name.Equals("smss", StringComparison.OrdinalIgnoreCase)
            || name.Equals("csrss", StringComparison.OrdinalIgnoreCase);
    }

    public sealed record FileTrustInfo(string? Sha256, bool IsSigned, string SignatureStatus, string? Publisher);
}
