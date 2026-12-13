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
        var script = profile switch
        {
            WindowsUpdateProfile.SecurityRecommended => """
                $wu = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
                $au = "$wu\AU"
                if (-not (Test-Path $wu)) { New-Item -Path $wu -Force | Out-Null }
                if (-not (Test-Path $au)) { New-Item -Path $au -Force | Out-Null }
                Set-ItemProperty -Path $wu -Name 'ExcludeWUDriversInQualityUpdate' -Value 1 -Type DWord
                Set-ItemProperty -Path $wu -Name 'DeferFeatureUpdates' -Value 1 -Type DWord
                Set-ItemProperty -Path $wu -Name 'DeferFeatureUpdatesPeriodInDays' -Value 365 -Type DWord
                Set-ItemProperty -Path $wu -Name 'DeferQualityUpdates' -Value 1 -Type DWord
                Set-ItemProperty -Path $wu -Name 'DeferQualityUpdatesPeriodInDays' -Value 4 -Type DWord
                Set-ItemProperty -Path $au -Name 'NoAutoUpdate' -Value 0 -Type DWord
                Set-ItemProperty -Path $au -Name 'AUOptions' -Value 3 -Type DWord
                Set-Service -Name BITS,wuauserv,UsoSvc -StartupType Manual -ErrorAction SilentlyContinue
                Write-Output 'Security (Recommended) update profile applied (365d Feature / 4d Quality deferral, drivers excluded).'
                """,
            WindowsUpdateProfile.Default => """
                $wu = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
                if (Test-Path $wu) { Remove-Item -Path $wu -Recurse -Force -ErrorAction SilentlyContinue }
                Set-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Services\WaaSMedicSvc' -Name 'Start' -Value 3 -Type DWord -ErrorAction SilentlyContinue
                Set-Service -Name BITS,wuauserv,UsoSvc -StartupType Manual -ErrorAction SilentlyContinue
                Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\*' -ErrorAction SilentlyContinue | Enable-ScheduledTask -ErrorAction SilentlyContinue | Out-Null
                Write-Output 'Default Windows Update settings restored.'
                """,
            WindowsUpdateProfile.Disabled => """
                $au = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'
                if (-not (Test-Path $au)) { New-Item -Path $au -Force | Out-Null }
                Set-ItemProperty -Path $au -Name 'NoAutoUpdate' -Value 1 -Type DWord
                Set-ItemProperty -Path $au -Name 'AUOptions' -Value 1 -Type DWord
                Stop-Service BITS,wuauserv,UsoSvc -Force -ErrorAction SilentlyContinue
                Set-Service BITS,wuauserv,UsoSvc -StartupType Disabled -ErrorAction SilentlyContinue
                Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\*' -ErrorAction SilentlyContinue | Disable-ScheduledTask -ErrorAction SilentlyContinue | Out-Null
                Write-Output 'Windows Update services and policies disabled.'
                """,
            _ => "Write-Output 'No-op'"
        };

        return PowerShellRunner.RunScriptAsync(script, 45_000, progress, ct);
    }
}
