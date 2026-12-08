using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.ViewModels;

namespace ManjarXBridge.App.Views
{
    public partial class MainWindow : Window
    {
        private readonly MainWindowViewModel _viewModel;
        private bool _boundsLoaded;

        public MainWindow()
        {
            InitializeComponent();

            _viewModel = new MainWindowViewModel(ServiceHub.Navigation);
            DataContext = _viewModel;
            _viewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(MainWindowViewModel.CurrentViewModel))
                {
                    AnimatePageIn();
                }
            };

            RestoreWindowBounds();
            StateChanged += (s, e) => UpdateCaptionIcons();
            SizeChanged += (s, e) =>
            {
                _viewModel.IsCompact = ActualWidth < 980;
                NavColumn.Width = _viewModel.IsCompact ? new GridLength(64) : new GridLength(222);
            };
            Loaded += (s, e) =>
            {
                _boundsLoaded = true;
                _viewModel.IsCompact = ActualWidth < 980;
                NavColumn.Width = _viewModel.IsCompact ? new GridLength(64) : new GridLength(222);
                AnimatePageIn();
            };
            Closing += (s, e) => SaveWindowBounds();
        }

        private void RestoreWindowBounds()
        {
            try
            {
                var window = ServiceHub.Settings.Current.Window;
                if (!window.RememberBounds)
                {
                    return;
                }
                if (window.Width >= MinWidth && window.Width <= 4000)
                {
                    Width = window.Width;
                }
                if (window.Height >= MinHeight && window.Height <= 2400)
                {
                    Height = window.Height;
                }
                if (window.Left.HasValue && window.Top.HasValue)
                {
                    var virtualBounds = new Rect(
                        SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                        SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
                    var candidate = new Point(window.Left.Value, window.Top.Value);
                    if (virtualBounds.Contains(candidate))
                    {
                        Left = candidate.X;
                        Top = candidate.Y;
                    }
                }
                if (window.IsMaximized)
                {
                    WindowState = WindowState.Maximized;
                }
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Warn("app", "Failed to restore window bounds.", ex);
            }
        }

        private void SaveWindowBounds()
        {
            try
            {
                var window = ServiceHub.Settings.Current.Window;
                window.IsMaximized = WindowState == WindowState.Maximized;
                if (window.RememberBounds && WindowState == WindowState.Normal && _boundsLoaded)
                {
                    window.Width = ActualWidth;
                    window.Height = ActualHeight;
                    window.Left = Left;
                    window.Top = Top;
                }
                ServiceHub.Settings.Save(ServiceHub.Settings.Current);
            }
            catch (Exception ex)
            {
                ServiceHub.Log.Warn("app", "Failed to persist window bounds.", ex);
            }
        }

        private void UpdateCaptionIcons()
        {
            var maximized = WindowState == WindowState.Maximized;
            if (MaxIcon != null)
            {
                MaxIcon.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
            }
            if (RestoreIcon != null)
            {
                RestoreIcon.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void AnimatePageIn()
        {
            try
            {
                var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                var slide = new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(240))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                PageHost.BeginAnimation(OpacityProperty, fade);
                PageTranslate.BeginAnimation(TranslateTransform.YProperty, slide);
            }
            catch
            {
            }
        }

        private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
