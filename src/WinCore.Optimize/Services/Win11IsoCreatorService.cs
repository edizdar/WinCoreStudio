using System.Text.Json;
using WinCore.Optimize.Models;
using WinCore.Shared;

namespace WinCore.Optimize.Services;

public sealed class Win11IsoCreatorService
{
    public async Task<(bool Success, List<Win11EditionInfo> Editions, string Error)> InspectIsoAsync(
        string isoPath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(isoPath) || !File.Exists(isoPath))
            return (false, [], LocalizationService.T("ISO dosyası bulunamadı.", "ISO file not found."));

        var safeIso = isoPath.Replace("'", "''");
        var script = $$"""
            $img = Mount-DiskImage -ImagePath '{{safeIso}}' -PassThru -ErrorAction Stop
            try {
                Start-Sleep -Milliseconds 600
                $letter = ($img | Get-Volume).DriveLetter
                if (-not $letter) { throw 'Could not resolve mounted ISO drive letter.' }
                $wim = "${letter}:\sources\install.wim"
                if (-not (Test-Path $wim)) { $wim = "${letter}:\sources\install.esd" }
                if (-not (Test-Path $wim)) { throw 'Neither install.wim nor install.esd found in ISO.' }
                $eds = Get-WindowsImage -ImagePath $wim | ForEach-Object {
                    [pscustomobject]@{
                        Index = [int]$_.ImageIndex
                        Name = "$($_.ImageName)"
                        EditionId = "$($_.ImageName)"
                        SizeBytes = [long]$_.ImageSize
                    }
                }
                $eds | ConvertTo-Json -Compress
            } finally {
                Dismount-DiskImage -ImagePath '{{safeIso}}' -ErrorAction SilentlyContinue | Out-Null
            }
            """;

        var res = await PowerShellRunner.RunScriptAsync(script, 60_000, null, ct).ConfigureAwait(false);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
            return (false, [], string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError);

