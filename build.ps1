$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw "csc.exe"
$wpf = Join-Path $fw "WPF"

if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$outExe = Join-Path $root "PinTop.exe"
$icoPath = Join-Path $root "assets\PinTop.ico"
$sources = Get-ChildItem (Join-Path $root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

$args = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/out:$outExe"
)

if (Test-Path $icoPath) {
    $args += "/win32icon:$icoPath"
}

$args += @(
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:$wpf\WindowsBase.dll",
    "/reference:$wpf\UIAutomationClient.dll",
    "/reference:$wpf\UIAutomationTypes.dll"
) + $sources

Write-Host "Building PinTop.exe..."
& $csc @args
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Build succeeded: $outExe"
