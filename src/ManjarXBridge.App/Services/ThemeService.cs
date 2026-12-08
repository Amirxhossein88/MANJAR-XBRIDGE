using System;
using System.Linq;
using System.Windows;
using ManjarXBridge.Logging;

namespace ManjarXBridge.App.Services
{
    /// <summary>
    /// Swaps palette and accent dictionaries at runtime and persists the choice.
    /// </summary>
    public sealed class ThemeService
    {
        public static readonly string[] WindowThemes = { "Obsidian", "Carbon", "Nebula" };
        public static readonly string[] Accents = { "VioletPulse", "UltraViolet", "MagentaStorm", "IrisBlue" };

        public event Action ThemeChanged;

        public string CurrentTheme { get; private set; } = "Obsidian";
        public string CurrentAccent { get; private set; } = "VioletPulse";

        public void Apply(string windowTheme, string accent)
        {
            var dictionaries = Application.Current.Resources.MergedDictionaries;

            if (!string.IsNullOrWhiteSpace(windowTheme) && windowTheme != CurrentTheme &&
                WindowThemes.Contains(windowTheme, StringComparer.OrdinalIgnoreCase))
            {
                ReplaceDictionary(dictionaries, "Palette.", "Themes/Palette." + windowTheme + ".xaml");
                CurrentTheme = windowTheme;
            }

            if (!string.IsNullOrWhiteSpace(accent) && accent != CurrentAccent &&
                Accents.Contains(accent, StringComparer.OrdinalIgnoreCase))
            {
                ReplaceDictionary(dictionaries, "Accent.", "Themes/Accent." + accent + ".xaml");
                CurrentAccent = accent;
            }

            ThemeChanged?.Invoke();
        }

        private static void ReplaceDictionary(System.Collections.ObjectModel.Collection<ResourceDictionary> dictionaries,
            string sourceMarker, string newSource)
        {
            var uri = new Uri(newSource, UriKind.Relative);
            var oldIndex = -1;
            for (int i = 0; i < dictionaries.Count; i++)
            {
                var src = dictionaries[i].Source != null ? dictionaries[i].Source.OriginalString : null;
                if (src != null && src.IndexOf(sourceMarker, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    oldIndex = i;
                    break;
                }
            }
            if (oldIndex >= 0)
            {
                dictionaries.RemoveAt(oldIndex);
                dictionaries.Insert(oldIndex, new ResourceDictionary { Source = uri });
            }
            else
            {
                dictionaries.Insert(0, new ResourceDictionary { Source = uri });
            }
        }
    }
}
