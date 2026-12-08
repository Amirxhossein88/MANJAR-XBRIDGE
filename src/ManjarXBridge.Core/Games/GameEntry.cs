using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ManjarXBridge.Core.Games
{
    /// <summary>A user-registered game entry. The launcher never modifies the executable.</summary>
    public sealed class GameEntry
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "";
        public string ExecutablePath { get; set; } = "";
        public string WorkingDirectory { get; set; } = "";
        public string Arguments { get; set; } = "";
        public string IconPath { get; set; } = "";
        public DateTime AddedUtc { get; set; } = DateTime.UtcNow;
        public DateTime? LastLaunchedUtc { get; set; }

        /// <summary>Effective working directory: explicit value, otherwise the executable folder.</summary>
        public string EffectiveWorkingDirectory
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(WorkingDirectory))
                {
                    return WorkingDirectory;
                }
                try
                {
                    return Path.GetDirectoryName(ExecutablePath);
                }
                catch
                {
                    return null;
                }
            }
        }

        public string DriveLetter
        {
            get
            {
                try
                {
                    var root = Path.GetPathRoot(ExecutablePath);
                    return string.IsNullOrWhiteSpace(root) ? null : root.TrimEnd('\\', '/');
                }
                catch
                {
                    return null;
                }
            }
        }

        public bool ExecutableExists()
        {
            try
            {
                return !string.IsNullOrWhiteSpace(ExecutablePath) && File.Exists(ExecutablePath);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Returns the list of validation problems; an empty list means the entry is launchable.</summary>
        public IReadOnlyList<string> Validate()
        {
            var issues = new List<string>();
            if (string.IsNullOrWhiteSpace(Name))
            {
                issues.Add("Game name is required.");
            }
            if (string.IsNullOrWhiteSpace(ExecutablePath))
            {
                issues.Add("An executable path is required.");
            }
            else if (!File.Exists(ExecutablePath))
            {
                issues.Add("The executable was not found on disk.");
            }
            else if (!string.Equals(Path.GetExtension(ExecutablePath), ".exe", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add("The selected file is not a Windows .exe executable.");
            }
            return issues;
        }

        public GameEntry Clone()
        {
            return new GameEntry
            {
                Id = Id,
                Name = Name,
                ExecutablePath = ExecutablePath,
                WorkingDirectory = WorkingDirectory,
                Arguments = Arguments,
                IconPath = IconPath,
                AddedUtc = AddedUtc,
                LastLaunchedUtc = LastLaunchedUtc
            };
        }

        public override string ToString() => Name ?? "(unnamed game)";
    }
}
