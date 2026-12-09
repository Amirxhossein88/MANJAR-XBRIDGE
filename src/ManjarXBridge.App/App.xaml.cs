using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.Views;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            try
            {
                ServiceHub.Init();

                var settings = ServiceHub.Settings.Current;
                ServiceHub.Themes.Apply(settings.Theme.WindowTheme, settings.Theme.Accent);
                ManjarXBridge.App.Services.Motion.Apply(settings.Experience);

                var mainWindow = new MainWindow();
                MainWindow = mainWindow;
                mainWindow.Show();

                ServiceHub.LiveTick.Start(2);
                ServiceHub.Controller.Start();

                if (settings.General.AutoDetectOnStart)
                {
                    _ = ServiceHub.SystemState.RefreshAsync();
                }

                ServiceHub.Log.Info("app", "Startup complete.");
            }
            catch (Exception ex)
            {
                ServiceHub.Log?.Fatal("app", "Startup failed.", ex);
                MessageBox.Show(
                    "MANJAR XBRIDGE failed to start.\n\n" + ex.Message + "\n\nDetails were written to the launcher log.",
                    "MANJAR XBRIDGE", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try { ServiceHub.Shutdown(); } catch { }
            base.OnExit(e);
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            ServiceHub.Log?.Error("app", "Unhandled UI exception.", e.Exception);
            e.Handled = true;
            ShowCrashDialog(e.Exception);
        }

        private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            ServiceHub.Log?.Fatal("app", "Unhandled domain exception.", e.ExceptionObject as Exception);
        }

        private void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            ServiceHub.Log?.Error("app", "Unobserved task exception.", e.Exception);
            e.SetObserved();
        }

        private void ShowCrashDialog(Exception ex)
        {
            try
            {
                var message = "An unexpected error occurred and was logged.\n\n" + (ex?.Message ?? "Unknown error.");
                if (MainWindow != null && ServiceHub.Dialogs != null)
                {
                    ServiceHub.Dialogs.Alert("Unexpected error", message);
                }
                else
                {
                    MessageBox.Show(message, "MANJAR XBRIDGE", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch
            {
            }
        }
    }
}
