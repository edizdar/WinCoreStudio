using System.Security.Cryptography;

namespace WinCore.Tools;

public sealed class FolderSizeItem
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int FileCount { get; set; }
    public double Percent { get; set; }
    public string SizeText => Shared.ByteFormatter.FormatBytes(SizeBytes);
}

public sealed class FileTypeStat
{
    public string Extension { get; set; } = string.Empty;
    public int FileCount { get; set; }
    public long SizeBytes { get; set; }
    public string SizeText => Shared.ByteFormatter.FormatBytes(SizeBytes);
}

public sealed class LargeFileItem
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime LastModified { get; set; }
    public string SizeText => Shared.ByteFormatter.FormatBytes(SizeBytes);
}

public sealed class DuplicateFileItem
{
    public string GroupHash { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime LastModified { get; set; }
    public bool IsSelected { get; set; }
    public string SizeText => Shared.ByteFormatter.FormatBytes(SizeBytes);
}

public sealed class DiskSpaceReport
{
    public string RootPath { get; set; } = string.Empty;
    public long TotalBytes { get; set; }
    public int TotalFiles { get; set; }
    public List<FolderSizeItem> TopFolders { get; set; } = [];
    public List<FileTypeStat> FileTypes { get; set; } = [];
    public List<LargeFileItem> LargestFiles { get; set; } = [];
}

public sealed class DiskSpaceService
{
    private static readonly EnumerationOptions SafeEnumOpts = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = true
    };

