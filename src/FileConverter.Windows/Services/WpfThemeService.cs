using System;
using System.Collections.ObjectModel;
using System.Windows;

namespace FileConverter.Windows.Services
{
    public interface IThemeService
    {
        void ApplyTheme(bool isDarkMode);
    }

    public sealed class WpfThemeService : IThemeService
    {
        private const string LightThemeUri = "Themes/LightTheme.xaml";
        private const string DarkThemeUri = "Themes/DarkTheme.xaml";

        public void ApplyTheme(bool isDarkMode)
        {
            if (Application.Current == null)
            {
                return;
            }

            Collection<ResourceDictionary> merged = Application.Current.Resources.MergedDictionaries;
            var newTheme = new ResourceDictionary
            {
                Source = new Uri(isDarkMode ? DarkThemeUri : LightThemeUri, UriKind.Relative)
            };

            for (int i = merged.Count - 1; i >= 0; i--)
            {
                string? source = merged[i].Source?.OriginalString;
                if (source != null &&
                    (source.EndsWith(LightThemeUri, StringComparison.OrdinalIgnoreCase) ||
                     source.EndsWith(DarkThemeUri, StringComparison.OrdinalIgnoreCase)))
                {
                    merged.RemoveAt(i);
                }
            }

            merged.Insert(0, newTheme);
        }
    }
}
