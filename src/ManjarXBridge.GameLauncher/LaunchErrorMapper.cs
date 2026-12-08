using System.ComponentModel;

namespace ManjarXBridge.GameLauncher
{
    /// <summary>Maps process start failures to clear, honest user-facing messages.</summary>
    public static class LaunchErrorMapper
    {
        public static (string Title, string Message) Describe(Win32Exception exception, string executablePath)
        {
            var code = exception.NativeErrorCode;
            switch (code)
            {
                case 2:
                    return ("File not found", "The executable could not be found:\n" + executablePath);
                case 3:
                    return ("Path not found", "The path to the executable does not exist:\n" + executablePath);
                case 5:
                    return ("Access denied", "Windows refused to start this executable. Check file permissions or whether security software blocked it.");
                case 193:
                    return ("Invalid executable", "This file is not a valid Windows executable for this platform (it may be corrupt, or a non-x64/x86 binary).");
                case 216:
                    return ("Architecture mismatch", "This executable is not compatible with this machine's architecture.");
                case 1223:
                    return ("Operation cancelled", "The operation was cancelled by the user or the system.");
                default:
                    return ("Launch failed", "Windows error " + code + ": " + exception.Message);
            }
        }
    }
}
