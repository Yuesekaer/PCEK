#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$KeyStore,
    [string]$KeyAlias = 'pcek'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sdk = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } else { $env:ANDROID_SDK_ROOT }
if (!$sdk) { throw 'Set ANDROID_HOME to the Android SDK directory.' }
$tools = Join-Path $sdk 'build-tools\35.0.0'
$platform = Join-Path $sdk 'platforms\android-35\android.jar'
$keystorePath = (Resolve-Path -LiteralPath $KeyStore).Path
$app = Join-Path $root 'app'
$manual = Join-Path $root 'docs\PCEK-Android-使用帮助.md'
foreach ($path in $platform, $manual, "$tools\aapt2.exe", "$tools\d8.bat", "$tools\zipalign.exe", "$tools\apksigner.bat") {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing $path" }
}

# Use the same version as the UI and transport handshakes.
$protocol = Get-Content "$app\src\com\pckey\emergency\core\Protocol.java" -Raw
$name = [regex]::Match($protocol, 'public static final String APP_VERSION\s*=\s*"(\d+\.\d+\.\d+)";').Groups[1].Value
$code = [regex]::Match($protocol, 'public static final int APP_VERSION_CODE\s*=\s*(\d+);').Groups[1].Value
if (!$name -or !$code) { throw 'Invalid app version in Protocol.java' }

$work = Join-Path $root "build\android-$([Guid]::NewGuid().ToString('N'))"
$dist = Join-Path $root 'dist'
$apk = Join-Path $dist "PCEK-$name.apk"
New-Item -ItemType Directory -Force -Path "$work\classes","$work\dex","$work\assets",$dist | Out-Null
Copy-Item -LiteralPath "$app\res","$app\src" -Destination $work -Recurse
New-Item -ItemType Directory -Force -Path "$work\res\raw" | Out-Null
Copy-Item -LiteralPath "$root\LICENSE" -Destination "$work\assets\LICENSE"
Copy-Item -LiteralPath $manual -Destination "$work\res\raw\help_mobile.md"

Push-Location $work
try {
    & "$tools\aapt2.exe" compile --dir res -o res.zip
    if ($LASTEXITCODE) { throw 'aapt2 compile failed' }
    & "$tools\aapt2.exe" link -o base.apk -I $platform --manifest "$app\AndroidManifest.xml" `
        -R res.zip -A assets --auto-add-overlay --min-sdk-version 28 --target-sdk-version 35 `
        --version-code $code --version-name $name
    if ($LASTEXITCODE) { throw 'aapt2 link failed' }

    Get-ChildItem src -File -Recurse -Filter '*.java' | Resolve-Path -Relative | Set-Content -Encoding ascii sources.txt
    & javac -encoding UTF-8 -source 17 -target 17 -classpath $platform -d classes '@sources.txt'
    if ($LASTEXITCODE) { throw 'javac failed' }
    Get-ChildItem classes -File -Recurse -Filter '*.class' | Resolve-Path -Relative | Set-Content -Encoding ascii classes.txt
    & "$tools\d8.bat" --lib $platform --min-api 28 --release --output dex '@classes.txt'
    if ($LASTEXITCODE) { throw 'd8 failed' }

    $zip = [IO.Compression.ZipFile]::Open("$work\base.apk", 'Update')
    try {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, "$work\dex\classes.dex", 'classes.dex') | Out-Null
    } finally { $zip.Dispose() }
    & "$tools\zipalign.exe" -f 4 base.apk aligned.apk
    if ($LASTEXITCODE) { throw 'zipalign failed' }

    # apksigner prompts interactively unless a password is supplied by the caller.
    $sign = @('sign', '--ks', $keystorePath, '--ks-key-alias', $KeyAlias)
    if ($env:PCEK_STORE_PASSWORD) { $sign += @('--ks-pass','env:PCEK_STORE_PASSWORD') }
    if ($env:PCEK_KEY_PASSWORD) { $sign += @('--key-pass','env:PCEK_KEY_PASSWORD') }
    & "$tools\apksigner.bat" @sign --v1-signing-enabled true --v2-signing-enabled true --v3-signing-enabled true --out $apk aligned.apk
    if ($LASTEXITCODE) { throw 'APK signing failed' }
    & "$tools\apksigner.bat" verify $apk
    if ($LASTEXITCODE) { throw 'Signature verification failed' }
    Get-Item -LiteralPath $apk
} finally { Pop-Location }
