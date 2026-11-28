$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$distDir = Join-Path $repoRoot "dist"
$sparseDir = Join-Path $repoRoot "packaging\SparsePackage"
$assetsDir = Join-Path $sparseDir "Assets"

New-Item -ItemType Directory -Path $distDir -Force | Out-Null
New-Item -ItemType Directory -Path $assetsDir -Force | Out-Null

# 1. Generate clean PNG logos for the Sparse MSIX manifest if missing
Add-Type -AssemblyName System.Drawing
function New-AppLogoPng([string]$Path, [int]$Size) {
    $bmp = New-Object System.Drawing.Bitmap($Size, $Size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $margin = [int][Math]::Round($Size * 0.08)
    $rectSize = $Size - ($margin * 2)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point(0, 0)),
        (New-Object System.Drawing.Point($Size, $Size)),
        [System.Drawing.Color]::FromArgb(255, 37, 99, 235),
        [System.Drawing.Color]::FromArgb(255, 29, 78, 216))
    $g.FillEllipse($brush, $margin, $margin, $rectSize, $rectSize)

    $fontSize = [single]($Size * 0.36)
    $font = New-Object System.Drawing.Font("Segoe UI", $fontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $g.DrawString("FC", $font, [System.Drawing.Brushes]::White, (New-Object System.Drawing.RectangleF(0, 0, $Size, $Size)), $sf)

    $bmp.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    $sf.Dispose()
    $font.Dispose()
    $brush.Dispose()
    $g.Dispose()
    $bmp.Dispose()
}

New-AppLogoPng -Path (Join-Path $assetsDir "StoreLogo.png") -Size 50
New-AppLogoPng -Path (Join-Path $assetsDir "Square44x44Logo.png") -Size 44
New-AppLogoPng -Path (Join-Path $assetsDir "Square150x150Logo.png") -Size 150

# 2. Clean and publish WPF Desktop App to dist/
Get-ChildItem -Path $distDir -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force
dotnet publish (Join-Path $repoRoot "src\FileConverter.Windows\FileConverter.Windows.csproj") -c Release -p:OutputPath=obj\ReleasePublish\ -o $distDir
if ($LASTEXITCODE -ne 0) { throw "WPF dotnet publish failed with exit code $LASTEXITCODE" }
Remove-Item -Path (Join-Path $repoRoot "src\FileConverter.Core\obj\ReleasePublish"), (Join-Path $repoRoot "src\FileConverter.Windows\obj\ReleasePublish") -Recurse -Force -ErrorAction SilentlyContinue

# 3. Publish NativeAOT Shell Extension DLL (x64) and copy native DLL into dist/
$aotOut = Join-Path $repoRoot "src\FileConverter.ShellExtension\bin\AotPublish"
if (Test-Path $aotOut) { Remove-Item -Path $aotOut -Recurse -Force }
dotnet publish (Join-Path $repoRoot "src\FileConverter.ShellExtension\FileConverter.ShellExtension.csproj") -c Release -r win-x64 -p:PublishAot=true -o $aotOut
if ($LASTEXITCODE -ne 0) { throw "NativeAOT dotnet publish failed with exit code $LASTEXITCODE" }
Copy-Item -Path (Join-Path $aotOut "FileConverter.ShellExtension.dll") -Destination (Join-Path $distDir "FileConverter.ShellExtension.dll") -Force

# 4. Pack & Sign Sparse MSIX Package
$sdkBinRoot = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
$makeAppx = Get-ChildItem -Path $sdkBinRoot -Recurse -Filter "makeappx.exe" | Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1
$signTool = Get-ChildItem -Path $sdkBinRoot -Recurse -Filter "signtool.exe" | Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1

if (-not $makeAppx -or -not $signTool) {
    throw "Windows 10/11 SDK tools (makeappx.exe / signtool.exe) were not found under $sdkBinRoot."
}

$msixPath = Join-Path $distDir "FileConverter.ContextMenu.msix"
$cerPath = Join-Path $distDir "FileConverter.ContextMenu.cer"

& $makeAppx.FullName pack /d $sparseDir /p $msixPath /nv /o | Out-Host
if ($LASTEXITCODE -ne 0) { throw "makeappx.exe failed with exit code $LASTEXITCODE" }

$subject = "CN=FileConverter Local"
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $subject -and $_.NotAfter -gt (Get-Date) } | Select-Object -First 1
if (-not $cert) {
    $cert = New-SelfSignedCertificate `
        -Type Custom `
        -Subject $subject `
        -KeyUsage DigitalSignature `
        -FriendlyName "FileConverter Sparse Package Certificate" `
        -CertStoreLocation "Cert:\CurrentUser\My" `
        -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
}

Export-Certificate -Cert $cert -FilePath $cerPath -Force | Out-Null
& $signTool.FullName sign /fd SHA256 /sha1 $cert.Thumbprint $msixPath | Out-Host
if ($LASTEXITCODE -ne 0) { throw "signtool.exe failed with exit code $LASTEXITCODE" }

Copy-Item -Path (Join-Path $PSScriptRoot "Register-ContextMenu.ps1") -Destination (Join-Path $distDir "Register-ContextMenu.ps1") -Force
Copy-Item -Path (Join-Path $PSScriptRoot "Unregister-ContextMenu.ps1") -Destination (Join-Path $distDir "Unregister-ContextMenu.ps1") -Force

Write-Host "Successfully built dist package with Windows 11 NativeAOT Context Menu support." -ForegroundColor Green
