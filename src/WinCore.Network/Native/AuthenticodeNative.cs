using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Win32.SafeHandles;
using WinCore.Network.Models;

namespace WinCore.Network.Native;

public static class AuthenticodeNative
{
    private static readonly ConcurrentDictionary<string, PublisherInfo> Cache = new(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> PlaceholderValues = new(StringComparer.OrdinalIgnoreCase)
    {
        "todo: <company name>", "<company name>", "n/a", "none", "unknown", ""
    };

    private static readonly HashSet<string> KnownSystemExecutables = new(StringComparer.OrdinalIgnoreCase)
    {
        "system", "system idle process", "registry", "memory compression",
        "svchost.exe", "lsass.exe", "services.exe", "csrss.exe", "wininit.exe",
        "winlogon.exe", "explorer.exe", "dwm.exe", "spoolsv.exe", "searchhost.exe",
        "taskhostw.exe", "sihost.exe", "runtimebroker.exe", "msmpeng.exe",
        "smartscreen.exe", "backgroundtaskhost.exe", "conhost.exe", "ctfmon.exe",
        "dashost.exe", "dllhost.exe", "wmiprvse.exe", "msiexec.exe", "tiworker.exe"
    };

    private static readonly Guid ActionGenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    private const uint WtdUiNone = 2;
    private const uint WtdRevocationNone = 0;
    private const uint WtdChoiceFile = 1;
    private const uint WtdChoiceCatalog = 2;
    private const uint WtdStateActionVerify = 1;
    private const uint WtdStateActionClose = 2;
    private const uint WtdCacheOnlyUrlRetrieval = 0x00000004;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint StructSize;
        public string FilePath;
        public IntPtr FileHandle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustCatalogInfo
    {
        public uint StructSize;
        public uint CatalogVersion;
        public string CatalogFilePath;
        public string MemberTag;
        public string MemberFilePath;
        public IntPtr MemberFile;
        public IntPtr CalculatedFileHash;
        public uint CalculatedFileHashSize;
        public IntPtr CatalogContext;
        public IntPtr CatAdmin;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustData
    {
        public uint StructSize;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UIChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr InfoPtr;
        public uint StateAction;
        public IntPtr StateData;
        public string? UrlReference;
        public uint ProvFlags;
        public uint UIContext;
        public IntPtr SignatureSettings;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CatalogInfo
    {
        public uint StructSize;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string CatalogFile;
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WinTrustData pWVTData);

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CryptCATAdminAcquireContext2(
        out IntPtr phCatAdmin, IntPtr pgSubsystem, string pwszHashAlgorithm, IntPtr pStrongHashPolicy, uint dwFlags);

    [DllImport("wintrust.dll", SetLastError = true)]
    private static extern bool CryptCATAdminReleaseContext(IntPtr hCatAdmin, uint dwFlags);

    [DllImport("wintrust.dll", SetLastError = true)]
    private static extern bool CryptCATAdminCalcHashFromFileHandle2(
        IntPtr hCatAdmin, SafeFileHandle hFile, ref uint pcbHash, byte[]? pbHash, uint dwFlags);

    [DllImport("wintrust.dll", SetLastError = true)]
    private static extern IntPtr CryptCATAdminEnumCatalogFromHash(
        IntPtr hCatAdmin, byte[] pbHash, uint cbHash, uint dwFlags, ref IntPtr phPrevCatInfo);

    [DllImport("wintrust.dll", SetLastError = true)]
    private static extern bool CryptCATAdminReleaseCatalogContext(IntPtr hCatAdmin, IntPtr hCatInfo, uint dwFlags);

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CryptCATCatalogInfoFromContext(IntPtr hCatInfo, ref CatalogInfo psCatInfo, uint dwFlags);

    public static PublisherInfo Inspect(string? filePath, string? processName = null, int pid = -1)
    {
        if (pid is 0 or 4)
        {
            return new PublisherInfo
            {
                Company = "Microsoft Corporation",
                Product = "Microsoft® Windows® Operating System",
                Description = "Windows Kernel / System Process",
                Signer = "Microsoft Windows",
                IsSigned = true,
                VerificationSource = "System"
            };
        }

        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new PublisherInfo
            {
                Company = string.Empty,
                Product = processName ?? string.Empty,
                IsSigned = false,
                VerificationSource = "Unsigned"
            };
        }

        if (Cache.Count > 1500) Cache.Clear();
        return Cache.GetOrAdd(filePath, ComputeInfo);
    }

    private static PublisherInfo ComputeInfo(string filePath)
    {
        string company = string.Empty;
        string product = string.Empty;
        string description = string.Empty;
        string version = string.Empty;

        try
        {
            var fvi = FileVersionInfo.GetVersionInfo(filePath);
            company = CleanValue(fvi.CompanyName);
            product = CleanValue(fvi.ProductName);
            description = CleanValue(fvi.FileDescription);
            version = CleanValue(fvi.FileVersion);
        }
        catch { /* ignore */ }

        // 1. Check embedded Authenticode signature via WinVerifyTrust
        if (VerifyEmbeddedSignature(filePath))
        {
            var signer = ExtractSignerName(filePath);
            return new PublisherInfo
            {
                Company = company,
                Product = product,
                Description = description,
                Version = version,
                Signer = !string.IsNullOrWhiteSpace(signer) ? signer : company,
                IsSigned = true,
                VerificationSource = "Embedded"
            };
        }

        // 2. Check Windows Catalog (.cat) signature (fixes false-unsigned on inbox System32 binaries!)
        var (catOk, catPath) = VerifyCatalogSignature(filePath);
        if (catOk)
        {
            var signer = !string.IsNullOrWhiteSpace(catPath) ? ExtractSignerName(catPath) : string.Empty;
            if (string.IsNullOrWhiteSpace(signer))
                signer = !string.IsNullOrWhiteSpace(company) ? company : "Microsoft Windows";

            return new PublisherInfo
            {
                Company = company,
                Product = product,
                Description = description,
                Version = version,
                Signer = signer,
                IsSigned = true,
                VerificationSource = "Catalog"
            };
        }

        return new PublisherInfo
        {
            Company = company,
            Product = product,
            Description = description,
            Version = version,
            Signer = string.Empty,
            IsSigned = false,
            VerificationSource = "Unsigned"
        };
    }

    private static bool VerifyEmbeddedSignature(string filePath)
    {
        var fileInfo = new WinTrustFileInfo
        {
            StructSize = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
            FilePath = filePath
        };
        IntPtr fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());
        try
        {
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);
            var data = new WinTrustData
            {
                StructSize = (uint)Marshal.SizeOf<WinTrustData>(),
                UIChoice = WtdUiNone,
                RevocationChecks = WtdRevocationNone,
                UnionChoice = WtdChoiceFile,
                InfoPtr = fileInfoPtr,
                StateAction = WtdStateActionVerify,
                ProvFlags = WtdCacheOnlyUrlRetrieval
            };

            var action = ActionGenericVerifyV2;
            int result = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            data.StateAction = WtdStateActionClose;
            WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            return result == 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            Marshal.DestroyStructure<WinTrustFileInfo>(fileInfoPtr);
            Marshal.FreeHGlobal(fileInfoPtr);
        }
    }

