$ErrorActionPreference = "Stop"

Get-AppxPackage -Name "BayramaliCakmakci.FileConverter" | Remove-AppxPackage -ErrorAction SilentlyContinue

$rootKey = "HKCU:\Software\Classes\*\shell\FileConverter"
if (Test-Path $rootKey) {
    Remove-Item -Path $rootKey -Recurse -Force
}

Write-Host "FileConverter has been removed from the Windows Explorer right-click menu." -ForegroundColor Yellow
