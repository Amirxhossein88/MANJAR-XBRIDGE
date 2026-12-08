using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ManjarXBridge.App.Models;

namespace ManjarXBridge.App.Controls
{
    /// <summary>Small pill chip with a colored status dot.</summary>
    public sealed class StatusChip : Control
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
            nameof(Text), typeof(string), typeof(StatusChip), new PropertyMetadata(""));

        public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(
            nameof(Tone), typeof(StatusTone), typeof(StatusChip),
            new PropertyMetadata(StatusTone.Neutral, OnToneChanged));

        public static readonly DependencyProperty DotBrushProperty = DependencyProperty.Register(
            nameof(DotBrush), typeof(Brush), typeof(StatusChip), new PropertyMetadata(default(Brush)));

        public string Text
        {
            get => (string)GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        public StatusTone Tone
        {
            get => (StatusTone)GetValue(ToneProperty);
            set => SetValue(ToneProperty, value);
        }

        public Brush DotBrush
        {
            get => (Brush)GetValue(DotBrushProperty);
            set => SetValue(DotBrushProperty, value);
        }

        // WPF requires DefaultStyleKey metadata overrides to happen exactly ONCE per type,
        // in a STATIC constructor. Doing it per-instance throws on the second instance.
        static StatusChip()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(StatusChip),
                new FrameworkPropertyMetadata(typeof(StatusChip)));
        }

        public StatusChip()
        {
            UpdateDot();
        }

        private static void OnToneChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((StatusChip)d).UpdateDot();
        }

        private void UpdateDot()
        {
            var app = Application.Current;
            string key;
            switch (Tone)
            {
                case StatusTone.Success: key = "SuccessBrush"; break;
                case StatusTone.Warning: key = "WarnBrush"; break;
                case StatusTone.Danger: key = "DangerBrush"; break;
                case StatusTone.Accent: key = "AccentBrush"; break;
                default: key = "Text3Brush"; break;
            }
            DotBrush = app?.TryFindResource(key) as Brush ?? Brushes.Gray;
        }
    }
}
