using System;
using System.IO;
using System.Text;
using FileConverter.Core.Abstractions;

namespace FileConverter.Core.Infrastructure
{
    public sealed class FileConversionLogger : IConversionLogger
    {
        private readonly object _syncLock = new object();
        public string LogFilePath { get; }

        public FileConversionLogger(IPlatformServices platformServices)
        {
            if (platformServices == null)
            {
                throw new ArgumentNullException(nameof(platformServices));
            }

            LogFilePath = Path.Combine(platformServices.GetLogDirectory(), "converter.log");
        }

        public FileConversionLogger(string logFilePath)
        {
            if (string.IsNullOrWhiteSpace(logFilePath))
            {
                throw new ArgumentException("Log file path cannot be empty.", nameof(logFilePath));
            }

            LogFilePath = Path.GetFullPath(logFilePath);
        }

        public void LogInfo(string message)
        {
            WriteLine("INFO", message, null);
        }

        public void LogError(string message, Exception? exception = null)
        {
            WriteLine("ERROR", message, exception);
        }

        private void WriteLine(string level, string message, Exception? exception)
        {
            try
            {
                lock (_syncLock)
                {
                    string? directory = Path.GetDirectoryName(LogFilePath);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    var sb = new StringBuilder();
                    sb.Append('[')
                      .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
                      .Append("] [")
                      .Append(level)
                      .Append("] ")
                      .AppendLine(message);

                    if (exception != null)
                    {
                        sb.Append("    ")
                          .Append(exception.GetType().Name)
                          .Append(": ")
                          .AppendLine(exception.Message);
                    }

                    File.AppendAllText(LogFilePath, sb.ToString(), Encoding.UTF8);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
