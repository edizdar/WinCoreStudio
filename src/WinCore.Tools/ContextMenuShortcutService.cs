using System.Runtime.InteropServices;
using Microsoft.Win32;
using WinCore.Shared;

namespace WinCore.Tools;

public sealed class ContextMenuItem
{
    public string Scope { get; set; } = string.Empty; // All Files | Directory | Desktop | Drive
    public string Name { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public string RegistryPath { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}

public sealed class ShortcutItem
{
    public string Name { get; set; } = string.Empty;
    public string ShortcutPath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public bool IsBroken { get; set; }
    public bool IsSelected { get; set; }
}

public sealed class FileAssociationItem
{
    public string Extension { get; set; } = string.Empty;
    public string ProgId { get; set; } = string.Empty;
    public string OpenCommand { get; set; } = string.Empty;
    public bool IsBroken { get; set; }
}

public sealed class FontItem
{
    public string Name { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public bool IsSystem { get; set; }
}

public sealed class ContextMenuShortcutService
{
    public List<ContextMenuItem> ListContextMenuItems()
    {
        var list = new List<ContextMenuItem>();
        var targets = new (string Scope, RegistryHive Hive, string SubKey)[]
        {
            ("All Files (*)", RegistryHive.ClassesRoot, @"*\shell"),
            ("Folder", RegistryHive.ClassesRoot, @"Directory\shell"),
            ("Desktop Background", RegistryHive.ClassesRoot, @"Directory\Background\shell"),
            ("Drive", RegistryHive.ClassesRoot, @"Drive\shell"),
            ("User Files (*)", RegistryHive.CurrentUser, @"Software\Classes\*\shell"),
            ("User Folder", RegistryHive.CurrentUser, @"Software\Classes\Directory\shell")
        };

        foreach (var (scope, hive, subKey) in targets)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using var parent = baseKey.OpenSubKey(subKey, false);
                if (parent is null) continue;

                foreach (var name in parent.GetSubKeyNames())
                {
                    try
                    {
                        using var verb = parent.OpenSubKey(name, false);
                        if (verb is null) continue;
                        using var cmdKey = verb.OpenSubKey("command", false);
                        var cmd = cmdKey?.GetValue("")?.ToString() ?? string.Empty;
                        bool disabled = verb.GetValue("LegacyDisable") != null;
                        var hiveShort = hive == RegistryHive.ClassesRoot ? "HKCR" : "HKCU";
                        list.Add(new ContextMenuItem
                        {
                            Scope = scope,
                            Name = verb.GetValue("MUIVerb")?.ToString() ?? verb.GetValue("")?.ToString() ?? name,
                            Command = cmd,
                            RegistryPath = $@"{hiveShort}\{subKey}\{name}",
                            IsEnabled = !disabled
                        });
                    }
                    catch { }
                }
            }
            catch { }
        }
        return list.OrderBy(i => i.Scope).ThenBy(i => i.Name).ToList();
    }

    public (bool Success, string Message) SetContextMenuEnabled(ContextMenuItem item, bool enabled)
    {
        try
        {
            var isHkcu = item.RegistryPath.StartsWith(@"HKCU\", StringComparison.OrdinalIgnoreCase);
            var hive = isHkcu ? RegistryHive.CurrentUser : RegistryHive.ClassesRoot;
            var subPath = item.RegistryPath[(item.RegistryPath.IndexOf('\\') + 1)..];
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(subPath, writable: true);
            if (key is null)
                return (false, LocalizationService.T("Kayıt defteri anahtarı bulunamadı veya izin yok.", "Registry key not found or access denied."));

            if (enabled) key.DeleteValue("LegacyDisable", throwOnMissingValue: false);
            else key.SetValue("LegacyDisable", string.Empty, RegistryValueKind.String);

            item.IsEnabled = enabled;
            return (true, LocalizationService.T("Bağlam menüsü öğesi güncellendi.", "Context menu item updated."));
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public List<ShortcutItem> ScanShortcuts()
    {
        var list = new List<ShortcutItem>();
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu)
        }.Where(p => !string.IsNullOrWhiteSpace(p) && Directory.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase);

        object? shellObj = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null) return list;
            shellObj = Activator.CreateInstance(shellType);
            if (shellObj is null) return list;
            dynamic shell = shellObj;

            var opts = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var root in roots)
            {
                foreach (var lnk in Directory.EnumerateFiles(root, "*.lnk", opts))
                {
                    object? scObj = null;
                    try
                    {
                        scObj = shell.CreateShortcut(lnk);
                        dynamic sc = scObj;
                        var target = ((string?)sc.TargetPath ?? string.Empty).Trim();
                        bool broken = !string.IsNullOrWhiteSpace(target) && !File.Exists(target) && !Directory.Exists(target);
                        list.Add(new ShortcutItem
                        {
                            Name = Path.GetFileNameWithoutExtension(lnk),
                            ShortcutPath = lnk,
                            TargetPath = target,
                            IsBroken = broken,
                            IsSelected = broken
                        });
                    }
                    catch { }
                    finally
                    {
                        if (scObj is not null && Marshal.IsComObject(scObj))
                            try { Marshal.ReleaseComObject(scObj); } catch { }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Shortcuts", $"Shortcut scan error: {ex.Message}");
        }
        finally
        {
            if (shellObj is not null && Marshal.IsComObject(shellObj))
                try { Marshal.ReleaseComObject(shellObj); } catch { }
        }

        return list.OrderByDescending(s => s.IsBroken).ThenBy(s => s.Name).ToList();
    }

    public List<FileAssociationItem> ListFileAssociations(int maxItems = 400)
    {
        var list = new List<FileAssociationItem>();
        try
        {
            using var hkcr = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, RegistryView.Registry64);
            foreach (var name in hkcr.GetSubKeyNames().Where(n => n.StartsWith('.')).Take(maxItems))
            {
                try
                {
                    using var extKey = hkcr.OpenSubKey(name, false);
                    var progId = extKey?.GetValue("")?.ToString() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(progId)) continue;

                    using var progKey = hkcr.OpenSubKey($@"{progId}\shell\open\command", false);
                    var cmd = progKey?.GetValue("")?.ToString() ?? string.Empty;
                    bool broken = string.IsNullOrWhiteSpace(cmd);
                    if (!broken)
                    {
                        var exe = ExtractFirstToken(cmd);
                        if (!string.IsNullOrWhiteSpace(exe) && exe.Contains('\\') && !exe.Contains('%') && !File.Exists(exe))
                            broken = true;
                    }

                    list.Add(new FileAssociationItem
                    {
                        Extension = name,
                        ProgId = progId,
                        OpenCommand = cmd,
                        IsBroken = broken
                    });
                }
                catch { }
            }
        }
        catch { }
        return list.OrderByDescending(a => a.IsBroken).ThenBy(a => a.Extension).ToList();
    }

    public List<FontItem> ListFonts()
    {
        var list = new List<FontItem>();
        var winFonts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts");
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts", false);
            if (key is null) return list;
            foreach (var name in key.GetValueNames())
            {
                var file = key.GetValue(name)?.ToString() ?? string.Empty;
                var full = Path.IsPathRooted(file) ? file : Path.Combine(winFonts, file);
                long size = 0;
                try { if (File.Exists(full)) size = new FileInfo(full).Length; } catch { }
                list.Add(new FontItem
                {
                    Name = name,
                    FileName = Path.GetFileName(full),
                    FullPath = full,
                    SizeBytes = size,
                    IsSystem = full.StartsWith(winFonts, StringComparison.OrdinalIgnoreCase)
                });
            }
        }
        catch { }
        return list.OrderBy(f => f.Name).ToList();
    }

    private static string ExtractFirstToken(string cmd)
    {
        var s = cmd.Trim();
        if (s.StartsWith('"'))
        {
            int end = s.IndexOf('"', 1);
            return end > 1 ? s[1..end] : s.Trim('"');
        }
        int sp = s.IndexOf(' ');
        return sp > 0 ? s[..sp] : s;
    }
}
