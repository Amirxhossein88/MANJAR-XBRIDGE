using System;
using System.IO;
using System.Linq;

namespace ManjarXBridge.Core.Launcher
{
    /// <summary>Everything the launch engine needs to start a game.</summary>
    public sealed class LaunchRequest
    {
        public string ExecutablePath { get; set; }
        public string Arguments { get; set; }
        public string WorkingDirectory { get; set; }

        public static LaunchRequest FromGame(ManjarXBridge.Core.Games.GameEntry game, string additionalArguments)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }
            var args = string.Join(" ",
                new[] { game.Arguments, additionalArguments }
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .Select(a => a.Trim()));

            return new LaunchRequest
            {
                ExecutablePath = game.ExecutablePath,
                Arguments = args,
                WorkingDirectory = game.EffectiveWorkingDirectory
            };
        }
    }
}
