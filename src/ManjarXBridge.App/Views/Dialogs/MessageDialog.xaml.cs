using System.Windows;

namespace ManjarXBridge.App.Views.Dialogs
{
    public partial class MessageDialog : Window
    {
        public MessageDialog(string title, string message)
        {
            InitializeComponent();
            TitleText.Text = title;
            MessageText.Text = message;
        }

        private void OnOk(object sender, RoutedEventArgs e) => Close();
    }
}
