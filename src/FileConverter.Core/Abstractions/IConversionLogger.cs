using System;

namespace FileConverter.Core.Abstractions
{
    public interface IConversionLogger
    {
        void LogInfo(string message);

        void LogError(string message, Exception? exception = null);
    }
}
