# SPDX-License-Identifier: MIT
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'src\Build.ps1')
$dir = Join-Path $PSScriptRoot 'artifacts'
$exe = Join-Path $dir 'bin\ClickRelay.exe'
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion
if ($version -notmatch '^\d+\.\d+(\.\d+)?$') { throw 'Unexpected product version.' }
$name = "ClickRelay-v$version-win-x64.zip"
$file = Join-Path $dir $name
$files = [ordered]@{
    'ClickRelay.exe' = 'artifacts\bin\ClickRelay.exe'
    'ClickRelay.PadGuard.exe' = 'artifacts\bin\ClickRelay.PadGuard.exe'
    'ViGEmClient.dll' = 'artifacts\bin\ViGEmClient.dll'
    'LICENSE' = 'LICENSE'
    'README.md' = 'README.md'
    'README.zh-CN.md' = 'README.zh-CN.md'
    'CHANGELOG.md' = 'CHANGELOG.md'
    'vendor/THIRD-PARTY.txt' = 'vendor\THIRD-PARTY.txt'
    'vendor/ViGEmClient-LICENSE.txt' = 'vendor\ViGEmClient-LICENSE.txt'
    'docs/en.png' = 'docs\en.png'
    'docs/zh-CN.png' = 'docs\zh-CN.png'
    'docs/demo-en.gif' = 'docs\demo-en.gif'
    'docs/demo-zh-CN.gif' = 'docs\demo-zh-CN.gif'
    'docs/build.md' = 'docs\build.md'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$temp = Join-Path $dir ([guid]::NewGuid().ToString('N') + '.tmp')
$zip = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($pair in $files.GetEnumerator()) {
        $source = Join-Path $PSScriptRoot $pair.Value
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $source, $pair.Key)
    }
} finally { $zip.Dispose() }
if ([IO.File]::Exists($file)) { [IO.File]::Replace($temp,$file,$null) }
else { [IO.File]::Move($temp,$file) }
$hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $name" | Set-Content -LiteralPath "$file.sha256" -Encoding ascii
Write-Output "$hash  $name"
