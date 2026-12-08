using System.Windows;
using System.Windows.Media;

namespace ManjarXBridge.App.Views.Dialogs
{
    public partial class ConfirmDialog : Window
    {
        public ConfirmDialog(string title, string message, string confirmLabel, bool danger)
        {
            InitializeComponent();
            TitleText.Text = title;
            MessageText.Text = message;
            ConfirmButton.Content = confirmLabel;
            if (danger)
            {
                ConfirmButton.Background = TryFindResource("DangerBrush") as Brush ?? ConfirmButton.Background;
            }
        }

        private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;
        private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
