using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WinCore.Cleaner.Models;
using WinCore.Cleaner.Native;
using WinCore.Cleaner.Safety;
using WinCore.Cleaner.Uninstall;
using WinCore.Shared;

namespace WinCore.Cleaner.Quarantine;

public sealed class QuarantineManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string QuarantineRoot { get; }

    public QuarantineManager(string? customRoot = null)
    {
        QuarantineRoot = customRoot ?? AppPaths.QuarantineDir;
    }

    public QuarantineSession CreateSession(string appName, IReadOnlyList<LeftoverItem> items)
    {
        Directory.CreateDirectory(QuarantineRoot);
        string safeApp = SanitizeFileName(appName);
        string sessionId = $"{DateTimeOffset.UtcNow:yyyyMMdd_HHmmss}_{safeApp}_{Guid.NewGuid().ToString("N")[..6]}";
        string sessionDir = Path.Combine(QuarantineRoot, sessionId);
        Directory.CreateDirectory(sessionDir);

        var session = new QuarantineSession
        {
            SessionId = sessionId,
            AppName = appName,
            CreatedAt = DateTimeOffset.UtcNow,
            SessionDirectory = sessionDir
        };

        string zipPath = Path.Combine(sessionDir, "files.zip");
        using (var zipStream = new FileStream(zipPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
        {
            int entryIdx = 0;
            foreach (var item in items)
            {
                if (item.Category == LeftoverCategory.File)
                {
                    BackupSingleFile(item.Path, archive, session, ref entryIdx);
                }
                else if (item.Category == LeftoverCategory.Directory)
                {
                    BackupDirectory(item.Path, archive, session, ref entryIdx);
                }
            }
        }

        foreach (var item in items)
        {
            switch (item.Category)
            {
                case LeftoverCategory.RegistryKey:
                    session.RegistryEntries.AddRange(RegistryExportHelper.ExportKeyAllViews(item.Path));
                    break;

                case LeftoverCategory.RegistryValue:
                case LeftoverCategory.FirewallRule:
                    if (!string.IsNullOrWhiteSpace(item.ValueName))
                    {
                        session.RegistryEntries.AddRange(RegistryExportHelper.ExportKeyAllViews(item.Path, item.ValueName));
                    }
                    break;

                case LeftoverCategory.Service:
                    if (!string.IsNullOrWhiteSpace(item.Path))
                    {
                        string svcRegPath = $@"HKLM\SYSTEM\CurrentControlSet\Services\{item.Path.Trim()}";
                        session.RegistryEntries.AddRange(RegistryExportHelper.ExportKeyAllViews(svcRegPath));
                    }
                    break;

                case LeftoverCategory.EnvironmentPath:
                    {
                        string scope = string.IsNullOrWhiteSpace(item.ValueName) ? @"HKCU\Environment" : item.ValueName;
                        session.RegistryEntries.AddRange(RegistryExportHelper.ExportKeyAllViews(scope, "Path"));
                    }
                    break;

                case LeftoverCategory.ScheduledTask:
                    BackupScheduledTask(item.Path, session);
                    break;
            }
        }

        if (session.RegistryEntries.Count > 0)
        {
            string regJsonPath = Path.Combine(sessionDir, "registry.json");
            File.WriteAllText(regJsonPath, JsonSerializer.Serialize(session.RegistryEntries, JsonOptions));

            string regTextPath = Path.Combine(sessionDir, "registry_backup.reg");
            File.WriteAllText(regTextPath, RegistryExportHelper.GenerateRegFileText(session.RegistryEntries));
        }

        string manifestPath = Path.Combine(sessionDir, "manifest.json");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(session, JsonOptions));

        return session;
    }

    public IReadOnlyList<QuarantineSession> ListSessions()
    {
        var sessions = new List<QuarantineSession>();
        if (!Directory.Exists(QuarantineRoot)) return sessions;

        foreach (string dir in Directory.EnumerateDirectories(QuarantineRoot))
        {
            string manifestPath = Path.Combine(dir, "manifest.json");
            if (!File.Exists(manifestPath)) continue;

            try
            {
                string json = File.ReadAllText(manifestPath);
                var session = JsonSerializer.Deserialize<QuarantineSession>(json, JsonOptions);
                if (session != null)
                {
                    session.SessionDirectory = dir;
                    sessions.Add(session);
                }
            }
            catch (Exception ex)
            {
                StudioLogService.Warn("Quarantine", $"Failed to read manifest ({manifestPath}): {ex.Message}");
            }
        }

        return sessions.OrderByDescending(s => s.CreatedAt).ToList();
    }

    private string? ResolveSafeSessionDir(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId) ||
            sessionId.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) >= 0 ||
            sessionId.Contains(".."))
        {
            return null;
        }
        string root = Path.GetFullPath(QuarantineRoot).TrimEnd(Path.DirectorySeparatorChar);
        string candidate = Path.GetFullPath(Path.Combine(root, sessionId));
        if (!candidate.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return null;
        return candidate;
    }

    public OperationResult RestoreSession(string sessionId)
    {
        var result = new OperationResult();
        string? sessionDir = ResolveSafeSessionDir(sessionId);
        if (sessionDir == null)
        {
            result.Success = false;
            result.Summary = LocalizationService.Format(
                "Geçersiz karantina oturum kimliği: {0}",
                "Invalid quarantine session ID: {0}",
                sessionId);
            result.Errors.Add(result.Summary);
            return result;
        }

        string manifestPath = Path.Combine(sessionDir, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            result.Success = false;
            result.Summary = LocalizationService.Format(
                "Karantina oturumu bulunamadı: {0}",
                "Quarantine session not found: {0}",
                sessionId);
            result.Errors.Add(result.Summary);
            return result;
        }

        QuarantineSession? session;
        try
        {
            session = JsonSerializer.Deserialize<QuarantineSession>(File.ReadAllText(manifestPath), JsonOptions);
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Summary = LocalizationService.Format(
                "Karantina manifest dosyası okunamadı: {0}",
                "Failed to read quarantine manifest: {0}",
                ex.Message);
            result.Errors.Add(result.Summary);
            return result;
        }

        if (session == null)
        {
            result.Success = false;
            result.Summary = LocalizationService.T(
                "Karantina manifest dosyası okunamadı.",
                "Quarantine manifest could not be parsed.");
            result.Errors.Add(result.Summary);
            return result;
        }

        string zipPath = Path.Combine(sessionDir, "files.zip");
        if (File.Exists(zipPath) && session.Files.Count > 0)
        {
            try
            {
                using var archive = ZipFile.OpenRead(zipPath);
                foreach (var fileEntry in session.Files)
                {
                    try
                    {
                        if (fileEntry.IsDirectory)
                        {
                            Directory.CreateDirectory(fileEntry.OriginalPath);
                            result.Outcomes.Add(new ItemExecutionOutcome
                            {
                                Target = fileEntry.OriginalPath,
                                Category = LeftoverCategory.Directory,
                                Succeeded = true,
                                Message = LocalizationService.T("Klasör geri yüklendi.", "Folder restored.")
                            });
                            continue;
                        }

                        if (SafetyGuard.IsProtectedFilePath(fileEntry.OriginalPath))
                        {
                            result.Errors.Add(LocalizationService.Format(
                                "Korumalı sistem yoluna geri yükleme engellendi: {0}",
                                "Restore blocked for protected system path: {0}",
                                fileEntry.OriginalPath));
                            continue;
                        }

                        var zipItem = archive.GetEntry(fileEntry.ArchiveEntryPath);
                        if (zipItem == null)
                        {
                            result.Errors.Add(LocalizationService.Format(
                                "Arşivde dosya bulunamadı: {0}",
                                "File missing from archive: {0}",
                                fileEntry.OriginalPath));
                            continue;
                        }

                        if (!string.IsNullOrWhiteSpace(fileEntry.Sha256))
                        {
                            using var verifyStream = zipItem.Open();
                            string actualHash = Convert.ToHexString(SHA256.HashData(verifyStream));
                            if (!actualHash.Equals(fileEntry.Sha256, StringComparison.OrdinalIgnoreCase))
                            {
                                string msg = LocalizationService.Format(
                                    "SHA256 bütünlük doğrulaması başarısız ({0}).",
                                    "SHA256 integrity check failed ({0}).",
                                    fileEntry.OriginalPath);
                                StudioLogService.Warn("Quarantine", msg);
                                result.Errors.Add(msg);
                                result.Outcomes.Add(new ItemExecutionOutcome
                                {
                                    Target = fileEntry.OriginalPath,
                                    Category = LeftoverCategory.File,
                                    Succeeded = false,
                                    Message = msg
                                });
                                continue;
                            }
                        }

                        string? parent = Path.GetDirectoryName(fileEntry.OriginalPath);
                        if (!string.IsNullOrEmpty(parent))
                            Directory.CreateDirectory(parent);

                        zipItem.ExtractToFile(fileEntry.OriginalPath, overwrite: true);
                        result.Outcomes.Add(new ItemExecutionOutcome
                        {
                            Target = fileEntry.OriginalPath,
                            Category = LeftoverCategory.File,
                            Succeeded = true,
                            Message = LocalizationService.T("Dosya geri yüklendi.", "File restored.")
                        });
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add(LocalizationService.Format(
                            "Dosya geri yüklenemedi ({0}): {1}",
                            "Failed to restore file ({0}): {1}",
                            fileEntry.OriginalPath, ex.Message));
                        result.Outcomes.Add(new ItemExecutionOutcome
                        {
                            Target = fileEntry.OriginalPath,
                            Category = LeftoverCategory.File,
                            Succeeded = false,
                            Message = ex.Message
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                result.Errors.Add(LocalizationService.Format(
                    "Karantina arşivi açılamadı: {0}",
                    "Failed to open quarantine archive: {0}",
                    ex.Message));
            }
        }

        string regJsonPath = Path.Combine(sessionDir, "registry.json");
        List<QuarantinedRegistryKey> regEntries = session.RegistryEntries;
        if (File.Exists(regJsonPath))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<List<QuarantinedRegistryKey>>(File.ReadAllText(regJsonPath), JsonOptions);
                if (loaded != null) regEntries = loaded;
            }
            catch (Exception ex)
            {
                StudioLogService.Warn("Quarantine", $"Failed to parse registry.json ({regJsonPath}): {ex.Message}");
            }
        }

        bool restoredEnvironment = false;
        foreach (var regEntry in regEntries)
        {
            try
            {
                RegistryExportHelper.RestoreKey(regEntry);
                if (regEntry.FullKeyPath.EndsWith(@"\Environment", StringComparison.OrdinalIgnoreCase))
                    restoredEnvironment = true;

                result.Outcomes.Add(new ItemExecutionOutcome
                {
                    Target = regEntry.FullKeyPath,
                    Category = regEntry.WasValueOnly ? LeftoverCategory.RegistryValue : LeftoverCategory.RegistryKey,
                    Succeeded = true,
                    Message = LocalizationService.T("Kayıt defteri geri yüklendi.", "Registry entry restored.")
                });
            }
            catch (Exception ex)
            {
                result.Errors.Add(LocalizationService.Format(
                    "Kayıt defteri geri yüklenemedi ({0}): {1}",
                    "Failed to restore registry entry ({0}): {1}",
                    regEntry.FullKeyPath, ex.Message));
                result.Outcomes.Add(new ItemExecutionOutcome
                {
                    Target = regEntry.FullKeyPath,
                    Category = LeftoverCategory.RegistryKey,
                    Succeeded = false,
                    Message = ex.Message
                });
            }
        }

        if (restoredEnvironment)
        {
            CleanupExecutor.BroadcastEnvironmentChange();
        }

        foreach (var taskEntry in session.ScheduledTasks)
        {
            RestoreScheduledTask(taskEntry, result);
        }

        result.Success = result.Errors.Count == 0;
        result.QuarantineSessionId = sessionId;
        int restoredCount = result.Outcomes.Count(o => o.Succeeded);
        result.Summary = result.Success
            ? LocalizationService.Format(
                "Karantina oturumu başarıyla geri yüklendi ({0} öğe).",
                "Quarantine session restored successfully ({0} items).",
                restoredCount)
            : LocalizationService.Format(
                "Geri yükleme kısmen tamamlandı ({0} hata).",
                "Restore partially completed ({0} errors).",
                result.Errors.Count);
        return result;
    }

    public bool PurgeSession(string sessionId)
    {
        string? sessionDir = ResolveSafeSessionDir(sessionId);
        if (sessionDir == null || !Directory.Exists(sessionDir)) return false;
        Directory.Delete(sessionDir, recursive: true);
        return true;
    }

    private static void BackupScheduledTask(string relativeTaskPath, QuarantineSession session)
    {
        if (string.IsNullOrWhiteSpace(relativeTaskPath)) return;
        try
        {
            string tasksDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "Tasks");
            string cleanRel = relativeTaskPath.TrimStart('\\', '/');
            string fullPath = Path.GetFullPath(Path.Combine(tasksDir, cleanRel));
            if (!fullPath.StartsWith(Path.GetFullPath(tasksDir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return;

            if (File.Exists(fullPath))
            {
                string xml = File.ReadAllText(fullPath, Encoding.UTF8);
                session.ScheduledTasks.Add(new QuarantinedTaskEntry
                {
                    TaskPath = relativeTaskPath,
                    XmlContent = xml
                });
            }
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Quarantine", $"Failed to backup scheduled task ({relativeTaskPath}): {ex.Message}");
            session.Warnings.Add(LocalizationService.Format(
                "Zamanlanmış görev yedeklenemedi ({0}): {1}",
                "Could not back up scheduled task ({0}): {1}",
                relativeTaskPath, ex.Message));
        }
    }

    private static void RestoreScheduledTask(QuarantinedTaskEntry entry, OperationResult result)
    {
        if (string.IsNullOrWhiteSpace(entry.TaskPath) || string.IsNullOrWhiteSpace(entry.XmlContent))
            return;

        string tempXml = Path.Combine(Path.GetTempPath(), $"wincore_task_{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(tempXml, entry.XmlContent, Encoding.Unicode);
            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            psi.ArgumentList.Add("/Create");
            psi.ArgumentList.Add("/TN");
            psi.ArgumentList.Add(entry.TaskPath);
            psi.ArgumentList.Add("/XML");
            psi.ArgumentList.Add(tempXml);
            psi.ArgumentList.Add("/F");

            using var proc = Process.Start(psi);
            if (proc == null)
            {
                throw new InvalidOperationException("schtasks.exe could not be started.");
            }

            if (!proc.WaitForExit(10_000))
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                throw new TimeoutException("schtasks.exe timed out.");
            }

            if (proc.ExitCode == 0)
            {
                result.Outcomes.Add(new ItemExecutionOutcome
                {
                    Target = entry.TaskPath,
                    Category = LeftoverCategory.ScheduledTask,
                    Succeeded = true,
                    Message = LocalizationService.T("Zamanlanmış görev geri yüklendi.", "Scheduled task restored.")
                });
            }
            else
            {
                string msg = LocalizationService.Format(
                    "Zamanlanmış görev geri yüklenemedi ({0}): schtasks çıkış kodu {1}",
                    "Failed to restore scheduled task ({0}): schtasks exit code {1}",
                    entry.TaskPath, proc.ExitCode);
                result.Errors.Add(msg);
                result.Outcomes.Add(new ItemExecutionOutcome
                {
                    Target = entry.TaskPath,
                    Category = LeftoverCategory.ScheduledTask,
                    Succeeded = false,
                    Message = msg
                });
            }
        }
        catch (Exception ex)
        {
            string msg = LocalizationService.Format(
                "Zamanlanmış görev geri yüklenemedi ({0}): {1}",
                "Failed to restore scheduled task ({0}): {1}",
                entry.TaskPath, ex.Message);
            result.Errors.Add(msg);
            result.Outcomes.Add(new ItemExecutionOutcome
            {
                Target = entry.TaskPath,
                Category = LeftoverCategory.ScheduledTask,
                Succeeded = false,
                Message = ex.Message
            });
        }
        finally
        {
            try
            {
                if (File.Exists(tempXml)) File.Delete(tempXml);
            }
            catch (Exception ex)
            {
                StudioLogService.Warn("Quarantine", $"Failed to delete temp task XML: {ex.Message}");
            }
        }
    }

    private static void BackupSingleFile(string path, ZipArchive archive, QuarantineSession session, ref int idx)
    {
        string norm = SafetyGuard.NormalizeFilePath(path);
        if (!File.Exists(norm)) return;

        try
        {
            string entryName = $"f_{idx++}_{Path.GetFileName(norm)}";
            archive.CreateEntryFromFile(norm, entryName, CompressionLevel.Optimal);
            var fi = new FileInfo(norm);
            session.Files.Add(new QuarantinedFileEntry
            {
                OriginalPath = norm,
                ArchiveEntryPath = entryName,
                IsDirectory = false,
                SizeBytes = fi.Length,
                Sha256 = ComputeSha256Safe(norm)
            });
            session.TotalBackedUpBytes += fi.Length;
        }
        catch (Exception ex)
        {
            session.Warnings.Add(LocalizationService.Format(
                "Dosya yedeklenemedi ({0}): {1}",
                "Could not back up file ({0}): {1}",
                norm, ex.Message));
        }
    }

    private static void BackupDirectory(string dirPath, ZipArchive archive, QuarantineSession session, ref int idx)
    {
        string normDir = SafetyGuard.NormalizeFilePath(dirPath);
        if (!Directory.Exists(normDir)) return;

        session.Files.Add(new QuarantinedFileEntry
        {
            OriginalPath = normDir,
            ArchiveEntryPath = string.Empty,
            IsDirectory = true
        });

        try
        {
            var enumOpts = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            foreach (string subDir in Directory.EnumerateDirectories(normDir, "*", enumOpts))
            {
                session.Files.Add(new QuarantinedFileEntry
                {
                    OriginalPath = SafetyGuard.NormalizeFilePath(subDir),
                    ArchiveEntryPath = string.Empty,
                    IsDirectory = true
                });
            }

            foreach (string file in Directory.EnumerateFiles(normDir, "*", enumOpts))
            {
                BackupSingleFile(file, archive, session, ref idx);
            }
        }
        catch (Exception ex)
        {
            session.Warnings.Add(LocalizationService.Format(
                "Klasör yedeklenirken kısmi hata ({0}): {1}",
                "Partial error while backing up folder ({0}): {1}",
                normDir, ex.Message));
        }
    }

    private static string ComputeSha256Safe(string filePath)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            byte[] hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash);
        }
        catch (Exception ex)
        {
            StudioLogService.Warn("Quarantine", $"SHA256 failed for {filePath}: {ex.Message}");
            return string.Empty;
        }
    }

    private static string SanitizeFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new(name.Where(c => !invalid.Contains(c) && c != ' ').Take(24).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "app" : cleaned;
    }
}
