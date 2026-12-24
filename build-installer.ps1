param(
    [string]$AppExe = ".\dist\v3.0.0\Net32.exe",
    [string]$OutSetup = ".\dist\v3.0.0\Net32_Setup.exe"
)

$ErrorActionPreference = "Stop"

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $AppExe)) {
    throw "Net32.exe not found at $AppExe. Run build.ps1 first!"
}

$outDir = Split-Path -Parent $OutSetup
if ($outDir -and -not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

$absApp = (Resolve-Path $AppExe).Path
$absManifest = (Resolve-Path ".\app.manifest").Path
$absIcon = (Resolve-Path ".\assets\net32.ico").Path
$absInstallerCs = (Resolve-Path ".\installer\Net32Installer.cs").Path

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/out:$OutSetup",
    "/win32manifest:$absManifest",
    "/win32icon:$absIcon",
    "/resource:$absApp,Net32.exe",
    "/r:System.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    $absInstallerCs
)

Write-Host "Building Net32_Setup.exe (embedding $absApp)..." -ForegroundColor Cyan
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Installer compilation failed with exit code $LASTEXITCODE"
}

$info = Get-Item $OutSetup
Write-Host ("Installer build succeeded: {0} ({1:N1} KB)" -f $info.FullName, ($info.Length / 1KB)) -ForegroundColor Green
