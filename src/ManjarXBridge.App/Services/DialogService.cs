using System;
using Microsoft.Win32;
using ManjarXBridge.App.ViewModels;
using ManjarXBridge.App.Views.Dialogs;
using ManjarXBridge.Core.Games;

namespace ManjarXBridge.App.Services
{
    public interface IDialogService
    {
        string PickExecutable();
        string PickIconImage();
        string PickFolder();
        /// <summary>Save-file dialog. Returns the chosen path or null when cancelled.</summary>
        string SaveFile(string title, string filter, string defaultFileName);
        bool Confirm(string title, string message, string confirmLabel = "Confirm", bool danger = false);
        void Alert(string title, string message);
        bool EditGame(GameEntry game);
    }

    /// <summary>File/folder pickers + themed modal dialogs.</summary>
    public sealed class DialogService : IDialogService
    {
        public string PickExecutable()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select the game executable",
                Filter = "Windows executables (*.exe)|*.exe|All files (*.*)|*.*",
                CheckFileExists = true
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        public string PickIconImage()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select an icon image",
                Filter = "Images (*.png;*.ico;*.jpg;*.jpeg;*.bmp)|*.png;*.ico;*.jpg;*.jpeg;*.bmp",
                CheckFileExists = true
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        public string PickFolder()
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Select a folder",
                ShowNewFolderButton = true
            })
            {
                return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.SelectedPath : null;
            }
        }

        public string SaveFile(string title, string filter, string defaultFileName)
        {
            var dialog = new SaveFileDialog
            {
                Title = title,
                Filter = filter,
                FileName = defaultFileName
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        public bool Confirm(string title, string message, string confirmLabel = "Confirm", bool danger = false)
        {
            var dialog = new ConfirmDialog(title, message, confirmLabel, danger);
            dialog.Owner = System.Windows.Application.Current.MainWindow;
            return dialog.ShowDialog() == true;
        }

        public void Alert(string title, string message)
        {
            var dialog = new MessageDialog(title, message);
            dialog.Owner = System.Windows.Application.Current.MainWindow;
            dialog.ShowDialog();
        }

        public bool EditGame(GameEntry game)
        {
            var dialog = new GameEditDialog(game);
            dialog.Owner = System.Windows.Application.Current.MainWindow;
            return dialog.ShowDialog() == true;
        }
    }
}
