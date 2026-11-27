using System;
using System.IO;
using System.Text.Json;
using FileConverter.Core.Abstractions;
using FileConverter.Windows.Models;

namespace FileConverter.Windows.Services
{
    public interface IAppSettingsService
    {
        string SettingsFilePath { get; }

        AppSettings Load();

        void Save(AppSettings settings);
    }

    public sealed class JsonAppSettingsService : IAppSettingsService
    {
        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        private readonly IPlatformServices _platformServices;

        public string SettingsFilePath { get; }

        public JsonAppSettingsService(IPlatformServices platformServices)
        {
            _platformServices = platformServices ?? throw new ArgumentNullException(nameof(platformServices));
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            SettingsFilePath = Path.Combine(appData, "FileConverter", "settings.json");
        }

        public AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
                    if (loaded != null)
                    {
                        if (string.IsNullOrWhiteSpace(loaded.DefaultOutputDirectory))
                        {
                            loaded.DefaultOutputDirectory = _platformServices.GetDefaultOutputDirectory();
                        }

                        return loaded;
                    }
                }
            }
            catch (IOException)
            {
            }
            catch (JsonException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return new AppSettings
            {
                IsDarkMode = false,
                DefaultOutputDirectory = _platformServices.GetDefaultOutputDirectory(),
                OpenFolderAfterConversion = false
            };
        }

        public void Save(AppSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            string? directory = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(settings, SerializerOptions);
            File.WriteAllText(SettingsFilePath, json);
        }
    }
}
