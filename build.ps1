param(
    [string]$OutPath = ""
)
$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw ".NET Framework 4.x csc.exe not found."
}

$outExe = if ([string]::IsNullOrWhiteSpace($OutPath)) { Join-Path (Join-Path $PSScriptRoot "dist") "Net32.exe" } else { $OutPath }
$outDir = Split-Path -Parent $outExe
if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}
$manifest = Join-Path $PSScriptRoot "app.manifest"
$iconFile = Join-Path $PSScriptRoot "assets\net32.ico"
$fontReg = Join-Path $PSScriptRoot "assets\fonts\Vazirmatn-Regular.ttf"
$fontBold = Join-Path $PSScriptRoot "assets\fonts\Vazirmatn-Bold.ttf"
$sources = Get-ChildItem -Path (Join-Path $PSScriptRoot "src") -Filter "*.cs" -Recurse | ForEach-Object { $_.FullName }

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/utf8output",
    "/win32manifest:$manifest",
    "/win32icon:$iconFile",
    "/resource:$fontReg,Net32.Fonts.Vazirmatn-Regular.ttf",
    "/resource:$fontBold,Net32.Fonts.Vazirmatn-Bold.ttf",
    "/out:$outExe",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Management.dll",
    "/r:System.ServiceProcess.dll",
    "/r:System.Web.Extensions.dll",
    "/r:System.Windows.Forms.dll",
    "/r:Microsoft.CSharp.dll"
) + $sources

Write-Host "Building Net32.exe with $csc ..." -ForegroundColor Cyan
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$fi = Get-Item $outExe
Write-Host "Build succeeded: $($fi.FullName) ($([Math]::Round($fi.Length / 1KB, 1)) KB)" -ForegroundColor Green