    public async Task<DiskSpaceReport> AnalyzeAsync(string rootPath, int topLargeCount = 100, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var report = new DiskSpaceReport { RootPath = rootPath };
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
                return report;

            var extStats = new Dictionary<string, (int Count, long Bytes)>(StringComparer.OrdinalIgnoreCase);
            var largeFiles = new List<LargeFileItem>(topLargeCount + 16);
            var folders = new List<FolderSizeItem>();
            long totalBytes = 0;
            int totalFiles = 0;

            // Measure immediate subdirectories
            IEnumerable<string> subDirs;
            try { subDirs = Directory.EnumerateDirectories(rootPath); }
            catch { subDirs = []; }

            foreach (var dir in subDirs)
            {
                ct.ThrowIfCancellationRequested();
                long dirBytes = 0;
                int dirFiles = 0;
                try
                {
                    foreach (var file in Directory.EnumerateFiles(dir, "*", SafeEnumOpts))
                    {
                        ct.ThrowIfCancellationRequested();
                        try
                        {
                            var fi = new FileInfo(file);
                            long len = fi.Length;
                            dirBytes += len;
                            dirFiles++;
                            totalBytes += len;
                            totalFiles++;
                            AccumulateExt(extStats, fi.Extension, len);
                            if (len >= 10L * 1024 * 1024 || largeFiles.Count < topLargeCount)
                                largeFiles.Add(new LargeFileItem { Name = fi.Name, FullPath = fi.FullName, SizeBytes = len, LastModified = fi.LastWriteTime });
                        }
                        catch { }
                    }
                }
                catch { }

                folders.Add(new FolderSizeItem
                {
                    Name = Path.GetFileName(dir),
                    Path = dir,
                    SizeBytes = dirBytes,
                    FileCount = dirFiles
                });
            }

            // Root-level files
            try
            {
                long rootFileBytes = 0;
                int rootFileCount = 0;
                foreach (var file in Directory.EnumerateFiles(rootPath, "*", SearchOption.TopDirectoryOnly))
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        var fi = new FileInfo(file);
                        rootFileBytes += fi.Length;
                        rootFileCount++;
                        totalBytes += fi.Length;
                        totalFiles++;
                        AccumulateExt(extStats, fi.Extension, fi.Length);
                        largeFiles.Add(new LargeFileItem { Name = fi.Name, FullPath = fi.FullName, SizeBytes = fi.Length, LastModified = fi.LastWriteTime });
                    }
                    catch { }
                }
                if (rootFileCount > 0)
                {
                    folders.Add(new FolderSizeItem
                    {
                        Name = "(Root Files)",
                        Path = rootPath,
                        SizeBytes = rootFileBytes,
                        FileCount = rootFileCount
                    });
                }
            }
            catch { }

            report.TotalBytes = totalBytes;
            report.TotalFiles = totalFiles;
            foreach (var f in folders)
                f.Percent = totalBytes > 0 ? Math.Round(f.SizeBytes * 100.0 / totalBytes, 1) : 0;

            report.TopFolders = folders.OrderByDescending(f => f.SizeBytes).Take(100).ToList();
            report.FileTypes = extStats
                .Select(kv => new FileTypeStat { Extension = kv.Key, FileCount = kv.Value.Count, SizeBytes = kv.Value.Bytes })
                .OrderByDescending(s => s.SizeBytes)
                .Take(40)
                .ToList();
            report.LargestFiles = largeFiles.OrderByDescending(f => f.SizeBytes).Take(topLargeCount).ToList();
            return report;
        }, ct).ConfigureAwait(false);
    }

    public async Task<List<DuplicateFileItem>> FindDuplicatesAsync(
        string rootPath, long minSizeBytes = 1024 * 100, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var results = new List<DuplicateFileItem>();
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
                return results;

            // Stage 1: Group by file size
            var bySize = new Dictionary<long, List<FileInfo>>();
            foreach (var file in Directory.EnumerateFiles(rootPath, "*", SafeEnumOpts))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var fi = new FileInfo(file);
                    if (fi.Length < minSizeBytes) continue;
                    if (!bySize.TryGetValue(fi.Length, out var list))
                        bySize[fi.Length] = list = [];
                    list.Add(fi);
                }
                catch { }
            }

            // Stage 2: Partial hash (first 64 KB) for size collisions
            foreach (var group in bySize.Values.Where(g => g.Count > 1))
            {
                ct.ThrowIfCancellationRequested();
                var byPartial = new Dictionary<string, List<FileInfo>>(StringComparer.Ordinal);
                foreach (var fi in group)
                {
                    var ph = ComputePartialHash(fi.FullName);
                    if (string.IsNullOrEmpty(ph)) continue;
                    if (!byPartial.TryGetValue(ph, out var pList))
                        byPartial[ph] = pList = [];
                    pList.Add(fi);
                }

                // Stage 3: Full SHA-256 hash
                foreach (var pGroup in byPartial.Values.Where(g => g.Count > 1))
                {
                    ct.ThrowIfCancellationRequested();
                    var byFull = new Dictionary<string, List<FileInfo>>(StringComparer.Ordinal);
                    foreach (var fi in pGroup)
                    {
                        var fh = ComputeFullHash(fi.FullName);
                        if (string.IsNullOrEmpty(fh)) continue;
                        if (!byFull.TryGetValue(fh, out var fList))
                            byFull[fh] = fList = [];
                        fList.Add(fi);
                    }

                    foreach (var (hash, dupes) in byFull.Where(kv => kv.Value.Count > 1))
                    {
                        var ordered = dupes.OrderBy(d => d.LastWriteTime).ToList();
                        for (int i = 0; i < ordered.Count; i++)
                        {
                            var fi = ordered[i];
                            results.Add(new DuplicateFileItem
                            {
                                GroupHash = hash[..12],
                                FileName = fi.Name,
                                FullPath = fi.FullName,
                                SizeBytes = fi.Length,
                                LastModified = fi.LastWriteTime,
                                IsSelected = i > 0 // Keep oldest unselected by default
                            });
                        }
                    }
                }
            }

            return results.OrderByDescending(d => d.SizeBytes).ThenBy(d => d.GroupHash).ToList();
        }, ct).ConfigureAwait(false);
    }

    private static void AccumulateExt(Dictionary<string, (int Count, long Bytes)> map, string ext, long len)
    {
        var key = string.IsNullOrWhiteSpace(ext) ? "(no ext)" : ext.ToLowerInvariant();
        if (map.TryGetValue(key, out var cur))
            map[key] = (cur.Count + 1, cur.Bytes + len);
        else
            map[key] = (1, len);
    }

    private static string ComputePartialHash(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buf = new byte[Math.Min(65536, (int)Math.Min(fs.Length, 65536))];
            int read = fs.Read(buf, 0, buf.Length);
            return Convert.ToHexString(SHA256.HashData(buf.AsSpan(0, read)));
        }
        catch { return string.Empty; }
    }

    private static string ComputeFullHash(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return Convert.ToHexString(SHA256.HashData(fs));
        }
        catch { return string.Empty; }
    }
}
