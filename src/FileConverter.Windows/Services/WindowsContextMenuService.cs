using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace FileConverter.Windows.Services
{
    public sealed class WindowsContextMenuService : IContextMenuService
    {
        public const string PackageIdentityName = "BayramaliCakmakci.FileConverter";
        private const string ClassicShellKeyPath = @"Software\Classes\*\shell\FileConverter";
        private const string AppModelPackagesKeyPath = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        private const int ShcneAssocChanged = 0x08000000;
        private const uint ShcnfIdList = 0x0000;

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, uint uFlags, nint dwItem1, nint dwItem2);

        public ContextMenuStatus GetStatus()
        {
            bool win11Registered = IsSparsePackageInstalled();
            bool classicRegistered = IsClassicShellRegistered();

            string appDir = ResolveAppDirectory();
            bool hasSparseAssets =
                File.Exists(Path.Combine(appDir, "FileConverter.ContextMenu.msix")) &&
                File.Exists(Path.Combine(appDir, "FileConverter.ShellExtension.dll"));

            return new ContextMenuStatus(win11Registered, classicRegistered, hasSparseAssets);
        }

        public async Task<string> RegisterAsync()
        {
            string appDir = ResolveAppDirectory();
            string exePath = Path.Combine(appDir, "FileConverter.Windows.exe");
            if (!File.Exists(exePath))
            {
                throw new FileNotFoundException("Could not locate FileConverter.Windows.exe in the application folder.", exePath);
            }

            RegisterClassicContextMenu(exePath);

            string msixPath = Path.Combine(appDir, "FileConverter.ContextMenu.msix");
            string cerPath = Path.Combine(appDir, "FileConverter.ContextMenu.cer");
            string dllPath = Path.Combine(appDir, "FileConverter.ShellExtension.dll");

            if (File.Exists(msixPath) && File.Exists(dllPath))
            {
                if (File.Exists(cerPath) && !IsCertificateTrustedInLocalMachine(cerPath))
                {
                    await ImportCertificateElevatedAsync(cerPath).ConfigureAwait(false);
                }

                await RegisterSparsePackageForCurrentUserAsync(msixPath, appDir).ConfigureAwait(false);
                NotifyShellChanged();
                RestartWindowsExplorer();
                return "Added 'FileConverter >' to the primary Windows 11 right-click menu!";
            }

            NotifyShellChanged();
            return "Added 'FileConverter >' to the classic right-click menu. Run from the published dist folder to enable the top-level Windows 11 menu.";
        }

        public async Task<string> UnregisterAsync()
        {
            UnregisterClassicContextMenu();

            if (IsSparsePackageInstalled())
            {
                await RemoveSparsePackageForCurrentUserAsync().ConfigureAwait(false);
            }

            NotifyShellChanged();
            return "Removed FileConverter from the Windows Explorer right-click menu.";
        }

        private static string ResolveAppDirectory()
        {
            return AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static bool IsSparsePackageInstalled()
        {
            try
            {
                using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(AppModelPackagesKeyPath, writable: false))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    return key.GetSubKeyNames().Any(name =>
                        name.StartsWith(PackageIdentityName + "_", StringComparison.OrdinalIgnoreCase));
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool IsClassicShellRegistered()
        {
            try
            {
                using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(ClassicShellKeyPath, writable: false))
                {
                    return key != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool IsCertificateTrustedInLocalMachine(string cerPath)
        {
            try
            {
                using (X509Certificate2 cert = X509CertificateLoader.LoadCertificateFromFile(cerPath))
                using (var store = new X509Store(StoreName.TrustedPeople, StoreLocation.LocalMachine))
                {
                    store.Open(OpenFlags.ReadOnly);
                    X509Certificate2Collection matches = store.Certificates.Find(
                        X509FindType.FindByThumbprint,
                        cert.Thumbprint,
                        validOnly: false);
                    return matches.Count > 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static Task ImportCertificateElevatedAsync(string cerPath)
        {
            return Task.Run(() =>
            {
                string escapedCer = cerPath.Replace("'", "''");
                string psCommand = $"Import-Certificate -FilePath '{escapedCer}' -CertStoreLocation 'Cert:\\LocalMachine\\TrustedPeople' | Out-Null";

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"{psCommand}\"",
                    Verb = "runas",
                    UseShellExecute = true
                };

                using (Process? proc = Process.Start(psi))
                {
                    if (proc == null)
                    {
                        throw new InvalidOperationException("Failed to start elevated certificate installer.");
                    }

                    proc.WaitForExit();
                    if (proc.ExitCode != 0)
                    {
                        throw new InvalidOperationException("Certificate trust installation failed with exit code " + proc.ExitCode + ".");
                    }
                }
            });
        }

        private static Task RegisterSparsePackageForCurrentUserAsync(string msixPath, string externalDir)
        {
            return Task.Run(() =>
            {
                string escapedMsix = msixPath.Replace("'", "''");
                string escapedDir = externalDir.Replace("'", "''");
                string script =
                    $"Get-AppxPackage -Name '{PackageIdentityName}' | Remove-AppxPackage -ErrorAction SilentlyContinue; " +
                    $"Add-AppxPackage -Path '{escapedMsix}' -ExternalLocation '{escapedDir}'";

                RunPowerShellNonElevated(script);
            });
        }

        private static Task RemoveSparsePackageForCurrentUserAsync()
        {
            return Task.Run(() =>
            {
                string script = $"Get-AppxPackage -Name '{PackageIdentityName}' | Remove-AppxPackage";
                RunPowerShellNonElevated(script);
            });
        }

        private static void RunPowerShellNonElevated(string command)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add(command);

            using (Process? process = Process.Start(psi))
            {
                if (process == null)
                {
                    throw new InvalidOperationException("Failed to start PowerShell.");
                }

                string stdErr = process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        string.IsNullOrWhiteSpace(stdErr)
                            ? $"Package deployment exited with code {process.ExitCode}."
                            : stdErr.Trim());
                }
            }
        }

        private static void RegisterClassicContextMenu(string exePath)
        {
            using (RegistryKey root = Registry.CurrentUser.CreateSubKey(ClassicShellKeyPath))
            {
                root.SetValue("MUIVerb", "FileConverter");
                root.SetValue("Icon", $"\"{exePath}\",0");
                root.SetValue("SubCommands", string.Empty);

                CreateSubVerb(root, "01_ConvertToPdf", "Convert to PDF", $"\"{exePath}\" --shell-action quick-convert --to pdf \"%1\"");
                CreateSubVerb(root, "02_PhotosToPdf", "Combine Photos to Single PDF…", $"\"{exePath}\" --shell-action photos-to-pdf \"%1\"");
                CreateSubVerb(root, "03_PdfToDocx", "Convert PDF to Word (DOCX)", $"\"{exePath}\" --shell-action quick-convert --to docx \"%1\"");
                CreateSubVerb(root, "04_OpenInApp", "Open in FileConverter", $"\"{exePath}\" --shell-action open \"%1\"");
            }
        }

        private static void CreateSubVerb(RegistryKey parent, string keyName, string title, string commandLine)
        {
            using (RegistryKey verbKey = parent.CreateSubKey($@"shell\{keyName}"))
            {
                verbKey.SetValue("MUIVerb", title);
                using (RegistryKey cmdKey = verbKey.CreateSubKey("command"))
                {
                    cmdKey.SetValue(null, commandLine);
                }
            }
        }

        private static void UnregisterClassicContextMenu()
        {
            Registry.CurrentUser.DeleteSubKeyTree(ClassicShellKeyPath, throwOnMissingSubKey: false);
        }

        private static void NotifyShellChanged()
        {
            try
            {
                SHChangeNotify(ShcneAssocChanged, ShcnfIdList, nint.Zero, nint.Zero);
            }
            catch
            {
            }
        }

        private static void RestartWindowsExplorer()
        {
            try
            {
                foreach (Process explorer in Process.GetProcessesByName("explorer"))
                {
                    try
                    {
                        explorer.Kill();
                        explorer.WaitForExit(3000);
                    }
                    catch
                    {
                    }
                    finally
                    {
                        explorer.Dispose();
                    }
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }
    }
}
