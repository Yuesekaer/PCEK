#Requires -Version 7.0
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'pc\EmergencyKeyReceiver'
$manual = Join-Path $root 'docs\PCEK-PC-使用帮助.md'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$output = Join-Path $dist "PCEK.exe"

# Compile for the Windows .NET Framework runtime with the installed SDK's Roslyn.
$sdks = & dotnet --list-sdks
$csc = $sdks | ForEach-Object {
    if ($_ -match '^(\S+) \[(.+)\]$') {
        Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
    }
} | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -Last 1
if (!$csc) { throw 'Install the .NET SDK and add dotnet to PATH.' }
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = foreach ($lib in 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms') {
    $file = Join-Path $framework "$lib.dll"
    if (!(Test-Path -LiteralPath $file)) { throw "Missing $file" }
    "-r:$file"
}
$flags = @('-target:winexe','-platform:anycpu','-langversion:7.3','-optimize+','-nostdlib+','-nologo','-deterministic+')
$files = Get-ChildItem -LiteralPath $src -Recurse -File -Filter '*.cs' |
    Where-Object { $_.FullName.Substring($src.Length) -notmatch '[\\/](bin|obj)[\\/]' } |
    Sort-Object FullName | Select-Object -ExpandProperty FullName
& dotnet $csc @flags @refs "-out:$output" "-win32icon:$root\assets\app.ico" `
    "-win32manifest:$src\app.manifest" "-resource:$manual,PCEK.Help.PC.md" "-resource:$root\LICENSE,PCEK.LICENSE" @files
if ($LASTEXITCODE) { throw 'Receiver compilation failed' }
Get-Item -LiteralPath $output
