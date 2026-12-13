# SPDX-License-Identifier: MIT
# Restore only the pinned native x64 client. This never installs a driver.
param([Parameter(Mandatory=$true)][string]$Destination)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$pkg = Join-Path $root 'artifacts\nefarius.vigem.client.1.21.256.nupkg'
$url = 'https://api.nuget.org/v3-flatcontainer/nefarius.vigem.client/1.21.256/nefarius.vigem.client.1.21.256.nupkg'
$expected = 'iYJF1h8jsLGkHwHYLK5awxWBgfSRhHSsmvXZ3pUtzmnLE3aaizuq7AFf1GdHj1ysvQAZT7j0R0QFNN4Wg2T3fg=='
$nativeHash = '00303F99E1968D523FBD08A7C691D60D145B7335059EC593947841D124C10875'
$native = Join-Path $Destination 'ViGEmClient.dll'
if ((Test-Path -LiteralPath $native) -and (Get-FileHash -LiteralPath $native).Hash -eq $nativeHash) { return }
if (!(Test-Path -LiteralPath $pkg)) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $pkg
}
$hash = [BitConverter]::ToString([Convert]::FromBase64String($expected)).Replace('-','')
if ((Get-FileHash -LiteralPath $pkg -Algorithm SHA512).Hash -ne $hash) { throw 'NuGet SHA-512 mismatch.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($pkg)
try {
    $entry = $zip.GetEntry('lib/netstandard2.0/Nefarius.ViGEm.Client.dll').Open()
    $managed = New-Object IO.MemoryStream
    try {
        $entry.CopyTo($managed)
        $assembly = [Reflection.Assembly]::Load($managed.ToArray())
    } finally { $entry.Dispose(); $managed.Dispose() }
} finally { $zip.Dispose() }
$stream = $assembly.GetManifestResourceStream('costura64.vigemclient.dll')
if (!$stream) { throw 'Missing ViGEmClient x64 resource.' }
$buffer = New-Object IO.MemoryStream
try {
    $stream.CopyTo($buffer); $buffer.Position = 0
    if ((Get-FileHash -InputStream $buffer -Algorithm SHA256).Hash -ne $nativeHash) { throw 'ViGEmClient SHA-256 mismatch.' }
    [IO.File]::WriteAllBytes($native, $buffer.ToArray())
} finally { $stream.Dispose(); $buffer.Dispose() }
Write-Output "Verified ViGEmClient.dll: $nativeHash"
