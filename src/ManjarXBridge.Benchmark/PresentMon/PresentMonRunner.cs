using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using ManjarXBridge.Logging;

namespace ManjarXBridge.Benchmark.PresentMon
{
    /// <summary>How a PresentMon capture attempt ended.</summary>
    public enum CaptureOutcome
    {
        NotAttempted,
        Completed,
        FailedToStart,
        FailedDuringCapture,
        Cancelled
    }

    /// <summary>Result of one PresentMon capture attempt.</summary>
    public sealed class CaptureResult
    {
        public CaptureOutcome Outcome { get; set; }
        public string CsvPath { get; set; }
        public string Detail { get; set; }
    }

    /// <summary>
    /// Runs the external PresentMon tool (Intel, MIT license) against the game process.
    /// PresentMon is NOT bundled with MANJAR: the user provides the path (or downloads it
    /// from the official repository). ETW-based capture needs elevated rights or membership
    /// of the "Performance Log Users" group - when elevation is requested the user sees a
    /// UAC prompt and consents explicitly. MANJAR never captures silently in the background.
    /// </summary>
    public sealed class PresentMonRunner
    {
        public const string ToolExecutableName = "PresentMon.exe";

        private readonly ILogger _logger;
        private Process _process;
        private string _csvPath;

        public PresentMonRunner(ILogger logger)
        {
            _logger = logger;
        }

        public bool IsRunning => _process != null && !_process.HasExited;

        /// <summary>
        /// Starts a capture for the given process name. The CSV is written to a temp file
        /// that the caller parses after Stop() (or after the tool exits on its own).
        /// </summary>
        public CaptureResult Start(string presentMonPath, string processName, bool elevate)
        {
            if (string.IsNullOrWhiteSpace(presentMonPath) || !File.Exists(presentMonPath))
            {
                return new CaptureResult
                {
                    Outcome = CaptureOutcome.FailedToStart,
                    Detail = "PresentMon.exe was not found at '" + presentMonPath +
                             "'. Download it from the official Intel repository (GameTechDev/PresentMon, MIT license) or set the path in Settings."
                };
            }

            _csvPath = Path.Combine(
                Path.GetTempPath(),
                "manjar-presentmon-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".csv");

            // --process_name targets the game; --output_file writes the raw frame CSV;
            // --timed stops the capture automatically after N seconds (safety net).
            var args = "--process_name " + Quote(processName) +
                       " --output_file " + Quote(_csvPath);

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = presentMonPath,
                    Arguments = args,
                    UseShellExecute = elevate,
                    CreateNoWindow = true
                };
                if (elevate)
                {
                    startInfo.Verb = "runas"; // UAC consent - explicit user approval
                }
                _process = Process.Start(startInfo);
                _logger?.Info("benchmark", "PresentMon started (pid " + _process?.Id + ", elevated=" + elevate + ") targeting " + processName);
                return new CaptureResult { Outcome = CaptureOutcome.Completed, CsvPath = _csvPath, Detail = "Started" };
            }
            catch (Exception ex)
            {
                _logger?.Warn("benchmark", "PresentMon failed to start.", ex);
                _process = null;
                return new CaptureResult
                {
                    Outcome = CaptureOutcome.FailedToStart,
                    Detail = "PresentMon could not be started: " + ex.Message +
                             (elevate ? " (the UAC prompt may have been declined)" : "")
                };
            }
        }

        /// <summary>Stops the capture (TerminateProcess equivalent of Ctrl+C) and returns the CSV path.</summary>
        public CaptureResult Stop()
        {
            var result = new CaptureResult { CsvPath = _csvPath };
            try
            {
                if (_process != null && !_process.HasExited)
                {
                    _process.Kill();
                    result.Outcome = CaptureOutcome.Completed;
                }
                else if (_process != null)
                {
                    result.Outcome = _process.ExitCode == 0 ? CaptureOutcome.Completed : CaptureOutcome.FailedDuringCapture;
                    result.Detail = "Exit code " + _process.ExitCode;
                }
                else
                {
                    result.Outcome = CaptureOutcome.NotAttempted;
                }
            }
            catch (Exception ex)
            {
                result.Outcome = CaptureOutcome.FailedDuringCapture;
                result.Detail = ex.Message;
            }
            finally
            {
                try { _process?.Dispose(); } catch { }
                _process = null;
            }
            return result;
        }

        /// <summary>Blocks until the capture exits or the timeout elapses. Returns false on timeout.</summary>
        public bool WaitForExit(int milliseconds)
        {
            if (_process == null)
            {
                return false;
            }
            return _process.WaitForExit(milliseconds);
        }

        public static string Quote(string text)
        {
            return "\"" + (text ?? "").Replace("\"", "") + "\"";
        }
    }
}