    private static (bool Verified, string? CatalogFile) VerifyCatalogSignature(string filePath)
    {
        IntPtr hCatAdmin = IntPtr.Zero;
        IntPtr hCatInfo = IntPtr.Zero;
        try
        {
            if (!CryptCATAdminAcquireContext2(out hCatAdmin, IntPtr.Zero, "SHA256", IntPtr.Zero, 0))
                return (false, null);

            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            uint hashSize = 0;
            CryptCATAdminCalcHashFromFileHandle2(hCatAdmin, fs.SafeFileHandle, ref hashSize, null, 0);
            if (hashSize == 0) return (false, null);

            var hash = new byte[hashSize];
            if (!CryptCATAdminCalcHashFromFileHandle2(hCatAdmin, fs.SafeFileHandle, ref hashSize, hash, 0))
                return (false, null);

            var memberTag = Convert.ToHexString(hash);
            IntPtr hPrevCatInfo = IntPtr.Zero;
            while (true)
            {
                hCatInfo = CryptCATAdminEnumCatalogFromHash(hCatAdmin, hash, hashSize, 0, ref hPrevCatInfo);
                if (hCatInfo == IntPtr.Zero)
                {
                    hPrevCatInfo = IntPtr.Zero;
                    break;
                }

                // CryptCATAdminEnumCatalogFromHash automatically releases the previous handle passed in phPrevCatInfo
                hPrevCatInfo = hCatInfo;

                var catInfo = new CatalogInfo { StructSize = (uint)Marshal.SizeOf<CatalogInfo>() };
                if (!CryptCATCatalogInfoFromContext(hCatInfo, ref catInfo, 0))
                    continue;

                var wtc = new WinTrustCatalogInfo
                {
                    StructSize = (uint)Marshal.SizeOf<WinTrustCatalogInfo>(),
                    CatalogFilePath = catInfo.CatalogFile,
                    MemberTag = memberTag,
                    MemberFilePath = filePath,
                    MemberFile = fs.SafeFileHandle.DangerousGetHandle()
                };

                IntPtr wtcPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustCatalogInfo>());
                try
                {
                    Marshal.StructureToPtr(wtc, wtcPtr, false);
                    var data = new WinTrustData
                    {
                        StructSize = (uint)Marshal.SizeOf<WinTrustData>(),
                        UIChoice = WtdUiNone,
                        RevocationChecks = WtdRevocationNone,
                        UnionChoice = WtdChoiceCatalog,
                        InfoPtr = wtcPtr,
                        StateAction = WtdStateActionVerify,
                        ProvFlags = WtdCacheOnlyUrlRetrieval
                    };
                    var action = ActionGenericVerifyV2;
                    int rc = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
                    data.StateAction = WtdStateActionClose;
                    WinVerifyTrust(IntPtr.Zero, ref action, ref data);
                    if (rc == 0)
                        return (true, catInfo.CatalogFile);
                }
                finally
                {
                    Marshal.DestroyStructure<WinTrustCatalogInfo>(wtcPtr);
                    Marshal.FreeHGlobal(wtcPtr);
                }
            }

            return (false, null);
        }
        catch
        {
            return (false, null);
        }
        finally
        {
            if (hCatInfo != IntPtr.Zero && hCatAdmin != IntPtr.Zero)
                CryptCATAdminReleaseCatalogContext(hCatAdmin, hCatInfo, 0);
            if (hCatAdmin != IntPtr.Zero)
                CryptCATAdminReleaseContext(hCatAdmin, 0);
        }
    }

    private static string ExtractSignerName(string path)
    {
        try
        {
            #pragma warning disable SYSLIB0057
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
            #pragma warning restore SYSLIB0057
            var simple = cert.GetNameInfo(X509NameType.SimpleName, false);
            return CleanValue(simple);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string CleanValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var trimmed = value.Trim();
        return PlaceholderValues.Contains(trimmed) ? string.Empty : trimmed;
    }
}
