#Requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$PlatformTools)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$tools = (Resolve-Path -LiteralPath $PlatformTools).Path
$source = Get-Content -LiteralPath "$root\pc\EmergencyKeyReceiver\EmergencyKeyReceiver.cs" -Raw
$version = [regex]::Match($source, 'public const string Version = "(\d+\.\d+\.\d+)";').Groups[1].Value
if (!$version) { throw 'Cannot determine the receiver version.' }

# Pin Windows Platform-Tools 37.0.1. Review the notices when changing versions.
$expected = [ordered]@{
    'adb.exe'          = 'b4a6b455702684652cccf7b46258b29e653538904359a58fd4931cf3ef286b3f'
    'AdbWinApi.dll'    = 'c1d653030b4bde65d3e07e4d0b0979e17be56df1436cdd15528630f27808050d'
    'AdbWinUsbApi.dll' = '0710e894d9b40f71a670c13c694079d564c92c1279da382cfe4850983aaebe1b'
    'NOTICE.txt'       = '38ec8c6f5b7799c223ffeab1f9e81c2d5fc67b5e56d6424f649630ca1ee1a811'
}
foreach ($name in $expected.Keys) {
    if ((Get-FileHash -LiteralPath "$tools\$name" -Algorithm SHA256).Hash -ne $expected[$name]) {
        throw "Unexpected Platform-Tools file: $name"
    }
}

& "$PSScriptRoot\build_receiver.ps1" | Out-Null
$items = [ordered]@{
    'PCEK.exe'               = "$root\dist\PCEK.exe"
    'LICENSE'                = "$root\LICENSE"
    'THIRD_PARTY_NOTICES.md' = "$root\THIRD_PARTY_NOTICES.md"
}
foreach ($name in $expected.Keys) { $items["platform-tools/$name"] = "$tools\$name" }

$dest = "$root\dist\PCEK-$version-Windows.zip"
$tmp = "$dest.$([Guid]::NewGuid().ToString('N')).tmp"
try {
    $zip = [IO.Compression.ZipFile]::Open($tmp, 'Create')
    try {
        foreach ($entry in $items.GetEnumerator()) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $entry.Value, $entry.Key) | Out-Null
        }
    } finally { $zip.Dispose() }
    [IO.File]::Move($tmp, $dest, $true)
} finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp }
}
Get-Item -LiteralPath $dest
