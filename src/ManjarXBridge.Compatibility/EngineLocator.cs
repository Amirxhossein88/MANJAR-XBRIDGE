using System;
using System.IO;

namespace ManjarXBridge.Compatibility
{
    public sealed class EngineLocator : IEngineLocator
    {
        private readonly Func<string> _rootPathProvider;

        public EngineLocator(Func<string> rootPathProvider, string defaultRoot = null)
        {
            _rootPathProvider = rootPathProvider ?? throw new ArgumentNullException(nameof(rootPathProvider));
            DefaultRoot = defaultRoot;
        }

        public string DefaultRoot { get; }

        public string RootPath
        {
            get
            {
                var configured = _rootPathProvider();
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    return configured;
                }
                if (!string.IsNullOrWhiteSpace(DefaultRoot))
                {
                    return DefaultRoot;
                }
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ManjarXBridge", "engines");
            }
        }

        public bool IsEnginePresent(string relativeFolder)
        {
            try
            {
                var root = RootPath;
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                {
                    return false;
                }
                return Directory.Exists(Path.Combine(root, relativeFolder));
            }
            catch
            {
                return false;
            }
        }
    }
}
