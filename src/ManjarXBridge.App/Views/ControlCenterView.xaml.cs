using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ManjarXBridge.App.ViewModels;

namespace ManjarXBridge.App.Views
{
    /// <summary>Control Center overlay content. Interactions bubble to the shell.</summary>
    public partial class ControlCenterView : UserControl
    {
        public event RoutedEventHandler CloseRequested;
        public event RoutedEventHandler LogsRequested;
        public event RoutedEventHandler ExitRequested;

        public ControlCenterView()
        {
            InitializeComponent();
        }

        public ControlCenterViewModel ViewModel => DataContext as ControlCenterViewModel;

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            CloseRequested?.Invoke(this, e);
        }

        private void Logs_Click(object sender, RoutedEventArgs e)
        {
            LogsRequested?.Invoke(this, e);
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            ExitRequested?.Invoke(this, e);
        }
    }
}
