$ErrorActionPreference = "Stop"

$distDir = if (Test-Path (Join-Path $PSScriptRoot "FileConverter.ContextMenu.msix")) {
    $PSScriptRoot
} else {
    Join-Path (Split-Path -Parent $PSScriptRoot) "dist"
}

$msixPath = Join-Path $distDir "FileConverter.ContextMenu.msix"
$cerPath = Join-Path $distDir "FileConverter.ContextMenu.cer"
$exePath = Join-Path $distDir "FileConverter.Windows.exe"

if (-not (Test-Path $msixPath)) {
    throw "Sparse MSIX package not found at: $msixPath"
}

# 1. Register classic HKCU context menu ("Show more options" / Windows 10)
$rootKey = "HKCU:\Software\Classes\*\shell\FileConverter"
New-Item -Path $rootKey -Force | Out-Null
Set-ItemProperty -Path $rootKey -Name "MUIVerb" -Value "FileConverter"
Set-ItemProperty -Path $rootKey -Name "Icon" -Value "`"$exePath`",0"
Set-ItemProperty -Path $rootKey -Name "SubCommands" -Value ""

$verbs = @(
    @{ Key = "01_ConvertToPdf"; Title = "Convert to PDF"; Cmd = "`"$exePath`" --shell-action quick-convert --to pdf `"%1`"" },
    @{ Key = "02_PhotosToPdf";  Title = "Combine Photos to Single PDF…"; Cmd = "`"$exePath`" --shell-action photos-to-pdf `"%1`"" },
    @{ Key = "03_PdfToDocx";    Title = "Convert PDF to Word (DOCX)"; Cmd = "`"$exePath`" --shell-action quick-convert --to docx `"%1`"" },
    @{ Key = "04_OpenInApp";    Title = "Open in FileConverter"; Cmd = "`"$exePath`" --shell-action open `"%1`"" }
)

foreach ($v in $verbs) {
    $vPath = Join-Path $rootKey "shell\$($v.Key)"
    $cPath = Join-Path $vPath "command"
    New-Item -Path $cPath -Force | Out-Null
    Set-ItemProperty -Path $vPath -Name "MUIVerb" -Value $v.Title
    Set-ItemProperty -Path $cPath -Name "(default)" -Value $v.Cmd
}

# 2. Ensure certificate is trusted in LocalMachine\TrustedPeople (prompts UAC once if needed)
$certObj = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($cerPath)
$trusted = Get-ChildItem Cert:\LocalMachine\TrustedPeople -ErrorAction SilentlyContinue | Where-Object { $_.Thumbprint -eq $certObj.Thumbprint }

if (-not $trusted) {
    Write-Host "Requesting one-time Administrator permission to trust local package certificate..." -ForegroundColor Cyan
    $escapedCer = $cerPath.Replace("'", "''")
    $cmd = "Import-Certificate -FilePath '$escapedCer' -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null"
    $proc = Start-Process powershell.exe -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command `"$cmd`"" -Wait -PassThru
    if ($proc.ExitCode -ne 0) {
        throw "Administrator certificate trust failed with exit code $($proc.ExitCode)."
    }
}

# 3. Register Sparse MSIX Package for the current Windows 11 user
Get-AppxPackage -Name "BayramaliCakmakci.FileConverter" | Remove-AppxPackage -ErrorAction SilentlyContinue
Add-AppxPackage -Path $msixPath -ExternalLocation $distDir

# 4. Restart Explorer so Windows 11 refreshes top-level context menu extensions immediately
Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400
if (-not (Get-Process -Name explorer -ErrorAction SilentlyContinue)) {
    Start-Process explorer.exe
}

Write-Host "FileConverter has been added to the primary Windows 11 right-click menu!" -ForegroundColor Green
