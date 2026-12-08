using System;
using System.Collections.Generic;
using System.Linq;
using ManjarXBridge.Configuration;
using ManjarXBridge.Core.Games;
using ManjarXBridge.GameLauncher;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App.Services
{
    /// <summary>Game library orchestration on top of the settings store.</summary>
    public sealed class GameLibraryService
    {
        private readonly ISettingsStore _store;
        private readonly ILogger _logger;
        private readonly Func<string> _iconsDirectoryProvider;

        public event Action LibraryChanged;

        public GameLibraryService(ISettingsStore store, ILogger logger, Func<string> iconsDirectoryProvider)
        {
            _store = store;
            _logger = logger;
            _iconsDirectoryProvider = iconsDirectoryProvider;
        }

        public IReadOnlyList<GameEntry> Games => _store.Current.Games;

        public GameEntry SelectedGame
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_store.Current.SelectedGameId))
                {
                    return null;
                }
                if (Guid.TryParse(_store.Current.SelectedGameId, out var id))
                {
                    return _store.Current.Games.FirstOrDefault(g => g.Id == id);
                }
                return null;
            }
            set
            {
                _store.Current.SelectedGameId = value == null ? null : value.Id.ToString();
                Save();
                LibraryChanged?.Invoke();
            }
        }

        public void Add(GameEntry game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }
            _store.Current.Games.Add(game);
            if (_store.Current.SelectedGameId == null && _store.Current.General.AutoSelectFirstGame)
            {
                _store.Current.SelectedGameId = game.Id.ToString();
            }
            _logger?.Info("library", $"Game registered: '{game.Name}' ({game.ExecutablePath}).");
            Save();
            LibraryChanged?.Invoke();
        }

        public void Update(GameEntry game)
        {
            _logger?.Info("library", $"Game updated: '{game.Name}'.");
            Save();
            LibraryChanged?.Invoke();
        }

        public void Remove(GameEntry game)
        {
            if (game == null)
            {
                return;
            }
            _store.Current.Games.Remove(game);
            if (SelectedGame != null && SelectedGame.Id == game.Id)
            {
                _store.Current.SelectedGameId = null;
            }
            _logger?.Info("library", $"Game removed: '{game.Name}'.");
            Save();
            LibraryChanged?.Invoke();
        }

        /// <summary>Returns the game icon path, extracting one from the executable when needed.</summary>
        public string EnsureIcon(GameEntry game)
        {
            if (game == null)
            {
                return null;
            }
            try
            {
                if (!string.IsNullOrWhiteSpace(game.IconPath) && System.IO.File.Exists(game.IconPath))
                {
                    return game.IconPath;
                }
                var extracted = IconExtractor.ExtractToPng(game.ExecutablePath, _iconsDirectoryProvider(), game.Id);
                if (extracted != null)
                {
                    game.IconPath = extracted;
                    Save();
                }
                return extracted;
            }
            catch (Exception ex)
            {
                _logger?.Warn("library", "Icon extraction failed for " + game.Name, ex);
                return null;
            }
        }

        private void Save()
        {
            try
            {
                _store.Save(_store.Current);
            }
            catch (Exception ex)
            {
                _logger?.Error("library", "Failed to persist game library.", ex);
            }
        }
    }
}
