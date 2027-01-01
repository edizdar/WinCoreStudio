using WinCore.Shared;

namespace WinCore.Optimize.Services;

public enum WindowsUpdateProfile
{
    Default,
    SecurityRecommended,
    Disabled
}

public sealed class WindowsUpdateProfileService
{
    public Task<ProcessExecutionResult> ApplyProfileAsync(
        WindowsUpdateProfile profile, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        StudioLogService.Command("Updates", $"Applying Windows Update profile: {profile}");
        var msgSecurity = LocalizationService.T(
            "Güvenlik (Önerilen) güncelleme profili uygulandı (365 gün özellik / 4 gün kalite erteleme, sürücüler hariç).",
            "Security (Recommended) update profile applied (365d Feature / 4d Quality deferral, drivers excluded).").Replace("'", "''");
        var msgDefault = LocalizationService.T(
            "Varsayılan Windows Update ayarları geri yüklendi (yalnız WinCore Studio değerleri temizlendi).",
            "Default Windows Update settings restored (only WinCore Studio values were removed).").Replace("'", "''");
        var msgDisabled = LocalizationService.T(
            "Windows Update hizmetleri ve ilkeleri devre dışı bırakıldı (BITS korundu).",
            "Windows Update services and policies disabled (BITS preserved).").Replace("'", "''");

        var script = profile switch
        {
            WindowsUpdateProfile.SecurityRecommended => $$"""
                $wu = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
                $au = "$wu\AU"
                if (-not (Test-Path -LiteralPath $wu)) { New-Item -Path $wu -Force | Out-Null }
                if (-not (Test-Path -LiteralPath $au)) { New-Item -Path $au -Force | Out-Null }
                Set-ItemProperty -LiteralPath $wu -Name 'ExcludeWUDriversInQualityUpdate' -Value 1 -Type DWord
                Set-ItemProperty -LiteralPath $wu -Name 'DeferFeatureUpdates' -Value 1 -Type DWord
                Set-ItemProperty -LiteralPath $wu -Name 'DeferFeatureUpdatesPeriodInDays' -Value 365 -Type DWord
                Set-ItemProperty -LiteralPath $wu -Name 'DeferQualityUpdates' -Value 1 -Type DWord
                Set-ItemProperty -LiteralPath $wu -Name 'DeferQualityUpdatesPeriodInDays' -Value 4 -Type DWord
                Set-ItemProperty -LiteralPath $au -Name 'NoAutoUpdate' -Value 0 -Type DWord
                Set-ItemProperty -LiteralPath $au -Name 'AUOptions' -Value 3 -Type DWord
                Set-Service -Name wuauserv,UsoSvc -StartupType Manual -ErrorAction SilentlyContinue
                Write-Output '{{msgSecurity}}'
                """,
            WindowsUpdateProfile.Default => $$"""
                $wu = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
                $au = "$wu\AU"
                $wuValues = @(
                    'ExcludeWUDriversInQualityUpdate',
                    'DeferFeatureUpdates',
                    'DeferFeatureUpdatesPeriodInDays',
                    'DeferQualityUpdates',
                    'DeferQualityUpdatesPeriodInDays'
                )
                $auValues = @('NoAutoUpdate', 'AUOptions')
                if (Test-Path -LiteralPath $wu) {
                    foreach ($v in $wuValues) {
                        Remove-ItemProperty -LiteralPath $wu -Name $v -ErrorAction SilentlyContinue
                    }
                }
                if (Test-Path -LiteralPath $au) {
                    foreach ($v in $auValues) {
                        Remove-ItemProperty -LiteralPath $au -Name $v -ErrorAction SilentlyContinue
                    }
                    $auItem = Get-Item -LiteralPath $au -ErrorAction SilentlyContinue
                    if ($auItem -and $auItem.ValueCount -eq 0 -and $auItem.SubKeyCount -eq 0) {
                        Remove-Item -LiteralPath $au -Force -ErrorAction SilentlyContinue
                    }
                }
                if (Test-Path -LiteralPath $wu) {
                    $wuItem = Get-Item -LiteralPath $wu -ErrorAction SilentlyContinue
                    if ($wuItem -and $wuItem.ValueCount -eq 0 -and $wuItem.SubKeyCount -eq 0) {
                        Remove-Item -LiteralPath $wu -Force -ErrorAction SilentlyContinue
                    }
                }
                Set-ItemProperty -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Services\WaaSMedicSvc' -Name 'Start' -Value 3 -Type DWord -ErrorAction SilentlyContinue
                Set-Service -Name wuauserv,UsoSvc -StartupType Manual -ErrorAction SilentlyContinue
                Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\*' -ErrorAction SilentlyContinue | Enable-ScheduledTask -ErrorAction SilentlyContinue | Out-Null
                Write-Output '{{msgDefault}}'
                """,
            WindowsUpdateProfile.Disabled => $$"""
                $au = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'
                if (-not (Test-Path -LiteralPath $au)) { New-Item -Path $au -Force | Out-Null }
                Set-ItemProperty -LiteralPath $au -Name 'NoAutoUpdate' -Value 1 -Type DWord
                Set-ItemProperty -LiteralPath $au -Name 'AUOptions' -Value 1 -Type DWord
                Stop-Service -Name wuauserv,UsoSvc -Force -ErrorAction SilentlyContinue
                Set-Service -Name wuauserv,UsoSvc -StartupType Disabled -ErrorAction SilentlyContinue
                Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\*' -ErrorAction SilentlyContinue | Disable-ScheduledTask -ErrorAction SilentlyContinue | Out-Null
                Write-Output '{{msgDisabled}}'
                """,
            _ => "Write-Output 'No-op'"
        };

        return PowerShellRunner.RunScriptAsync(script, 45_000, progress, ct);
    }
}
