using System.Text;

namespace WinCore.Shared;

public static class PowerShellRunner
{
    public static string WindowsPowerShellPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");

    public static Task<ProcessExecutionResult> RunScriptAsync(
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

        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapped));
        var exe = File.Exists(WindowsPowerShellPath) ? WindowsPowerShellPath : "powershell.exe";
        var args = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}";

        return ProcessRunner.RunAsync(exe, args, timeoutMs, null, outputProgress, cancellationToken);
    }

    public static ProcessExecutionResult RunScriptSync(string script, int timeoutMs = 30_000) =>
        RunScriptAsync(script, timeoutMs).GetAwaiter().GetResult();
}
