param(
    [string]$DeviceId,
    [ValidateRange(1, 65535)]
    [int]$Port = 5080,
    [string]$ApkPath,
    [string]$AdbPath,
    [switch]$DryRun,
    [ValidateSet('USB', 'WAN')]
    [string]$Connection = 'USB'
)

$ErrorActionPreference = 'Stop'
if (!$AdbPath) {
    $command = Get-Command adb -ErrorAction SilentlyContinue
    if ($command) { $AdbPath = $command.Source }
    foreach ($sdkRoot in @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, (Join-Path $env:LOCALAPPDATA 'Android/sdk'))) {
        if (!$AdbPath -and $sdkRoot -and (Test-Path -LiteralPath (Join-Path $sdkRoot 'platform-tools/adb.exe'))) {
            $AdbPath = Join-Path $sdkRoot 'platform-tools/adb.exe'
        }
    }
}
if (!$AdbPath) { throw 'ADB was not found. Install Android SDK Platform-Tools or set ANDROID_HOME.' }
if ($ApkPath) {
    $ApkPath = (Resolve-Path -LiteralPath $ApkPath).Path
    if ([IO.Path]::GetExtension($ApkPath) -ne '.apk') { throw 'ApkPath must be an APK file.' }
}
if ($DryRun) {
    if ($Connection -eq 'USB') { Write-Output "Dry run: adb -s <selected-device> reverse tcp:$Port tcp:$Port" }
    if ($ApkPath) { Write-Output "Dry run: adb install -r $ApkPath (preserve existing app data; no automatic uninstall)." }
    return
}
$deviceOutput = @(& $AdbPath devices)
if ($LASTEXITCODE -ne 0) { throw 'Could not list Android devices.' }
$devices = @(foreach ($line in $deviceOutput) {
    if ($line -match '^(\S+)\s+device(?:\s|$)' -and $Matches[1] -notlike 'emulator-*') { $Matches[1] }
})
if ($DeviceId) {
    if ($devices -notcontains $DeviceId) { throw 'The selected phone is not connected or authorized.' }
} elseif ($devices.Count -eq 1) {
    $DeviceId = $devices[0]
} else {
    throw 'Connect and authorize one Android phone, or specify -DeviceId when multiple phones are connected.'
}
if ($ApkPath) {
    & $AdbPath -s $DeviceId install -r $ApkPath
    if ($LASTEXITCODE -ne 0) {
        throw 'APK installation failed. A debug build with a different certificate cannot be updated in place. Preserve any pending SOS/evidence before deciding how to replace that installation; this script never uninstalls it.'
    }
}
if ($Connection -eq 'WAN') {
    Write-Output 'WAN release installed. Open the app on the phone. Keep Backend and its HTTPS tunnel running.'
    Write-Output 'No ADB reverse or flutter run is needed. USB can be disconnected.'
    return
}
& $AdbPath -s $DeviceId reverse "tcp:$Port" "tcp:$Port"
if ($LASTEXITCODE -ne 0) { throw 'USB backend forwarding failed.' }
Write-Output "USB forwarding ready: phone 127.0.0.1:$Port -> this computer port $Port."
Write-Output 'Start the current Backend on this computer and open the installed release app. No flutter run is needed.'
