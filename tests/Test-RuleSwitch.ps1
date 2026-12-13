# SPDX-License-Identifier: MIT
# Run after src\Build.ps1. All files stay under the chosen report folder.
[CmdletBinding()]
param(
    [string]$Binary,
    [ValidateRange(4,10000)][int]$Iterations=100,
    [string]$ReportDirectory
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$Binary){$Binary=Join-Path $root 'artifacts\bin\ClickRelay.exe'}
if(!$ReportDirectory){$ReportDirectory=Join-Path $root ('artifacts\switch-'+[guid]::NewGuid().ToString('N'))}
$source=(Resolve-Path -LiteralPath $Binary).Path
if(Test-Path -LiteralPath $ReportDirectory){throw "Choose a new report folder: $ReportDirectory"}
$out=(New-Item -ItemType Directory -Path $ReportDirectory).FullName
$copy=Join-Path $out 'ClickRelay.exe'
Copy-Item -LiteralPath $source -Destination $copy
$test=Join-Path $out 'RuleSwitchTest.exe'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler '/nologo' '/optimize+' '/target:exe' '/platform:x64' '/r:System.Windows.Forms.dll' '/r:System.Drawing.dll' "/r:$copy" "/out:$test" (Join-Path $PSScriptRoot 'RuleSwitchTest.cs')
if($LASTEXITCODE -ne 0){throw 'Compilation failed.'}
Write-Output "Report directory: $out"
& $test (Join-Path $out 'rows') $Iterations | Tee-Object -FilePath (Join-Path $out 'result.txt')
if($LASTEXITCODE -ne 0){throw 'Rule switch or repaint regression.'}
