using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using ManjarXBridge.Core.Games;
using ManjarXBridge.Core.Launcher;
using ManjarXBridge.Logging;

namespace ManjarXBridge.GameLauncher
{
    /// <summary>
    /// Reliable, safe game launcher:
    /// - starts the registered executable with ShellExecute (no elevation, no injection)
    /// - tracks the process and detects start/exit
    /// - maps start failures to friendly messages and logs everything
    /// </summary>
    public sealed class ProcessLaunchService : IGameLaunchService
    {
        private readonly ILogger _logger;
        private readonly object _lock = new object();
        private readonly Dictionary<Guid, Process> _tracked = new Dictionary<Guid, Process>();

        public event EventHandler<GameProcessEventArgs> GameStarted;
        public event EventHandler<GameExitedEventArgs> GameExited;

        public ProcessLaunchService(ILogger logger)
        {
            _logger = logger;
        }

        public LaunchOutcome Launch(GameEntry game, string additionalArguments = null)
        {
            if (game == null)
            {
                return LaunchOutcome.Fail("No game selected", "Select or add a game before launching.");
            }

            var issues = game.Validate();
            if (issues.Count > 0)
            {
                _logger?.Warn("launcher", $"Launch blocked for '{game.Name}': {string.Join(" ", issues)}");
                return LaunchOutcome.Fail("Cannot launch " + game.Name, string.Join(Environment.NewLine, issues));
            }

            if (IsExecutableRunning(game.ExecutablePath))
            {
                _logger?.Info("launcher", $"Launch request for '{game.Name}' ignored: executable already running.");
                return LaunchOutcome.Fail("Already running", game.Name + " appears to be already running.");
            }

            var request = LaunchRequest.FromGame(game, additionalArguments);
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = request.ExecutablePath,
                    Arguments = request.Arguments ?? string.Empty,
                    UseShellExecute = true,
                    WorkingDirectory = string.IsNullOrWhiteSpace(request.WorkingDirectory)
                        ? Path.GetDirectoryName(request.ExecutablePath)
                        : request.WorkingDirectory
                };

                _logger?.Info("launcher",
                    $"Launching '{game.Name}' | exe: {request.ExecutablePath} | args: '{request.Arguments}' | workdir: '{startInfo.WorkingDirectory}'");

                using (var process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return LaunchOutcome.Fail("Launch failed", "Windows did not return a process handle.");
                    }

                    int pid = process.Id;
                    TrackProcess(game, pid);

                    game.LastLaunchedUtc = DateTime.UtcNow;
                    _logger?.Info("launcher", $"Process started. PID {pid}.");

                    GameStarted?.Invoke(this, new GameProcessEventArgs
                    {
                        GameId = game.Id,
                        ExecutablePath = game.ExecutablePath,
                        ProcessId = pid
                    });

                    return LaunchOutcome.Ok(pid);
                }
            }
            catch (System.ComponentModel.Win32Exception wex)
            {
                var friendly = LaunchErrorMapper.Describe(wex, request.ExecutablePath);
                _logger?.Error("launcher", $"Launch failed ({friendly.Title}): {friendly.Message}", wex);
                return LaunchOutcome.Fail(friendly.Title, friendly.Message);
            }
            catch (Exception ex)
            {
                _logger?.Error("launcher", "Launch failed unexpectedly.", ex);
                return LaunchOutcome.Fail("Launch failed", ex.Message);
            }
        }

        public GameProcessStatus GetProcessStatus(GameEntry game)
        {
            if (game == null)
            {
                return new GameProcessStatus();
            }

            lock (_lock)
            {
                if (_tracked.TryGetValue(game.Id, out var tracked) && tracked != null)
                {
                    try
                    {
                        tracked.Refresh();
                        if (!tracked.HasExited)
                        {
                            return new GameProcessStatus
                            {
                                IsRunning = true,
                                ProcessId = tracked.Id,
                                ProcessName = tracked.ProcessName,
                                ExecutablePath = game.ExecutablePath,
                                StartTimeUtc = SafeStartTime(tracked)
                            };
                        }
                    }
                    catch
                    {
                    }
                }
            }

            // Not tracked (e.g. started manually): scan the process list by executable path.
            var status = FindByExecutablePath(game.ExecutablePath);
            if (status.IsRunning)
            {
                status.ExecutablePath = game.ExecutablePath;
            }
            return status;
        }

        public bool IsExecutableRunning(string executablePath)
        {
            return FindByExecutablePath(executablePath).IsRunning;
        }

        private static GameProcessStatus FindByExecutablePath(string executablePath)
        {
            var result = new GameProcessStatus();
            if (string.IsNullOrWhiteSpace(executablePath))
            {
                return result;
            }
            try
            {
                foreach (var process in Process.GetProcesses())
                {
                    try
                    {
                        if (process.HasExited)
                        {
                            continue;
                        }
                        string modulePath = null;
                        try
                        {
                            modulePath = process.MainModule?.FileName;
                        }
                        catch
                        {
                            // Access denied for elevated processes - skip.
                        }
                        if (!string.IsNullOrEmpty(modulePath) &&
                            string.Equals(modulePath, executablePath, StringComparison.OrdinalIgnoreCase))
                        {
                            result.IsRunning = true;
                            result.ProcessId = process.Id;
                            result.ProcessName = process.ProcessName;
                            result.StartTimeUtc = SafeStartTime(process);
                            result.ExecutablePath = modulePath;
                            break;
                        }
                    }
                    finally
                    {
                        process.Dispose();
                    }
                }
            }
            catch
            {
            }
            return result;
        }

        private static DateTime? SafeStartTime(Process process)
        {
            try
            {
                return process.StartTime.ToUniversalTime();
            }
            catch
            {
                return null;
            }
        }

        private void TrackProcess(GameEntry game, int pid)
        {
            Process process = null;
            try
            {
                process = Process.GetProcessById(pid);
                process.EnableRaisingEvents = true;
                process.Exited += (s, e) => OnTrackedProcessExited(game, process);
            }
            catch
            {
            }

            lock (_lock)
            {
                _tracked[game.Id] = process;
            }
        }

        private void OnTrackedProcessExited(GameEntry game, Process process)
        {
            int? exitCode = null;
            int pid = 0;
            try
            {
                pid = process.Id;
                try { exitCode = process.ExitCode; } catch { }
            }
            catch
            {
            }

            lock (_lock)
            {
                _tracked.Remove(game.Id);
            }

            try { process.Dispose(); } catch { }

            _logger?.Info("launcher", $"Process exited. PID {pid}, exit code: {exitCode?.ToString() ?? "unknown"}.");
            GameExited?.Invoke(this, new GameExitedEventArgs { GameId = game.Id, ProcessId = pid, ExitCode = exitCode });
        }
    }
}
