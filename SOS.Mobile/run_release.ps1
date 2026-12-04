param(
    [ValidateRange(1, 65535)]
    [int]$Port = 5080,
    [string]$DeviceId,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

try {
    $flutterCommand = Get-Command flutter -ErrorAction SilentlyContinue
    if (!$flutterCommand) { throw 'Flutter was not found. Add Flutter/bin to PATH.' }

    $adbCommand = Get-Command adb -ErrorAction SilentlyContinue
    $adbPath = if ($adbCommand) { $adbCommand.Source } else { $null }
    foreach ($sdkRoot in @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, (Join-Path $env:LOCALAPPDATA 'Android/sdk'))) {
        if (!$adbPath -and $sdkRoot -and (Test-Path -LiteralPath (Join-Path $sdkRoot 'platform-tools/adb.exe'))) {
            $adbPath = Join-Path $sdkRoot 'platform-tools/adb.exe'
        }
    }
    if (!$adbPath) { throw 'ADB was not found. Install Android SDK Platform-Tools or set ANDROID_HOME.' }

    $deviceOutput = @(& $adbPath devices -l)
    if ($LASTEXITCODE -ne 0) { throw 'Could not list Android devices using ADB.' }
    $phones = @(foreach ($line in $deviceOutput) {
        if ($line -match '^(\S+)\s+device(?:\s|$)') {
            $serial = $Matches[1]
            if ($serial -like 'emulator-*') { continue }
            # Also reject emulators exposed by network/custom serial numbers.
            $emulator = (@(& $adbPath -s $serial shell getprop ro.kernel.qemu) -join '').Trim()
            if ($LASTEXITCODE -ne 0) { throw "Could not inspect Android device $serial. Reconnect and authorize it." }
            if ($emulator -ne '1') { $serial }
        }
    })
    Write-Output ('Authorized physical Android phones: ' + $(if ($phones.Count) { $phones -join ', ' } else { '(none)' }))
    if ($DeviceId) {
        if ($phones -notcontains $DeviceId) { throw 'The selected physical Android phone is not connected or authorized. Check adb devices.' }
    } elseif ($phones.Count -eq 1) {
        $DeviceId = $phones[0]
    } elseif ($phones.Count -gt 1) {
        throw 'Multiple phones are connected. Run ./run_release.ps1 -DeviceId YOUR_DEVICE_ID.'
    } else {
        throw 'No authorized physical Android phone was found. Connect USB and accept USB debugging; emulators are not selected.'
    }

    $apiUrl = "http://127.0.0.1:$Port/api"
    $hubUrl = "http://127.0.0.1:$Port/hubs/safety-alerts"
    $flutterArguments = @('run', '--release', '-d', $DeviceId, '--flavor', 'user',
        "--dart-define=API_BASE_URL=$apiUrl", "--dart-define=SIGNALR_HUB_URL=$hubUrl")
    Write-Output "Device: $DeviceId"
    Write-Output "API: $apiUrl"
    Write-Output "SignalR: $hubUrl"
    Write-Output ('Flutter command: flutter ' + ($flutterArguments -join ' '))
    if ($DryRun) {
        Write-Output 'Dry run: no backend connection check, ADB reverse, build, installation or Flutter launch performed.'
        exit 0
    }

    # Test the host endpoint before changing forwarding or installing an app.
    $backend = New-Object System.Net.Sockets.TcpClient
    try {
        $connect = $backend.ConnectAsync('127.0.0.1', $Port)
        if (!$connect.Wait(1500) -or !$backend.Connected) { throw 'Backend connection failed.' }
    } catch {
        throw "Start SOS.API on port $Port first."
    } finally {
        $backend.Dispose()
    }
    if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'android/key.properties'))) {
        throw 'Configure local android/key.properties and the registered release keystore before running release mode.'
    }

    & $adbPath -s $DeviceId reverse "tcp:$Port" "tcp:$Port"
    if ($LASTEXITCODE -ne 0) { throw 'USB backend forwarding failed. Reconnect the phone and try again.' }
    Write-Output "ADB reverse ready: phone 127.0.0.1:$Port -> this computer port $Port."
    Write-Output 'Starting release mode. Keep USB connected; press q in Flutter to quit.'
    Write-Output 'A differently signed debug app cannot be updated in place. Preserve pending SOS/evidence before replacing it; this script never uninstalls apps.'

    Push-Location -LiteralPath $PSScriptRoot
    try {
        # Invoke in this console so Flutter retains stdin and its normal q handling.
        & $flutterCommand.Source @flutterArguments
        $flutterExitCode = $LASTEXITCODE
    } finally {
        Pop-Location
    }
    if ($flutterExitCode -ne 0) {
        [Console]::Error.WriteLine("Flutter release run failed with exit code $flutterExitCode.")
    }
    exit $flutterExitCode
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
