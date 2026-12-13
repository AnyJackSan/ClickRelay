$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$generator = Join-Path $PSScriptRoot 'ClickMark.exe'
$iconPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'ClickRelay.ico'
& $compiler '/nologo' '/r:System.Drawing.dll' ('/out:' + $generator) (Join-Path $PSScriptRoot 'ClickMark.cs')
if ($LASTEXITCODE -ne 0) { throw 'Icon compiler error.' }
& $generator $iconPath (Join-Path $PSScriptRoot 'ClickMark.png')
if ($LASTEXITCODE -ne 0) { throw 'Icon generator error.' }
Remove-Item -LiteralPath $generator
