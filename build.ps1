#Requires -Version 5.1
<#
    Build JqbClipboard with the .NET Framework compiler bundled with Windows.
    No .NET SDK required.

    Usage:
        powershell -ExecutionPolicy Bypass -File build.ps1
        powershell -ExecutionPolicy Bypass -File build.ps1 -Test
        powershell -ExecutionPolicy Bypass -File build.ps1 -OutDir D:\some\dir

    产物默认写到 %LOCALAPPDATA%\JqbClipboard\app，而不是仓库里的 bin。
    原因：像 E:\deepseek 这种被安全软件（360 文件夹保护等）接管的目录，
    从里面启动的程序会被强制降权，粘不进以管理员运行的目标程序。
#>
param(
    [switch]$Test,
    [string]$OutDir = (Join-Path $env:LOCALAPPDATA 'JqbClipboard\app')
)

$ErrorActionPreference = 'Stop'

$root = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "C# compiler not found: $csc (requires .NET Framework 4.x)"
}
$fw = Split-Path -Parent $csc
$bin = $OutDir
New-Item -ItemType Directory -Force -Path $bin | Out-Null

$coreDir = Join-Path $root 'src\JqbClipboard'
$coreOut = Join-Path $bin 'JqbClipboard.Core.dll'
$appOut = Join-Path $bin 'JqbClipboard.exe'
$testsOut = Join-Path $bin 'CoreTests.exe'

$coreFiles = @(
    'ClipItem.cs'
    'HistoryStore.cs'
    'HistoryBundle.cs'
    'HotkeyConfig.cs'
    'QuickPasteHotkeys.cs'
    'JsonStorage.cs'
    'PasteRestorePolicy.cs'
    'PanelPlacement.cs'
    'PrivilegePolicy.cs'
    'LogTrimmer.cs'
    'StoragePathResolver.cs'
) | ForEach-Object { Join-Path $coreDir $_ }

$appFiles = @(
    'NativeMethods.cs'
    'MessageWindow.cs'
    'AppSettings.cs'
    'SecurityHelper.cs'
    'TargetIntegrity.cs'
    'SelfElevator.cs'
    'AppIcon.cs'
    'HotkeyTextBox.cs'
    'HistoryForm.cs'
    'SettingsForm.cs'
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
    "/win32manifest:$root\app.manifest"
    "/win32icon:$root\assets\app.ico"
) + $appFiles
Invoke-Csc -Arguments $appArgs -Label 'app JqbClipboard.exe'

# 文档跟着程序走：设置面板的「关于」「帮助」直接读产物目录里的 about.md / README.md。
foreach ($doc in @('about.md', 'README.md')) {
    $source = Join-Path $root $doc
    if (Test-Path $source) {
        Copy-Item -LiteralPath $source -Destination (Join-Path $bin $doc) -Force
    }
}

# 校验 exe 内嵌清单：必须请求管理员权限（向管理员程序注入按键的前提）。
Write-Host "Verifying embedded manifest ..." -ForegroundColor Cyan
$embedded = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($appOut))
if ($embedded -notmatch 'requestedExecutionLevel level="requireAdministrator"') {
    throw "app.manifest 未声明 requireAdministrator：权限低于目标程序时无法粘贴"
}
Write-Host "  requestedExecutionLevel = requireAdministrator" -ForegroundColor Green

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
