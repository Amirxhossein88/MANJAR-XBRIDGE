using System;
using System.Windows;
using ManjarXBridge.Configuration;

namespace ManjarXBridge.App.Services
{
    /// <summary>
    /// Motion policy for the NEBULA PULSE experience. Swaps the animation duration
    /// dictionary when Reduce Motion changes, and exposes code-side duration
    /// scaling. Low-end visual mode additionally disables looping flourishes.
    /// </summary>
    public static class Motion
    {
        public static bool ReduceMotion { get; private set; }
        public static bool LowEndVisualMode { get; private set; }

        public static event Action Changed;

        /// <summary>Duration for a code-driven animation, honoring Reduce Motion.</summary>
        public static TimeSpan Duration(double normalMs)
        {
            if (ReduceMotion)
            {
                return TimeSpan.FromMilliseconds(Math.Max(1, normalMs * 0.15));
            }
            return TimeSpan.FromMilliseconds(normalMs);
        }

        /// <summary>Applies the motion settings by swapping the merged Motion.* dictionary.</summary>
        public static void Apply(ExperienceSettings settings)
        {
            ReduceMotion = settings?.ReduceMotion == true;
            LowEndVisualMode = settings?.LowEndVisualMode == true;

            var app = Application.Current;
            if (app == null) return;

            var dictionaries = app.Resources.MergedDictionaries;
            var target = ReduceMotion ? "Themes/Motion.Reduced.xaml" : "Themes/Motion.Normal.xaml";

            var oldIndex = -1;
            for (int i = 0; i < dictionaries.Count; i++)
            {
                var src = dictionaries[i].Source != null ? dictionaries[i].Source.OriginalString : null;
                if (src != null && src.IndexOf("Motion.", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    oldIndex = i;
                    break;
                }
            }

            var uri = new Uri(target, UriKind.Relative);
            if (oldIndex >= 0)
            {
                dictionaries.RemoveAt(oldIndex);
                dictionaries.Insert(oldIndex, new ResourceDictionary { Source = uri });
            }
            else
            {
                dictionaries.Add(new ResourceDictionary { Source = uri });
            }

            Changed?.Invoke();
        }
    }
}
