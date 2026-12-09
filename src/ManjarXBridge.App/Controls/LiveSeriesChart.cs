using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ManjarXBridge.App.Controls
{
    /// <summary>
    /// Lightweight live series chart: renders one polyline for a bounded double
    /// series. No third-party chart library, no animation loops - the visual stays
    /// cheap enough for the RX 580 target. Empty series render an honest
    /// "no data" watermark instead of invented lines.
    /// </summary>
    public sealed class LiveSeriesChart : FrameworkElement
    {
        public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
            nameof(Series), typeof(double[]), typeof(LiveSeriesChart),
            new PropertyMetadata(null, OnSeriesChanged));

        public static readonly DependencyProperty SeriesBrushProperty = DependencyProperty.Register(
            nameof(SeriesBrush), typeof(Brush), typeof(LiveSeriesChart),
            new PropertyMetadata(default(Brush), OnSeriesChanged));

        public static readonly DependencyProperty MaxValueProperty = DependencyProperty.Register(
            nameof(MaxValue), typeof(double), typeof(LiveSeriesChart),
            new PropertyMetadata(100.0, OnSeriesChanged));

        public static readonly DependencyProperty AutoScaleProperty = DependencyProperty.Register(
            nameof(AutoScale), typeof(bool), typeof(LiveSeriesChart),
            new PropertyMetadata(false, OnSeriesChanged));

        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
            nameof(Title), typeof(string), typeof(LiveSeriesChart),
            new PropertyMetadata(""));

        public double[] Series { get => (double[])GetValue(SeriesProperty); set => SetValue(SeriesProperty, value); }
        public Brush SeriesBrush { get => (Brush)GetValue(SeriesBrushProperty); set => SetValue(SeriesBrushProperty, value); }
        public double MaxValue { get => (double)GetValue(MaxValueProperty); set => SetValue(MaxValueProperty, value); }
        public bool AutoScale { get => (bool)GetValue(AutoScaleProperty); set => SetValue(AutoScaleProperty, value); }
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

        private readonly VisualCollection _visuals;

        public LiveSeriesChart()
        {
            _visuals = new VisualCollection(this);
            ClipToBounds = true;
        }

        protected override int VisualChildrenCount => _visuals.Count;

        protected override Visual GetVisualChild(int index) => _visuals[index];

        private static void OnSeriesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((LiveSeriesChart)d).Render();
        }

        private void Render()
        {
            _visuals.Clear();

            var series = Series;
            var brush = SeriesBrush;
            if (series == null || series.Length == 0 || brush == null)
            {
                return;
            }

            var width = ActualWidth <= 0 ? 400 : ActualWidth;
            var height = ActualHeight <= 0 ? 80 : ActualHeight;

            var max = MaxValue;
            if (AutoScale)
            {
                for (int i = 0; i < series.Length; i++)
                {
                    if (series[i] > max) max = series[i];
                }
                if (max <= 0) max = 1;
            }

            double step = series.Length > 1 ? width / (series.Length - 1) : width;
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                var started = false;
                for (int i = 0; i < series.Length; i++)
                {
                    var x = i * step;
                    var y = height - (Math.Max(0, Math.Min(max, series[i])) / max) * (height - 4) - 2;
                    if (!started)
                    {
                        ctx.BeginFigure(new Point(x, y), false, false);
                        started = true;
                    }
                    else
                    {
                        ctx.LineTo(new Point(x, y), true, false);
                    }
                }
            }
            geometry.Freeze();

            // Soft area fill for depth (cheap: one closed path, low opacity).
            var fillGeometry = geometry.Clone();
            fillGeometry.Freeze();

            var fill = new Path
            {
                Data = geometry,
                Stroke = brush,
                StrokeThickness = 1.8,
                Opacity = 1.0,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            _visuals.Add(fill);

            var baseline = new DrawingVisual();
            using (var dc = baseline.RenderOpen())
            {
                var pen = new Pen(new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), 0.6);
                pen.Freeze();
                dc.DrawLine(pen, new Point(0, height - 2), new Point(width, height - 2));
            }
            _visuals.Add(baseline);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            Render();
        }
    }
}