        try
        {
            var idx = res.StandardOutput.IndexOfAny(['[', '{']);
            if (idx < 0) return (false, [], "No editions found.");
            using var doc = JsonDocument.Parse(res.StandardOutput[idx..]);
            var list = new List<Win11EditionInfo>();
            var items = doc.RootElement.ValueKind == JsonValueKind.Array
                ? doc.RootElement.EnumerateArray().ToList()
                : [doc.RootElement];

            foreach (var el in items)
            {
                list.Add(new Win11EditionInfo
                {
                    Index = el.GetProperty("Index").GetInt32(),
                    Name = el.GetProperty("Name").GetString() ?? "",
                    EditionId = el.GetProperty("EditionId").GetString() ?? "",
                    SizeBytes = el.GetProperty("SizeBytes").GetInt64()
                });
            }
            return (list.Count > 0, list, list.Count > 0 ? "" : "No Windows 11 editions found.");
        }
        catch (Exception ex)
        {
            return (false, [], ex.Message);
        }
    }

    public async Task<(bool Success, string WorkDir, string Message)> PrepareWorkingDirectoryAsync(
        Win11IsoBuildOptions options, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var workDir = Path.Combine(Path.GetTempPath(), $"WinCore_Win11ISO_{DateTime.Now:yyyyMMdd_HHmmss}");
        var isoContents = Path.Combine(workDir, "iso_contents");
        Directory.CreateDirectory(isoContents);

        var safeIso = options.SourceIsoPath.Replace("'", "''");
        var safeDst = isoContents.Replace("'", "''");
        var safeWork = workDir.Replace("'", "''");
        var safeAutounattend = AppPaths.AutounattendPath.Replace("'", "''");
        var injectFlag = options.InjectHostDrivers ? "$true" : "$false";

        var script = $$"""
            $dstPath = '{{safeDst}}'
            $workPath = '{{safeWork}}'
            $img = Mount-DiskImage -ImagePath '{{safeIso}}' -PassThru -ErrorAction Stop
            try {
                Start-Sleep -Milliseconds 600
                $letter = ($img | Get-Volume).DriveLetter
                if (-not $letter) { throw 'Could not resolve mounted ISO drive letter.' }
                Write-Output "Copying ISO contents from ${letter}:\ ..."
                robocopy "${letter}:\" "$dstPath" /E /NFL /NDL /NJH /NJS /NC /NS | Out-Null
                if ($LASTEXITCODE -ge 8) { throw "Robocopy failed with exit code $LASTEXITCODE" }
            } finally {
                Dismount-DiskImage -ImagePath '{{safeIso}}' -ErrorAction SilentlyContinue | Out-Null
            }

            Get-ChildItem -Path $dstPath -Recurse -Force | ForEach-Object { $_.Attributes = 'Normal' } -ErrorAction SilentlyContinue

            $eiCfg = "[Channel]`r`nRetail`r`n[VL]`r`n0`r`n"
            Set-Content -Path (Join-Path $dstPath 'sources\ei.cfg') -Value $eiCfg -Encoding ASCII
            Remove-Item -Path (Join-Path $dstPath 'sources\PID.txt') -Force -ErrorAction SilentlyContinue

            if (Test-Path '{{safeAutounattend}}') {
                $xml = Get-Content -Path '{{safeAutounattend}}' -Raw -Encoding UTF8
                $xml = $xml -replace '<Value>\d+</Value>(\s*</MetaData>)', '<Value>{{options.EditionIndex}}</Value>$1'
                Set-Content -Path (Join-Path $dstPath 'autounattend.xml') -Value $xml -Encoding UTF8
            }

            if ({{injectFlag}}) {
                $wimPath = Join-Path $dstPath 'sources\install.wim'
                if (Test-Path $wimPath) {
                    $drvDir = Join-Path $workPath 'drivers'
                    $mntDir = Join-Path $workPath 'mount'
                    New-Item -ItemType Directory -Path $drvDir, $mntDir -Force | Out-Null
                    Write-Output 'Exporting current system drivers...'
                    dism /Online /Export-Driver /Destination:"$drvDir" | Out-Null
                    Write-Output 'Mounting install.wim for driver injection...'
                    Mount-WindowsImage -ImagePath $wimPath -Index {{options.EditionIndex}} -Path $mntDir | Out-Null
                    try {
                        Add-WindowsDriver -Path $mntDir -Driver $drvDir -Recurse -ErrorAction Continue | Out-Null
                    } finally {
                        Dismount-WindowsImage -Path $mntDir -Save | Out-Null
                    }
                }
            }
            Write-Output 'ISO working directory prepared successfully.'
            """;

        var res = await PowerShellRunner.RunScriptAsync(script, 600_000, progress, ct).ConfigureAwait(false);
        return (res.Success, workDir, res.Success ? isoContents : (string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError));
    }

    public async Task<ProcessExecutionResult> BuildBootableIsoAsync(
        string isoContentsDir, string outputIsoPath, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var safeContents = isoContentsDir.Replace("'", "''");
        var safeOut = outputIsoPath.Replace("'", "''");
        var script = $$"""
            $srcDir = '{{safeContents}}'
            $outIso = '{{safeOut}}'
            $oscdimg = Get-Command oscdimg.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
            if (-not $oscdimg) {
                $candidates = @(
                    'C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\amd64\Oscdimg\oscdimg.exe',
                    "$env:LOCALAPPDATA\Microsoft\WinGet\Links\oscdimg.exe"
                )
                $oscdimg = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
            }
            if (-not $oscdimg) {
                Write-Output 'Installing Microsoft.OSCDIMG via WinGet...'
                winget install --id Microsoft.OSCDIMG --exact --silent --accept-source-agreements --accept-package-agreements | Out-Null
                $oscdimg = Get-Command oscdimg.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
                if (-not $oscdimg) { $oscdimg = "$env:LOCALAPPDATA\Microsoft\WinGet\Links\oscdimg.exe" }
            }
            if (-not (Test-Path $oscdimg)) { throw 'oscdimg.exe not found. Please install Windows ADK or Microsoft.OSCDIMG.' }
            $bootData = "2#p0,e,b`"$srcDir\boot\etfsboot.com`"#pEF,e,b`"$srcDir\efi\microsoft\boot\efisys.bin`""
            & $oscdimg -m -o -u2 -udfver102 -bootdata:$bootData -l"WINCORE_WIN11" "$srcDir" "$outIso"
            if ($LASTEXITCODE -ne 0) { throw "oscdimg exited with code $LASTEXITCODE" }
            Write-Output "Bootable ISO created: $outIso"
            """;
        return await PowerShellRunner.RunScriptAsync(script, 600_000, progress, ct).ConfigureAwait(false);
    }

    public async Task<List<UsbDiskInfo>> ListUsbDisksAsync(CancellationToken ct = default)
    {
        var script = "Get-Disk | Where-Object { $_.BusType -eq 'USB' } | Select-Object @{n='DiskNumber';e={[int]$_.Number}}, FriendlyName, @{n='SizeBytes';e={[long]$_.Size}} | ConvertTo-Json -Compress";
        var res = await PowerShellRunner.RunScriptAsync(script, 15_000, null, ct).ConfigureAwait(false);
        var list = new List<UsbDiskInfo>();
        if (string.IsNullOrWhiteSpace(res.StandardOutput)) return list;
        try
        {
            var idx = res.StandardOutput.IndexOfAny(['[', '{']);
            if (idx < 0) return list;
            using var doc = JsonDocument.Parse(res.StandardOutput[idx..]);
            var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
            foreach (var el in items)
            {
                list.Add(new UsbDiskInfo
                {
                    DiskNumber = el.GetProperty("DiskNumber").GetInt32(),
                    FriendlyName = el.GetProperty("FriendlyName").GetString() ?? "USB",
                    SizeBytes = el.GetProperty("SizeBytes").GetInt64()
                });
            }
        }
        catch { }
        return list;
    }

    public async Task<ProcessExecutionResult> WriteBootableUsbAsync(
        string isoContentsDir, int diskNumber, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var safeContents = isoContentsDir.Replace("'", "''");
        var script = $$"""
            $srcDir = '{{safeContents}}'
            $targetDisk = Get-Disk -Number {{diskNumber}} -ErrorAction Stop
            if ($targetDisk.BusType -ne 'USB' -or $targetDisk.IsSystem -or $targetDisk.IsBoot) {
                throw "Refusing to wipe non-USB or system/boot disk #$($targetDisk.Number) ($($targetDisk.FriendlyName))."
            }
            Clear-Disk -Number {{diskNumber}} -RemoveData -RemoveOEM -Confirm:$false -ErrorAction Stop
            Initialize-Disk -Number {{diskNumber}} -PartitionStyle GPT -ErrorAction Stop
            $part = New-Partition -DiskNumber {{diskNumber}} -Size 32GB -AssignDriveLetter -ErrorAction SilentlyContinue
            if (-not $part) { $part = New-Partition -DiskNumber {{diskNumber}} -UseMaximumSize -AssignDriveLetter -ErrorAction Stop }
            Format-Volume -Partition $part -FileSystem FAT32 -NewFileSystemLabel 'WIN11_CORE' -Confirm:$false | Out-Null
            $dl = $part.DriveLetter
            Write-Output "Copying files to USB (${dl}:\)..."
            robocopy "$srcDir" "${dl}:\" /E /XF install.wim /NFL /NDL /NJH /NJS /NC /NS | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Robocopy failed with exit code $LASTEXITCODE" }
            $wim = Join-Path $srcDir 'sources\install.wim'
            if (Test-Path $wim) {
                $sizeMB = (Get-Item $wim).Length / 1MB
                if ($sizeMB -gt 3800) {
                    Write-Output 'Splitting install.wim for FAT32 compatibility...'
                    Split-WindowsImage -ImagePath $wim -SplitImagePath "${dl}:\sources\install.swm" -FileSize 3800 | Out-Null
                } else {
                    Copy-Item $wim "${dl}:\sources\install.wim" -Force
                }
            }
            Write-Output "Bootable USB created on ${dl}:\"
            """;
        return await PowerShellRunner.RunScriptAsync(script, 600_000, progress, ct).ConfigureAwait(false);
    }
}
