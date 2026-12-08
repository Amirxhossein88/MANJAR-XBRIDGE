using System;
using System.Collections.ObjectModel;
using System.Linq;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.Services;
using ManjarXBridge.Core.Games;
using ManjarXBridge.Core.Launcher;
using ManjarXBridge.Core.Mvvm;

namespace ManjarXBridge.App.ViewModels
{
    /// <summary>UI wrapper around GameEntry with computed display state.</summary>
    public sealed class GameEntryViewModel : ManjarXBridge.Core.Mvvm.ObservableObject
    {
        private readonly GameLibraryService _library;

        public GameEntryViewModel(GameEntry game, GameLibraryService library)
        {
            Game = game;
            _library = library;
            _library.LibraryChanged += () => Raise(string.Empty);
        }

        public GameEntry Game { get; }

        public string Name => Game.Name;
        public string ExecutablePath => Game.ExecutablePath;
        public string WorkingDirectoryDisplay => string.IsNullOrWhiteSpace(Game.WorkingDirectory) ? "(executable folder)" : Game.WorkingDirectory;
        public string ArgumentsDisplay => string.IsNullOrWhiteSpace(Game.Arguments) ? "-" : Game.Arguments;
        public string AddedText => Game.AddedUtc.ToLocalTime().ToString("yyyy-MM-dd");
        public string LastLaunchedText => Game.LastLaunchedUtc.HasValue ? Game.LastLaunchedUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "Never";
        public bool Exists => Game.ExecutableExists();
        public string ExistsText => Exists ? "Executable found" : "Executable missing";
        public bool IsSelected => _library.SelectedGame != null && _library.SelectedGame.Id == Game.Id;
        public string PathDisplay
        {
            get
            {
                var path = Game.ExecutablePath;
                return path.Length <= 72 ? path : "..." + path.Substring(path.Length - 72);
            }
        }

        public void Refresh()
        {
            Raise(string.Empty);
        }
    }

    public sealed class LibraryViewModel : ViewModelBase
    {
        private ObservableCollection<GameEntryViewModel> _games = new ObservableCollection<GameEntryViewModel>();
        private GameEntryViewModel _selectedItem;
        private bool _isGameRunning;

        public LibraryViewModel()
        {
            AddCommand = new RelayCommand(() => EditAndStore(null));
            SelectCommand = new RelayCommand(o =>
            {
                var item = o as GameEntryViewModel;
                if (item != null)
                {
                    SelectedItem = item;
                }
            });
            EditCommand = new RelayCommand(o =>
            {
                var game = ResolveGame(o);
                if (game != null)
                {
                    EditAndStore(game);
                }
            }, o => HasAnyGame(o));
            RemoveCommand = new RelayCommand(o =>
            {
                var game = ResolveGame(o);
                if (game == null)
                {
                    return;
                }
                if (Dialogs.Confirm("Remove game", "Remove '" + game.Name + "' from the library?\n\nThe game files on disk are not touched.", "Remove", true))
                {
                    Library.Remove(game);
                    Reload();
                }
            }, o => HasAnyGame(o));
            LaunchCommand = new RelayCommand(o =>
            {
                var game = ResolveGame(o);
                if (game == null)
                {
                    return;
                }
                if (!game.ExecutableExists())
                {
                    Dialogs.Alert("Executable missing", "The executable no longer exists on disk:\n" + game.ExecutablePath);
                    return;
                }
                var outcome = Launcher.Launch(game);
                if (!outcome.Success)
                {
                    Dialogs.Alert(outcome.ErrorTitle, outcome.ErrorMessage);
                }
                else
                {
                    Library.SelectedGame = game;
                    Reload();
                }
            }, o => HasAnyGame(o));

            Library.LibraryChanged += () => _isGameRunning = Launcher.IsExecutableRunning(Library.SelectedGame?.ExecutablePath ?? "");
        }

        private static GameLibraryService Library => ServiceHub.Library;
        private static IGameLaunchService Launcher => ServiceHub.Launcher;
        private static IDialogService Dialogs => ServiceHub.Dialogs;

        public RelayCommand AddCommand { get; }
        public RelayCommand SelectCommand { get; }
        public RelayCommand EditCommand { get; }
        public RelayCommand RemoveCommand { get; }
        public RelayCommand LaunchCommand { get; }

        public ObservableCollection<GameEntryViewModel> Games
        {
            get => _games;
            private set => Set(ref _games, value);
        }

        public GameEntryViewModel SelectedItem
        {
            get => _selectedItem;
            set
            {
                if (Set(ref _selectedItem, value) && value != null)
                {
                    Library.SelectedGame = value.Game;
                }
                RaiseCanExecutes();
            }
        }

        public string CountText => Games.Count == 0 ? "No games registered yet" : Games.Count + " game(s)";
        public bool HasNoGames => Games.Count == 0;

        private GameEntry ResolveGame(object parameter)
        {
            var item = parameter as GameEntryViewModel;
            if (item != null)
            {
                SelectedItem = item;
                return item.Game;
            }
            return SelectedItem?.Game;
        }

        private static bool HasAnyGame(object parameter)
        {
            if (parameter is GameEntryViewModel)
            {
                return true;
            }
            return GamesNotEmpty();
        }

        private static bool GamesNotEmpty()
        {
            return ServiceHub.Library.Games.Count > 0;
        }

        public override void OnNavigatedTo()
        {
            base.OnNavigatedTo();
            Reload();
        }

        private void Reload()
        {
            var selectedId = SelectedItem?.Game.Id;
            var newList = new ObservableCollection<GameEntryViewModel>(
                Library.Games.Select(g => new GameEntryViewModel(g, Library)));
            Games = newList;
            _selectedItem = newList.FirstOrDefault(v => selectedId.HasValue && v.Game.Id == selectedId.Value)
                            ?? newList.FirstOrDefault();
            Raise(nameof(SelectedItem));
            Raise(nameof(CountText));
            Raise(nameof(HasNoGames));
            RaiseCanExecutes();
        }

        private void RaiseCanExecutes()
        {
            EditCommand.RaiseCanExecuteChanged();
            RemoveCommand.RaiseCanExecuteChanged();
            LaunchCommand.RaiseCanExecuteChanged();
        }

        private void EditAndStore(GameEntry existing)
        {
            var isNew = existing == null;
            var draft = isNew ? new GameEntry() : existing.Clone();

            if (!Dialogs.EditGame(draft))
            {
                return;
            }

            var issues = draft.Validate();
            if (issues.Count > 0)
            {
                Dialogs.Alert("Cannot save game", string.Join(Environment.NewLine, issues));
                return;
            }

            Library.EnsureIcon(draft);

            if (isNew)
            {
                Library.Add(draft);
            }
            else
            {
                var target = Library.Games.FirstOrDefault(g => g.Id == draft.Id);
                if (target != null)
                {
                    target.Name = draft.Name;
                    target.ExecutablePath = draft.ExecutablePath;
                    target.WorkingDirectory = draft.WorkingDirectory;
                    target.Arguments = draft.Arguments;
                    target.IconPath = draft.IconPath;
                    Library.Update(target);
                }
            }
            Reload();
        }
    }
}
