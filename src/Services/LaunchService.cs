using System.Diagnostics;
using System.IO;
using System.Text;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Starts a port exe and sends its output to Launcher\data\logs\&lt;id&gt;.log.</summary>
public static class LaunchService
{
    public static Process Start(PortEntry port, string exePath, string arguments)
    {
        AppPaths.EnsureDirs();

        var logPath = Path.Combine(AppPaths.LogDir, port.Id + ".log");
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = arguments,
            WorkingDirectory = port.Folder,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        PortEnvironment.Apply(psi, port.Folder);

        // The log is buffered so heavy port output never slows the port while it runs.
        // It is flushed on exit and every 25 lines.
        var logLock = new object();
        var pendingLines = 0;
        var log = new StreamWriter(new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8)
        {
            AutoFlush = false,
        };

        void WriteLog(string? line)
        {
            if (line is null) return;

            try
            {
                lock (logLock)
                {
                    log.WriteLine(line);
                    if (++pendingLines >= 25)
                    {
                        pendingLines = 0;
                        log.Flush();
                    }
                }
            }
            catch (Exception)
            {
                // The port closed while a line was still in the pipe.
            }
        }

        WriteLog($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] start {Path.GetFileName(exePath)} {arguments}");

        var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => WriteLog(e.Data);
        process.ErrorDataReceived += (_, e) => WriteLog(e.Data);

        try
        {
            process.Start();
        }
        catch
        {
            process.Dispose();
            log.Dispose();
            throw;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        process.Exited += (_, _) =>
        {
            TryWait(process);
            WriteLog($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] exit code {process.ExitCode}");
            try
            {
                lock (logLock)
                {
                    log.Dispose();
                }
            }
            catch (Exception)
            {
                // Log already closed.
            }
        };

        return process;
    }

    private static void TryWait(Process process)
    {
        try
        {
            process.WaitForExit();
        }
        catch (Exception)
        {
            // Nothing to do: the status already shows the exit.
        }
    }
}
