using System.Diagnostics;
using System.Globalization;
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
    static ProcessRunner()
    {
        try { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); } catch { /* ignore if already registered */ }
    }

    public static Encoding GetOemEncoding()
    {
        try
        {
            var cp = CultureInfo.CurrentCulture.TextInfo.OEMCodePage;
            return Encoding.GetEncoding(cp);
        }
        catch
        {
            return Encoding.UTF8;
        }
    }

    public static async Task<ProcessExecutionResult> RunAsync(
        string fileName,
        string arguments,
        int timeoutMs = 60_000,
        string? workingDirectory = null,
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default,
        Encoding? outputEncoding = null)
    {
        var encoding = outputEncoding ?? Encoding.UTF8;
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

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
                StandardOutputEncoding = encoding,
                StandardErrorEncoding = encoding,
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
            if (e.Data is null)
            {
                stdoutDone.TrySetResult(true);
                return;
            }
            lock (stdoutLock) stdout.AppendLine(e.Data);
            outputProgress?.Report(e.Data);
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                stderrDone.TrySetResult(true);
                return;
            }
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
                var flushWait = Math.Clamp(timeoutMs > 0 ? timeoutMs / 4 : 3000, 1000, 5000);
                process.WaitForExit(flushWait);
                await Task.WhenAny(
                    Task.WhenAll(stdoutDone.Task, stderrDone.Task),
                    Task.Delay(Math.Min(flushWait, 2000), CancellationToken.None)).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                TryKillTree(process);
                process.WaitForExit(2000);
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

            int exitCode = -1;
            try { exitCode = process.ExitCode; } catch { /* ignore exit race */ }

            lock (stdoutLock)
            lock (stderrLock)
            {
                return new ProcessExecutionResult(
                    exitCode,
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
