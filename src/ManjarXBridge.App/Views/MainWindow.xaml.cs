using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.Models;
using ManjarXBridge.App.Services;
using ManjarXBridge.App.ViewModels;
using ManjarXBridge.Configuration;
using ManjarXBridge.Core.Input;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.Runtime;
using System.Windows.Automation.Peers;

namespace ManjarXBridge.App.Views
{
    /// <summary>
    /// NEBULA PULSE console shell. Owns the section carousel, the Control Center
    /// overlay, console (fullscreen) mode, controller routing, keyboard fallback
    /// and every shell-level sound. All durations flow through Motion.Duration()
    /// so Reduce Motion re-targets the whole experience.
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly MainWindowViewModel _viewModel;
        private ControlCenterView _controlCenter;
        private bool _boundsLoaded;
        private bool _controlCenterAnimating;
        private bool _isConsoleMode;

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

            // Carousel selection scale animation is driven here (code-driven) so it
            // honors Motion.Duration (Reduce Motion) - template storyboards cannot
            // contain DynamicResource durations because WPF freezes template trees.
            SectionCarousel.SelectionChanged += OnCarouselSelectionChanged;

            RestoreWindowBounds();
            StateChanged += (s, e) => UpdateCaptionIcons();

            Loaded += OnLoaded;
            Closing += (s, e) => SaveWindowBounds();
            PreviewKeyDown += OnShellKeyDown;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _boundsLoaded = true;
            AnimatePageIn();
            AnimateStartup();

            // Console mode on start (setting).
            if (ServiceHub.Settings.Current.Experience.StartInConsoleMode)
            {
                ApplyConsoleMode(true);
            }

            // Controller routing.
            var controller = ServiceHub.Controller;
            controller.ActionPressed += OnControllerAction;
            controller.ConnectionChanged += connected =>
            {
                if (!connected && _viewModel.IsControlCenterOpen)
                {
                    // Keyboard/mouse remain fully available; keep overlay as-is.
                }
            };

            // Startup chime (original asset).
            ServiceHub.Audio.Play(InterfaceSound.Startup);

            // Focus the carousel so controller/keyboard navigation works immediately.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try { SectionCarousel.Focus(); } catch { }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        // ============================ Startup ============================

