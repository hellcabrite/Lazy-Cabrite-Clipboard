#Requires -Version 5.1
<#
    Build JqbClipboard with the .NET Framework compiler bundled with Windows.
    No .NET SDK required.

    Usage:
        powershell -ExecutionPolicy Bypass -File build.ps1
        powershell -ExecutionPolicy Bypass -File build.ps1 -Test
#>
param(
    [switch]$Test
)

$ErrorActionPreference = 'Stop'

$root = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "C# compiler not found: $csc (requires .NET Framework 4.x)"
}
$fw = Split-Path -Parent $csc
$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null

$coreDir = Join-Path $root 'src\JqbClipboard'
$coreOut = Join-Path $bin 'JqbClipboard.Core.dll'
$appOut = Join-Path $bin 'JqbClipboard.exe'
$testsOut = Join-Path $bin 'CoreTests.exe'

$coreFiles = @(
    'ClipItem.cs'
    'HistoryStore.cs'
    'HotkeyConfig.cs'
    'JsonStorage.cs'
    'PasteRestorePolicy.cs'
    'PanelPlacement.cs'
    'LogTrimmer.cs'
) | ForEach-Object { Join-Path $coreDir $_ }

$appFiles = @(
    'NativeMethods.cs'
    'MessageWindow.cs'
    'AppSettings.cs'
    'SecurityHelper.cs'
    'HistoryForm.cs'
    'TrayApp.cs'
    'Program.cs'
) | ForEach-Object { Join-Path $coreDir $_ }

$testFiles = @(Join-Path $root 'tests\CoreTests\Program.cs')

function Invoke-Csc {
    param([string[]]$Arguments, [string]$Label)
    Write-Host "Compiling $Label ..." -ForegroundColor Cyan
    & $csc @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Label failed (exit $LASTEXITCODE)"
    }
}

$coreArgs = @(
    '/nologo', '/target:library', '/optimize+', '/warn:4'
    "/out:$coreOut"
    "/r:$fw\System.dll"
    "/r:$fw\System.Core.dll"
    "/r:$fw\System.Web.Extensions.dll"
) + $coreFiles
Invoke-Csc -Arguments $coreArgs -Label 'core library JqbClipboard.Core.dll'

$appArgs = @(
    '/nologo', '/target:winexe', '/optimize+', '/warn:4'
    "/out:$appOut"
    "/r:$fw\System.dll"
    "/r:$fw\System.Core.dll"
    "/r:$fw\System.Drawing.dll"
    "/r:$fw\System.Windows.Forms.dll"
    "/r:$coreOut"
) + $appFiles
Invoke-Csc -Arguments $appArgs -Label 'app JqbClipboard.exe'

$testArgs = @(
    '/nologo', '/target:exe', '/optimize-', '/warn:4'
    "/out:$testsOut"
    "/r:$fw\System.dll"
    "/r:$fw\System.Core.dll"
    "/r:$coreOut"
) + $testFiles
Invoke-Csc -Arguments $testArgs -Label 'tests CoreTests.exe'

Write-Host ""
Write-Host "Build finished:" -ForegroundColor Green
Write-Host "  $appOut"
Write-Host "  $testsOut"

if ($Test) {
    Write-Host ""
    Write-Host "Running tests ..." -ForegroundColor Cyan
    & $testsOut
    $code = $LASTEXITCODE
    if ($code -ne 0) {
        throw "Tests failed (exit $code)"
    }
    Write-Host "All tests passed." -ForegroundColor Green
}
