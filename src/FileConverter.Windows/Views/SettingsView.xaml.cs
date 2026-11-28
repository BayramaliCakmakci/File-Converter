using System;
using System.Windows;
using System.Windows.Controls;
using FileConverter.Core.Abstractions;
using FileConverter.Windows.Models;
using FileConverter.Windows.Services;
using Microsoft.Win32;

namespace FileConverter.Windows.Views
{
    public partial class SettingsView : UserControl
    {
        private IAppSettingsService? _settingsService;
        private IThemeService? _themeService;
        private IPlatformServices? _platformServices;
        private IContextMenuService? _contextMenuService;
        private AppSettings? _settings;
        private bool _isInitializing = true;

        public event Action<string>? DefaultOutputDirectoryChanged;

        public SettingsView()
        {
            InitializeComponent();
        }

        public void Initialize(
            IAppSettingsService settingsService,
            IThemeService themeService,
            IPlatformServices platformServices,
            IContextMenuService contextMenuService,
            AppSettings settings)
        {
            _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
            _themeService = themeService ?? throw new ArgumentNullException(nameof(themeService));
            _platformServices = platformServices ?? throw new ArgumentNullException(nameof(platformServices));
            _contextMenuService = contextMenuService ?? throw new ArgumentNullException(nameof(contextMenuService));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            _isInitializing = true;
            DarkThemeRadio.IsChecked = _settings.IsDarkMode;
            LightThemeRadio.IsChecked = !_settings.IsDarkMode;
            AutoOpenFolderCheckBox.IsChecked = _settings.OpenFolderAfterConversion;
            SettingsOutputPathText.Text = _settings.DefaultOutputDirectory;
            SettingsSavedHint.Text = "Settings file: " + _settingsService.SettingsFilePath;
            _isInitializing = false;

            RefreshContextMenuStatus();
        }

        public void RefreshContextMenuStatus()
        {
            if (_contextMenuService == null)
            {
                return;
            }

            ContextMenuStatus status = _contextMenuService.GetStatus();
            if (status.IsWin11SparseRegistered)
            {
                ContextMenuStatusText.Text = "Status: Active in Windows 11 primary right-click menu (and classic menu).";
            }
            else if (status.IsClassicRegistryRegistered)
            {
                ContextMenuStatusText.Text = "Status: Registered in classic right-click menu ('Show more options').";
            }
            else
            {
                ContextMenuStatusText.Text = "Status: Not registered in Windows Explorer right-click menu.";
            }

            UnregisterContextMenuButton.IsEnabled = status.IsAnyRegistered;
        }

        private async void RegisterContextMenu(object sender, RoutedEventArgs e)
        {
            if (_contextMenuService == null)
            {
                return;
            }

            SetContextMenuButtonsEnabled(false);
            ContextMenuStatusText.Text = "Registering Windows Explorer context menu…";

            try
            {
                string message = await _contextMenuService.RegisterAsync();
                RefreshContextMenuStatus();
                ContextMenuStatusText.Text = message;
            }
            catch (Exception ex)
            {
                RefreshContextMenuStatus();
                MessageBox.Show(ex.Message, "Right-Click Menu Registration", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                SetContextMenuButtonsEnabled(true);
            }
        }

        private async void UnregisterContextMenu(object sender, RoutedEventArgs e)
        {
            if (_contextMenuService == null)
            {
                return;
            }

            SetContextMenuButtonsEnabled(false);
            ContextMenuStatusText.Text = "Removing context menu registration…";

            try
            {
                string message = await _contextMenuService.UnregisterAsync();
                RefreshContextMenuStatus();
                ContextMenuStatusText.Text = message;
            }
            catch (Exception ex)
            {
                RefreshContextMenuStatus();
                MessageBox.Show(ex.Message, "Right-Click Menu Removal", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                SetContextMenuButtonsEnabled(true);
            }
        }

        private void SetContextMenuButtonsEnabled(bool enabled)
        {
            RegisterContextMenuButton.IsEnabled = enabled;
            if (enabled && _contextMenuService != null)
            {
                UnregisterContextMenuButton.IsEnabled = _contextMenuService.GetStatus().IsAnyRegistered;
            }
            else
            {
                UnregisterContextMenuButton.IsEnabled = false;
            }
        }

        private void OnThemeRadioChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing || _settings == null || _themeService == null)
            {
                return;
            }

            bool dark = DarkThemeRadio.IsChecked == true;
            _settings.IsDarkMode = dark;
            _themeService.ApplyTheme(dark);
            SaveSettings("Theme preference saved.");
        }

        private void OnAutoOpenChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing || _settings == null)
            {
                return;
            }

            _settings.OpenFolderAfterConversion = AutoOpenFolderCheckBox.IsChecked == true;
            SaveSettings("Conversion behavior saved.");
        }

        private void ChooseDefaultFolder(object sender, RoutedEventArgs e)
        {
            if (_settings == null)
            {
                return;
            }

            var dialog = new OpenFolderDialog
            {
                Title = "Select default output folder"
            };

            if (dialog.ShowDialog() == true)
            {
                _settings.DefaultOutputDirectory = dialog.FolderName;
                SettingsOutputPathText.Text = dialog.FolderName;
                SaveSettings("Default output folder updated.");
                DefaultOutputDirectoryChanged?.Invoke(dialog.FolderName);
            }
        }

        private void ResetDefaultFolder(object sender, RoutedEventArgs e)
        {
            if (_settings == null || _platformServices == null)
            {
                return;
            }

            string fallback = _platformServices.GetDefaultOutputDirectory();
            _settings.DefaultOutputDirectory = fallback;
            SettingsOutputPathText.Text = fallback;
            SaveSettings("Default output folder reset.");
            DefaultOutputDirectoryChanged?.Invoke(fallback);
        }

        private void SaveSettings(string message)
        {
            if (_settingsService == null || _settings == null)
            {
                return;
            }

            try
            {
                _settingsService.Save(_settings);
                SettingsSavedHint.Text = $"{message} ({_settingsService.SettingsFilePath})";
            }
            catch (Exception ex)
            {
                SettingsSavedHint.Text = "Failed to save settings: " + ex.Message;
            }
        }
    }
}