        private void AnimateStartup()
        {
            try
            {
                var dur = Motion.Duration(340);
                var fade = new DoubleAnimation(0, 1, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                var scale = new DoubleAnimation(0.985, 1, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                ShellRoot.BeginAnimation(OpacityProperty, fade);
                ShellScale.BeginAnimation(ScaleTransform.ScaleXProperty, scale);
                ShellScale.BeginAnimation(ScaleTransform.ScaleYProperty, scale);
            }
            catch
            {
            }
        }

        private void AnimatePageIn()
        {
            try
            {
                var dur = Motion.Duration(240);
                var fade = new DoubleAnimation(0, 1, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                var slide = new DoubleAnimation(14, 0, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                PageHost.BeginAnimation(OpacityProperty, fade);
                PageTranslate.BeginAnimation(TranslateTransform.YProperty, slide);
            }
            catch
            {
            }
        }

        // ==================== Carousel selection ====================

        private void OnCarouselSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ServiceHub.Audio.Play(InterfaceSound.Navigate);
            AnimateCarouselItem(e.RemovedItems, 1.0);
            AnimateCarouselItem(e.AddedItems, 1.06);
        }

        private void AnimateCarouselItem(System.Collections.IList items, double scale)
        {
            if (items == null) return;
            foreach (var entry in items)
            {
                try
                {
                    var container = SectionCarousel.ItemContainerGenerator.ContainerFromItem(entry) as UIElement;
                    if (container == null) continue;

                    container.RenderTransformOrigin = new Point(0.5, 0.5);
                    var transform = container.RenderTransform as ScaleTransform;
                    if (transform == null)
                    {
                        transform = new ScaleTransform(1, 1);
                        container.RenderTransform = transform;
                    }

                    var dur = Motion.Duration(180);
                    var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                    transform.BeginAnimation(ScaleTransform.ScaleXProperty,
                        new DoubleAnimation(scale, dur) { EasingFunction = ease });
                    transform.BeginAnimation(ScaleTransform.ScaleYProperty,
                        new DoubleAnimation(scale, dur) { EasingFunction = ease });
                }
                catch
                {
                    // Focus animation must never break navigation.
                }
            }
        }

        // ======================= Control Center ==========================

        private void ControlCenter_Click(object sender, RoutedEventArgs e)
        {
            ToggleControlCenter();
        }

        private void ToggleControlCenter()
        {
            if (_viewModel.IsControlCenterOpen)
            {
                CloseControlCenter();
            }
            else
            {
                OpenControlCenter();
            }
        }

        private void OpenControlCenter()
        {
            if (_controlCenterAnimating) return;
            _controlCenterAnimating = true;
            _viewModel.IsControlCenterOpen = true;

            var ccViewModel = new ControlCenterViewModel();
            ccViewModel.Refresh();
            ccViewModel.FullscreenRequested += (s, enter) => ApplyConsoleMode(enter);
            _controlCenter = new ControlCenterView { DataContext = ccViewModel };
            _controlCenter.CloseRequested += (s, e) => CloseControlCenter();
            _controlCenter.LogsRequested += (s, e) =>
            {
                CloseControlCenter();
                _viewModel.SelectedPage = PageKind.Logs;
            };
            _controlCenter.ExitRequested += (s, e) => Close();
            ControlCenterHost.Children.Clear();
            ControlCenterHost.Children.Add(_controlCenter);
            ControlCenterLayer.Visibility = Visibility.Visible;

            var openDur = Motion.Duration(300);
            var slide = new DoubleAnimation(360, 0, openDur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            var fade = new DoubleAnimation(0, 1, Motion.Duration(180));
            slide.Completed += (s, e) => _controlCenterAnimating = false;
            ControlCenterTranslate.BeginAnimation(TranslateTransform.YProperty, slide);
            ControlCenterBackdrop.BeginAnimation(OpacityProperty, fade);
            ServiceHub.Audio.Play(InterfaceSound.Notify);

            try
            {
                MoveFocusInto(ControlCenterHost);
            }
            catch { }
        }

        private void CloseControlCenter()
        {
            if (!_viewModel.IsControlCenterOpen || _controlCenterAnimating) return;
            _controlCenterAnimating = true;

            var closeDur = Motion.Duration(240);
            var slide = new DoubleAnimation(0, 360, closeDur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
            var fade = new DoubleAnimation(1, 0, Motion.Duration(160));
            slide.Completed += (s, e) =>
            {
                ControlCenterLayer.Visibility = Visibility.Collapsed;
                ControlCenterHost.Children.Clear();
                _controlCenter = null;
                _viewModel.IsControlCenterOpen = false;
                _controlCenterAnimating = false;
                try { SectionCarousel.Focus(); } catch { }
            };
            ControlCenterTranslate.BeginAnimation(TranslateTransform.YProperty, slide);
            ControlCenterBackdrop.BeginAnimation(OpacityProperty, fade);
            ServiceHub.Audio.Play(InterfaceSound.Back);
        }

        private void ControlCenterBackdrop_Click(object sender, MouseButtonEventArgs e)
        {
            CloseControlCenter();
        }

        private void MoveFocusInto(DependencyObject root)
        {
            // Focus the first focusable element inside the Control Center.
            var queue = new Queue<DependencyObject>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                var count = VisualTreeHelper.GetChildrenCount(current);
                for (int i = 0; i < count; i++)
                {
                    var child = VisualTreeHelper.GetChild(current, i);
                    if (child is UIElement element && element.Focusable && !(child is Panel))
                    {
                        element.Focus();
                        return;
                    }
                    queue.Enqueue(child);
                }
            }
        }

        // ======================= Console mode ============================

        private void ApplyConsoleMode(bool enter)
        {
            _isConsoleMode = enter;
            _viewModel.IsConsoleMode = enter;

            if (enter)
            {
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Maximized;
                CaptionButtons.Visibility = Visibility.Collapsed;
            }
            else
            {
                CaptionButtons.Visibility = Visibility.Visible;
                ResizeMode = ResizeMode.CanResize;
                WindowState = WindowState.Normal;
            }
            ServiceHub.Log.Info("app", enter ? "Console (fullscreen) mode enabled." : "Windowed mode restored.");
        }

        public void ToggleConsoleMode()
        {
            ApplyConsoleMode(!_isConsoleMode);
            if (_viewModel.IsControlCenterOpen)
            {
                var cc = _controlCenter?.ViewModel;
                if (cc != null) cc.FullscreenOn = _isConsoleMode;
            }
        }

        // ====================== Keyboard fallback ========================

        private void OnShellKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Escape:
                    if (_viewModel.IsControlCenterOpen)
                    {
                        CloseControlCenter();
                        e.Handled = true;
                    }
                    break;
                case Key.F11:
                    ToggleConsoleMode();
                    e.Handled = true;
                    break;
                case Key.Left:
                case Key.Right:
                case Key.Up:
                case Key.Down:
                    // Let the carousel handle arrows when it owns focus; otherwise
                    // move focus directionally through the visible tree.
                    if (!(Keyboard.FocusedElement is ListBoxItem))
                    {
                        var dir = e.Key == Key.Left ? FocusNavigationDirection.Left
                            : e.Key == Key.Right ? FocusNavigationDirection.Right
                            : e.Key == Key.Up ? FocusNavigationDirection.Up
                            : FocusNavigationDirection.Down;
                        if (MoveFocus(dir))
                        {
                            e.Handled = true;
                        }
                    }
                    break;
            }
        }

        private bool MoveFocus(FocusNavigationDirection direction)
        {
            try
            {
                var source = Keyboard.FocusedElement as UIElement;
                if (source == null)
                {
                    source = SectionCarousel;
                }
                var predicted = source.PredictFocus(direction) as UIElement;
                if (predicted == null || ReferenceEquals(predicted, source)) return false;
                predicted.Focus();
                ServiceHub.Audio.Play(InterfaceSound.Focus);
                return true;
            }
            catch
            {
                return false;
            }
        }

        // ====================== Controller routing =======================

        private void OnControllerAction(ControllerAction action)
        {
            // Never process controller input while MANJAR is not the active window:
            // the game always owns the controller after launch.
            if (!IsActive && action != ControllerAction.None) return;

            switch (action)
            {
                case ControllerAction.Left:
                    MoveFocusOrCarousel(FocusNavigationDirection.Left);
                    break;
                case ControllerAction.Right:
                    MoveFocusOrCarousel(FocusNavigationDirection.Right);
                    break;
                case ControllerAction.Up:
                    MoveFocus(FocusNavigationDirection.Up);
                    break;
                case ControllerAction.Down:
                    MoveFocus(FocusNavigationDirection.Down);
                    break;
                case ControllerAction.Select:
                    InvokeFocused();
                    break;
                case ControllerAction.Back:
                    if (_viewModel.IsControlCenterOpen)
                    {
                        CloseControlCenter();
                    }
                    else if (_viewModel.SelectedPage != PageKind.Dashboard)
                    {
                        _viewModel.SelectedPage = PageKind.Dashboard;
                        ServiceHub.Audio.Play(InterfaceSound.Back);
                    }
                    else
                    {
                        ServiceHub.Audio.Play(InterfaceSound.Back);
                    }
                    break;
                case ControllerAction.ContextAction:
                    // Reserved for a future context menu; plays a soft cue only.
                    ServiceHub.Audio.Play(InterfaceSound.Focus);
                    break;
                case ControllerAction.QuickSettings:
                case ControllerAction.ControlCenter:
                    ToggleControlCenter();
                    break;
            }
        }

        private void MoveFocusOrCarousel(FocusNavigationDirection direction)
        {
            if (Keyboard.FocusedElement is ListBoxItem item)
            {
                // Carousel owns focus: move selection left/right.
                var index = SectionCarousel.SelectedIndex;
                var count = SectionCarousel.Items.Count;
                var next = direction == FocusNavigationDirection.Right ? index + 1 : index - 1;
                if (next >= 0 && next < count)
                {
                    SectionCarousel.SelectedIndex = next;
                    if (SectionCarousel.ItemContainerGenerator.ContainerFromIndex(next) is ListBoxItem containerItem)
                    {
                        containerItem.Focus();
                    }
                    ServiceHub.Audio.Play(InterfaceSound.Navigate);
                }
                return;
            }
            if (!MoveFocus(direction))
            {
                // Fall back to section movement for page-edge navigation.
                if (direction == FocusNavigationDirection.Left || direction == FocusNavigationDirection.Right)
                {
                    var index = SectionCarousel.SelectedIndex;
                    var count = SectionCarousel.Items.Count;
                    var next = direction == FocusNavigationDirection.Right ? index + 1 : index - 1;
                    if (next >= 0 && next < count)
                    {
                        SectionCarousel.SelectedIndex = next;
                        ServiceHub.Audio.Play(InterfaceSound.Navigate);
                    }
                }
            }
        }

        private void InvokeFocused()
        {
            try
            {
                if (Keyboard.FocusedElement is ButtonBase button)
                {
                    var peer = ButtonBaseAutomationPeer.CreatePeerForElement(button) as ButtonAutomationPeer;
                    if (peer != null)
                    {
                        ((System.Windows.Automation.Provider.IInvokeProvider)peer).Invoke();
                    }
                    else
                    {
                        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    }
                    ServiceHub.Audio.Play(InterfaceSound.Select);
                    ServiceHub.Controller.PulseSelection();
                    return;
                }
                if (Keyboard.FocusedElement is ListBoxItem carouselItem)
                {
                    carouselItem.IsSelected = true;
                    ServiceHub.Audio.Play(InterfaceSound.Select);
                    ServiceHub.Controller.PulseSelection();
                    return;
                }
                if (Keyboard.FocusedElement is ToggleButton toggle)
                {
                    toggle.IsChecked = !toggle.IsChecked;
                    ServiceHub.Audio.Play(InterfaceSound.Select);
                    return;
                }
                if (Keyboard.FocusedElement is Slider)
                {
                    ServiceHub.Audio.Play(InterfaceSound.Focus);
                }
            }
            catch
            {
            }
        }

        // ======================== Window state ===========================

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

        private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
