# SPDX-License-Identifier: MIT
[CmdletBinding()]
param([switch]$Online, [switch]$Probe)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'artifacts\bin'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $out 'DriverTests.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' -File | ForEach-Object { $_.FullName })
$sources += (Join-Path $PSScriptRoot 'DriverTests.cs')
& $compiler '/nologo' '/platform:x64' '/target:exe' '/main:ClickRelay.DriverTests' '/r:System.Windows.Forms.dll' '/r:System.Drawing.dll' ('/out:' + $exe) $sources
if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
$flags = @()
if ($Online) { $flags += '--online' }
if ($Probe) { $flags += '--probe' }
& $exe @flags
if ($LASTEXITCODE -ne 0) { throw 'Driver tests failed.' }
