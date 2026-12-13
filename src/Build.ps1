# SPDX-License-Identifier: MIT
[CmdletBinding()]
param([switch]$Offline)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'artifacts\bin'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$icon = Join-Path $PSScriptRoot 'ClickRelay.ico'
$exe = Join-Path $out 'ClickRelay.exe'
if (!(Test-Path -LiteralPath $icon)) { throw 'Run src\Artwork\Build-Icon.ps1 first.' }

$compilerArgs = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/warn:4',
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', ('/out:' + $exe),
    ('/win32icon:' + $icon), ('/resource:' + $icon + ',ClickRelay.Mark.ico'))
$compilerArgs += @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
& $compiler $compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
& $compiler /nologo /target:exe /platform:x64 /optimize+ /warn:4 "/out:$out\ClickRelay.PadGuard.exe" "$PSScriptRoot\PadGuard\PadGuard.cs"
if ($LASTEXITCODE -ne 0) { throw 'PadGuard compilation failed.' }
if (!$Offline) { & (Join-Path $root 'vendor\Restore.ps1') -Destination $out }
Write-Output $exe
