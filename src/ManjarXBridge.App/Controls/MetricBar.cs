using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ManjarXBridge.App.Controls
{
    /// <summary>
    /// Labeled metric bar. When Percent is null the bar renders empty and shows the
    /// "Not available" note instead of inventing a value.
    /// </summary>
    public sealed class MetricBar : Control
    {
        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
            nameof(Title), typeof(string), typeof(MetricBar), new PropertyMetadata(""));

        public static readonly DependencyProperty ValueTextProperty = DependencyProperty.Register(
            nameof(ValueText), typeof(string), typeof(MetricBar), new PropertyMetadata("N/A"));

        public static readonly DependencyProperty PercentProperty = DependencyProperty.Register(
            nameof(Percent), typeof(double?), typeof(MetricBar), new PropertyMetadata(null, OnPercentChanged));

        public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(
            nameof(BarBrush), typeof(Brush), typeof(MetricBar),
            new PropertyMetadata(default(Brush), OnPercentChanged));

        public static readonly DependencyProperty IsIndeterminateProperty = DependencyProperty.Register(
            nameof(IsIndeterminate), typeof(bool), typeof(MetricBar), new PropertyMetadata(false));

        public static readonly DependencyProperty HasValueProperty = DependencyProperty.Register(
            nameof(HasValue), typeof(bool), typeof(MetricBar), new PropertyMetadata(false));

        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public string ValueText { get => (string)GetValue(ValueTextProperty); set => SetValue(ValueTextProperty, value); }
        public double? Percent { get => (double?)GetValue(PercentProperty); set => SetValue(PercentProperty, value); }
        public Brush BarBrush { get => (Brush)GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }
        public bool IsIndeterminate { get => (bool)GetValue(IsIndeterminateProperty); set => SetValue(IsIndeterminateProperty, value); }
        public bool HasValue { get => (bool)GetValue(HasValueProperty); set => SetValue(HasValueProperty, value); }

        // WPF requires DefaultStyleKey metadata overrides to happen exactly ONCE per type,
        // in a STATIC constructor. Doing it per-instance throws on the second instance
        // ("metadata ... is already overridden"), which crashed the launcher at startup.
        static MetricBar()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(MetricBar),
                new FrameworkPropertyMetadata(typeof(MetricBar)));
        }

        public MetricBar()
        {
            // Default BarBrush is provided by the style (DynamicResource AccentBrush) so it
            // follows the active accent theme. No work needed in the constructor.
        }

        private static void OnPercentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((MetricBar)d).UpdateState();
        }

        private void UpdateState()
        {
            HasValue = Percent.HasValue;
            if (Percent.HasValue)
            {
                ValueText = Math.Round(Percent.Value) + "%";
            }
        }
    }
}
