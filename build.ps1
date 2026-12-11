#Requires -Version 5.1
<#
    构建 JqbClipboard。
    使用系统自带的 .NET Framework 4.8 编译器（csc.exe），无需安装任何 SDK。

    用法：
        powershell -ExecutionPolicy Bypass -File build.ps1          # 只编译
        powershell -ExecutionPolicy Bypass -File build.ps1 -Test    # 编译并跑测试
#>
param(
    [switch]$Test
)

$ErrorActionPreference = 'Stop'

$root = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "找不到 C# 编译器：$csc（需要 .NET Framework 4.x）"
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
) | ForEach-Object { Join-Path $coreDir $_ }

$appFiles = @(
    'NativeMethods.cs'
    'MessageWindow.cs'
    'AppSettings.cs'
    'HistoryForm.cs'
    'TrayApp.cs'
    'Program.cs'
) | ForEach-Object { Join-Path $coreDir $_ }

$testFiles = @(Join-Path $root 'tests\CoreTests\Program.cs')

function Invoke-Csc {
    param([string[]]$Arguments, [string]$Label)
    Write-Host "编译 $Label ..." -ForegroundColor Cyan
    & $csc @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Label 编译失败（exit $LASTEXITCODE）"
    }
}

$coreArgs = @(
    '/nologo', '/target:library', '/optimize+', '/warn:4'
    "/out:$coreOut"
    "/r:$fw\System.dll"
    "/r:$fw\System.Core.dll"
    "/r:$fw\System.Web.Extensions.dll"
) + $coreFiles
Invoke-Csc -Arguments $coreArgs -Label '核心库 JqbClipboard.Core.dll'

$appArgs = @(
    '/nologo', '/target:winexe', '/optimize+', '/warn:4'
    "/out:$appOut"
    "/r:$fw\System.dll"
    "/r:$fw\System.Core.dll"
    "/r:$fw\System.Drawing.dll"
    "/r:$fw\System.Windows.Forms.dll"
    "/r:$coreOut"
) + $appFiles
Invoke-Csc -Arguments $appArgs -Label '主程序 JqbClipboard.exe'

$testArgs = @(
    '/nologo', '/target:exe', '/optimize-', '/warn:4'
    "/out:$testsOut"
    "/r:$fw\System.dll"
    "/r:$fw\System.Core.dll"
    "/r:$coreOut"
) + $testFiles
Invoke-Csc -Arguments $testArgs -Label '测试 CoreTests.exe'

Write-Host ""
Write-Host "构建完成：" -ForegroundColor Green
Write-Host "  $appOut"
Write-Host "  $testsOut"

if ($Test) {
    Write-Host ""
    Write-Host "运行测试 ..." -ForegroundColor Cyan
    & $testsOut
    $code = $LASTEXITCODE
    if ($code -ne 0) {
        throw "测试未通过（exit $code）"
    }
    Write-Host "测试全部通过。" -ForegroundColor Green
}
