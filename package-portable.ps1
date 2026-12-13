#Requires -Version 5.1
<#
    打便携版 zip：解压即用，数据存在 exe 旁边的 data 目录（靠 exe 同目录的 portable.dat 触发）。

    Usage:
        powershell -ExecutionPolicy Bypass -File package-portable.ps1 -Version 1.1.0

    产物：
        dist\LazyCabriteClipboard-<Version>-portable.zip
#>
param(
    [string]$Version = '1.1.0'
)

$ErrorActionPreference = 'Stop'

$root = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$dist = Join-Path $root 'dist'
$build = Join-Path $env:LOCALAPPDATA 'JqbClipboard\portable-build'
$folder = Join-Path $dist "LazyCabriteClipboard-$Version-portable"

if (Test-Path $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
New-Item -ItemType Directory -Force -Path $folder | Out-Null

Write-Host 'Building app ...' -ForegroundColor Cyan
& (Join-Path $root 'build.ps1') -OutDir $build -Test
if ($LASTEXITCODE -ne 0) { throw 'build.ps1 failed' }

foreach ($name in @('JqbClipboard.exe', 'JqbClipboard.Core.dll', 'about.md', 'README.md')) {
    Copy-Item -LiteralPath (Join-Path $build $name) -Destination $folder -Force
}
Copy-Item -LiteralPath (Join-Path $root 'assets\app.ico') -Destination (Join-Path $folder 'app.ico') -Force
New-Item -ItemType Directory -Force -Path (Join-Path $folder 'docs') | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'docs\screenshot-panel.png') -Destination (Join-Path $folder 'docs') -Force

# 便携标记：exe 同目录有 portable.dat 时，历史与设置写在 .\data 里
Set-Content -LiteralPath (Join-Path $folder 'portable.dat') -Value 'Lazy Cabrite Clipboard portable' -Encoding ASCII

$readme = @'
懒蜥蜴剪贴板 便携版 / Lazy Cabrite Clipboard portable
=====================================================

1. 把整个文件夹放到任意可写目录（U 盘、桌面、D 盘都行）。
2. 双击 JqbClipboard.exe 即可运行，不需要安装。
3. 历史记录和设置存在本文件夹的 data\ 子目录里，拷走文件夹就等于带走配置。
4. 第一次运行 Windows 可能弹一次 UAC 确认：程序需要管理员权限，
   否则无法把内容粘贴进同样以管理员身份运行的程序。

删除方式：退出托盘程序后直接删掉整个文件夹即可（开机自启项如果开过，
先在设置里关掉，或运行后把设置里的「开机启动」取消）。

注意：便携版同样需要 .NET Framework 4.8（Win10 1903 以后和 Win11 自带）。
'@
Set-Content -LiteralPath (Join-Path $folder '便携版说明.txt') -Value $readme -Encoding UTF8

$zip = Join-Path $dist "LazyCabriteClipboard-$Version-portable.zip"
if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $folder '*') -DestinationPath $zip -CompressionLevel Optimal

Write-Host ''
Write-Host 'Portable package finished:' -ForegroundColor Green
Get-Item -LiteralPath $zip | ForEach-Object { Write-Host ("  {0}  ({1:N1} KB)" -f $_.FullName, ($_.Length / 1KB)) }
