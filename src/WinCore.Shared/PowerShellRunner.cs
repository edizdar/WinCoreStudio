using System.Text;

namespace WinCore.Shared;

public static class PowerShellRunner
{
    private const int MaxEncodedArgsLength = 30_000;

    public static string WindowsPowerShellPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");

    public static async Task<ProcessExecutionResult> RunScriptAsync(
        string script,
        int timeoutMs = 60_000,
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default)
    {
        var wrapped =
            "$ErrorActionPreference = 'Continue'\n" +
            "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8\n" +
            "$OutputEncoding = [System.Text.Encoding]::UTF8\n" +
            "$ProgressPreference = 'SilentlyContinue'\n" +
            script;

        var exe = File.Exists(WindowsPowerShellPath) ? WindowsPowerShellPath : "powershell.exe";
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapped));
        var encodedArgs = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}";

        if (encodedArgs.Length <= MaxEncodedArgsLength)
        {
            return await ProcessRunner.RunAsync(exe, encodedArgs, timeoutMs, null, outputProgress, cancellationToken)
                .ConfigureAwait(false);
        }

        string? tempScriptPath = null;
        try
        {
            tempScriptPath = Path.Combine(Path.GetTempPath(), $"wincore_ps_{Guid.NewGuid():N}.ps1");
            await File.WriteAllTextAsync(tempScriptPath, wrapped, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken)
                .ConfigureAwait(false);

            var fileArgs = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{tempScriptPath}\"";
            return await ProcessRunner.RunAsync(exe, fileArgs, timeoutMs, null, outputProgress, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            if (tempScriptPath is not null && File.Exists(tempScriptPath))
            {
                try { File.Delete(tempScriptPath); } catch { /* ignore temp cleanup */ }
            }
        }
    }

    public static ProcessExecutionResult RunScriptSync(string script, int timeoutMs = 30_000) =>
        RunScriptAsync(script, timeoutMs).GetAwaiter().GetResult();
}
