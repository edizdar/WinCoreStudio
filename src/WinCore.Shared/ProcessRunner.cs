using System.Diagnostics;
using System.Text;

namespace WinCore.Shared;

public sealed record ProcessExecutionResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool TimedOut = false,
    bool Cancelled = false)
{
    public bool Success => !TimedOut && !Cancelled && ExitCode == 0;
}

public static class ProcessRunner
{
    public static async Task<ProcessExecutionResult> RunAsync(
        string fileName,
        string arguments,
        int timeoutMs = 60_000,
        string? workingDirectory = null,
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default)
    {
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory)
                    ? Environment.SystemDirectory
                    : workingDirectory
            },
            EnableRaisingEvents = true
        };

        var stdoutLock = new object();
        var stderrLock = new object();

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (stdoutLock) stdout.AppendLine(e.Data);
            outputProgress?.Report(e.Data);
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (stderrLock) stderr.AppendLine(e.Data);
            outputProgress?.Report(e.Data);
        };

        try
        {
            if (!process.Start())
                return new ProcessExecutionResult(-1, string.Empty, $"Failed to start {fileName}");

            try { process.StandardInput.Close(); } catch { /* ignore */ }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            using var timeoutCts = timeoutMs > 0
                ? new CancellationTokenSource(timeoutMs)
                : new CancellationTokenSource();
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
                // Ensure async output handlers flush
                process.WaitForExit();
            }
            catch (OperationCanceledException)
            {
                TryKillTree(process);
                var timedOut = !cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested;
                lock (stdoutLock)
                lock (stderrLock)
                {
                    return new ProcessExecutionResult(
                        -1,
                        stdout.ToString().TrimEnd(),
                        stderr.ToString().TrimEnd(),
                        TimedOut: timedOut,
                        Cancelled: cancellationToken.IsCancellationRequested);
                }
            }

            lock (stdoutLock)
            lock (stderrLock)
            {
                return new ProcessExecutionResult(
                    process.ExitCode,
                    stdout.ToString().TrimEnd(),
                    stderr.ToString().TrimEnd());
            }
        }
        catch (Exception ex)
        {
            return new ProcessExecutionResult(-1, stdout.ToString().TrimEnd(), ex.Message);
        }
    }

    private static void TryKillTree(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch
        {
            // Ignore race on exit
        }
    }
}
