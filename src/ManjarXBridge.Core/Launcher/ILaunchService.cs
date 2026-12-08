using System;
using System.Linq;

namespace ManjarXBridge.Core.Launcher
{
    public sealed class LaunchOutcome
    {
        public bool Success { get; set; }
        public int? ProcessId { get; set; }
        public string ErrorTitle { get; set; }
        public string ErrorMessage { get; set; }
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        public static LaunchOutcome Ok(int processId) => new LaunchOutcome { Success = true, ProcessId = processId };

        public static LaunchOutcome Fail(string title, string message) =>
            new LaunchOutcome { Success = false, ErrorTitle = title, ErrorMessage = message };
    }

    public sealed class GameProcessStatus
    {
        public bool IsRunning { get; set; }
        public int? ProcessId { get; set; }
        public string ProcessName { get; set; }
        public DateTime? StartTimeUtc { get; set; }
        public string ExecutablePath { get; set; }
    }

    public sealed class GameProcessEventArgs : EventArgs
    {
        public Guid GameId { get; set; }
        public string ExecutablePath { get; set; }
        public int ProcessId { get; set; }
    }

    public sealed class GameExitedEventArgs : EventArgs
    {
        public Guid GameId { get; set; }
        public int ProcessId { get; set; }
        public int? ExitCode { get; set; }
    }

    /// <summary>
    /// Safe process launcher. It only starts executables the user registered and observes them;
    /// it never injects, patches or manipulates another process.
    /// </summary>
    public interface IGameLaunchService
    {
        LaunchOutcome Launch(ManjarXBridge.Core.Games.GameEntry game, string additionalArguments = null);
        GameProcessStatus GetProcessStatus(ManjarXBridge.Core.Games.GameEntry game);
        bool IsExecutableRunning(string executablePath);
        event EventHandler<GameProcessEventArgs> GameStarted;
        event EventHandler<GameExitedEventArgs> GameExited;
    }
}
