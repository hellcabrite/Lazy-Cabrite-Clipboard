#Requires -Version 5.1
<#
    把 JqbClipboard 打成一个安装包：setup exe（内嵌程序文件 + 图标）打头，外面套一层 zip。

    Usage:
        powershell -ExecutionPolicy Bypass -File package.ps1
        powershell -ExecutionPolicy Bypass -File package.ps1 -Version 1.1.1

    产物：
        dist\JqbClipboard-Setup-<Version>.exe             安装程序（图标取 assets\app.ico）
        dist\LazyCabriteClipboard-<Version>-win.zip       发布用的 zip（含 setup、README、logo）
#>
param(
    [string]$Version = '1.1.0'
)

$ErrorActionPreference = 'Stop'

$root = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "C# compiler not found: $csc"
}
$fw = Split-Path -Parent $csc

$dist = Join-Path $root 'dist'
$stage = Join-Path $dist 'stage'
$payload = Join-Path $stage 'payload'
$release = Join-Path $dist "LazyCabriteClipboard-$Version-win"
$setupName = "JqbClipboard-Setup-$Version.exe"

foreach ($dir in @($dist, $stage, $payload, $release)) {
    if (Test-Path $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
}

Write-Host 'Building app into staging payload ...' -ForegroundColor Cyan
& (Join-Path $root 'build.ps1') -OutDir $payload -Test
if ($LASTEXITCODE -ne 0) { throw 'build.ps1 failed' }

# 测试程序不进安装包，只留运行需要的文件。
Remove-Item -LiteralPath (Join-Path $payload 'CoreTests.exe') -Force -ErrorAction SilentlyContinue
Copy-Item -LiteralPath (Join-Path $root 'assets\app.ico') -Destination (Join-Path $payload 'app.ico') -Force

$setupOut = Join-Path $dist $setupName
Write-Host 'Compiling setup exe ...' -ForegroundColor Cyan
$setupArgs = @(
    '/nologo', '/target:winexe', '/optimize+', '/warn:4'
    "/out:$setupOut"
    "/r:$fw\System.dll"
    "/r:$fw\System.Core.dll"
    "/r:$fw\System.Drawing.dll"
    "/r:$fw\System.Windows.Forms.dll"
    "/win32icon:$root\assets\app.ico"
    "/win32manifest:$root\installer\setup.manifest"
)
foreach ($name in @('JqbClipboard.exe', 'JqbClipboard.Core.dll', 'about.md', 'README.md')) {
    $setupArgs += "/resource:$(Join-Path $payload $name),payload.$name"
}
$setupArgs += "/resource:$(Join-Path $root 'assets\app.ico'),payload.app.ico"
$setupArgs += (Join-Path $root 'installer\Setup.cs')

& $csc @setupArgs
if ($LASTEXITCODE -ne 0) { throw 'setup exe build failed' }

Copy-Item -LiteralPath $setupOut -Destination $release -Force
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $release -Force
Copy-Item -LiteralPath (Join-Path $root 'assets\app.ico') -Destination (Join-Path $release 'logo.ico') -Force
# README 里引用了 docs 下的图，跟着一起放进去，解压后图不会丢。
New-Item -ItemType Directory -Force -Path (Join-Path $release 'docs') | Out-Null
foreach ($img in @('screenshot-panel.png')) {
    Copy-Item -LiteralPath (Join-Path $root "docs\$img") -Destination (Join-Path $release 'docs') -Force
}

$zip = Join-Path $dist "LazyCabriteClipboard-$Version-win.zip"
if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $release '*') -DestinationPath $zip -CompressionLevel Optimal

Write-Host ''
Write-Host 'Package finished:' -ForegroundColor Green
Get-ChildItem -LiteralPath $dist -File | ForEach-Object {
    Write-Host ("  {0}  ({1:N1} KB)" -f $_.FullName, ($_.Length / 1KB))
}
