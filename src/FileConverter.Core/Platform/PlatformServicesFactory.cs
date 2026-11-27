using System;
using FileConverter.Core.Abstractions;

namespace FileConverter.Core.Platform
{
    public static class PlatformServicesFactory
    {
        public static IPlatformServices CreateForCurrentOS()
        {
            if (OperatingSystem.IsWindows())
            {
                return new WindowsPlatformServices();
            }

            if (OperatingSystem.IsMacOS())
            {
                return new MacOsPlatformServices();
            }

            if (OperatingSystem.IsLinux())
            {
                return new LinuxPlatformServices();
            }

            throw new PlatformNotSupportedException("Current operating system is not supported.");
        }
    }
}
