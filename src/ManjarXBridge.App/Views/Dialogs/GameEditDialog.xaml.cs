using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.Core.Games;
using ManjarXBridge.GameLauncher;

namespace ManjarXBridge.App.Views.Dialogs
{
    public partial class GameEditDialog : Window
    {
        private readonly GameEntry _game;
        private string _customIconPath;

        public GameEditDialog(GameEntry game)
        {
            InitializeComponent();
            _game = game ?? throw new ArgumentNullException(nameof(game));
            HeaderText.Text = string.IsNullOrWhiteSpace(game.ExecutablePath) ? "Add game" : "Edit game";

            NameBox.Text = game.Name ?? "";
            ExeBox.Text = game.ExecutablePath ?? "";
            WorkDirBox.Text = game.WorkingDirectory ?? "";
            ArgsBox.Text = game.Arguments ?? "";
            WarningText.Text = "The launcher only records this information - game files are never modified.";

            UpdateIconPreview(game.IconPath);
            ExeBox.TextChanged += (s, e) => Validate();
        }

        private void OnBrowseExe(object sender, RoutedEventArgs e)
        {
            var path = ServiceHub.Dialogs.PickExecutable();
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }
            ExeBox.Text = path;
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                NameBox.Text = SanitizeName(Path.GetFileNameWithoutExtension(path));
            }
            if (string.IsNullOrWhiteSpace(WorkDirBox.Text))
            {
                WorkDirBox.Text = "";
            }
        }

        private static string SanitizeName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "";
            }
            var parts = raw.Split('_');
            var name = parts.Length > 1 ? parts[0] : raw;
            return name.Length == 0 ? raw : char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        private void OnClearWorkDir(object sender, RoutedEventArgs e) => WorkDirBox.Text = "";

        private void OnUseExeIcon(object sender, RoutedEventArgs e)
        {
            var exe = ExeBox.Text;
            if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
            {
                WarningText.Text = "Select a valid executable first to extract its icon.";
                return;
            }
            var extracted = IconExtractor.ExtractToPng(exe, ServiceHub.Settings.IconsDirectory, _game.Id);
            if (extracted == null)
            {
                WarningText.Text = "No icon could be extracted from this executable.";
                return;
            }
            _customIconPath = extracted;
            UpdateIconPreview(extracted);
            WarningText.Text = "";
        }

        private void OnPickImage(object sender, RoutedEventArgs e)
        {
            var image = ServiceHub.Dialogs.PickIconImage();
            if (string.IsNullOrWhiteSpace(image))
            {
                return;
            }
            var copied = IconExtractor.CopyImage(image, ServiceHub.Settings.IconsDirectory, _game.Id);
            if (copied == null)
            {
                WarningText.Text = "The selected image could not be copied.";
                return;
            }
            _customIconPath = copied;
            UpdateIconPreview(copied);
            WarningText.Text = "";
        }

        private void UpdateIconPreview(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    IconPreview.Source = null;
                    return;
                }
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.DecodePixelWidth = 64;
                bitmap.EndInit();
                bitmap.Freeze();
                IconPreview.Source = bitmap;
            }
            catch
            {
                IconPreview.Source = null;
            }
        }

        private bool Validate()
        {
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                WarningText.Text = "A game name is required.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(ExeBox.Text) || !File.Exists(ExeBox.Text))
            {
                WarningText.Text = "The executable path must point to an existing .exe file.";
                return false;
            }
            if (!string.Equals(Path.GetExtension(ExeBox.Text), ".exe", StringComparison.OrdinalIgnoreCase))
            {
                WarningText.Text = "The selected file is not a Windows .exe executable.";
                return false;
            }
            WarningText.Text = "";
            return true;
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            if (!Validate())
            {
                return;
            }
            _game.Name = NameBox.Text.Trim();
            _game.ExecutablePath = ExeBox.Text.Trim();
            _game.WorkingDirectory = string.IsNullOrWhiteSpace(WorkDirBox.Text) ? "" : WorkDirBox.Text.Trim();
            _game.Arguments = string.IsNullOrWhiteSpace(ArgsBox.Text) ? "" : ArgsBox.Text.Trim();
            if (_customIconPath != null)
            {
                _game.IconPath = _customIconPath;
            }
            DialogResult = true;
        }

        private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
