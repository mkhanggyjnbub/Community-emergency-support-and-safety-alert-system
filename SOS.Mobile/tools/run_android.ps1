param(
    [ValidateSet('Auto', 'USB', 'LAN')]
    [string]$Connection = 'Auto',
    [string]$DeviceId,
    [string]$LanHost,
    [ValidateRange(1, 65535)]
    [int]$Port = 5080,
    [switch]$DryRun,
    [switch]$NoBackendStart,
    [string]$AdbPath,
    [string]$FlutterPath
)

$ErrorActionPreference = 'Stop'
$mobileRoot = Split-Path -Parent $PSScriptRoot
$repositoryRoot = Split-Path -Parent $mobileRoot

function Test-LocalTcpPort([int]$TargetPort, [int]$TimeoutMilliseconds = 1000) {
    $client = [System.Net.Sockets.TcpClient]::new()
    try {
        $pending = $client.BeginConnect('127.0.0.1', $TargetPort, $null, $null)
        if (!$pending.AsyncWaitHandle.WaitOne($TimeoutMilliseconds)) { return $false }
        $client.EndConnect($pending)
        return $true
    } catch {
        return $false
    } finally {
        $client.Dispose()
    }
}

if (!$AdbPath) {
    $adbCommand = Get-Command adb -ErrorAction SilentlyContinue
    if ($adbCommand) {
        $AdbPath = $adbCommand.Source
    } else {
        $sdkRoots = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, (Join-Path $env:LOCALAPPDATA 'Android/sdk'))
        foreach ($sdkRoot in $sdkRoots) {
            if ($sdkRoot -and (Test-Path -LiteralPath (Join-Path $sdkRoot 'platform-tools/adb.exe'))) {
                $AdbPath = Join-Path $sdkRoot 'platform-tools/adb.exe'
                break
            }
        }
    }
}
if (!$AdbPath) { throw 'ADB was not found. Install Android SDK Platform-Tools or set ANDROID_HOME.' }
if (!$FlutterPath) {
    $flutterCommand = Get-Command flutter -ErrorAction SilentlyContinue
    if (!$flutterCommand) { throw 'Flutter was not found. Add Flutter/bin to PATH.' }
    $FlutterPath = $flutterCommand.Source
}

$deviceOutput = @(& $AdbPath devices -l)
if ($LASTEXITCODE -ne 0) { throw 'Could not list Android devices using ADB.' }
$devices = @(
    foreach ($line in $deviceOutput) {
        if ($line -match '^(\S+)\s+device(?:\s|$)' -and $Matches[1] -notlike 'emulator-*') {
            $Matches[1]
        }
    }
)
if ($DeviceId) {
    if ($devices -notcontains $DeviceId) {
        throw 'The selected Android phone is not connected or authorized. Check adb devices.'
    }
} elseif ($devices.Count -eq 1) {
    $DeviceId = $devices[0]
} elseif ($devices.Count -eq 0) {
    throw 'No authorized Android phone was found. Connect USB and accept USB debugging, or pair Wireless debugging first.'
} else {
    throw ('Multiple phones are connected. Select one with -DeviceId. Available: ' + ($devices -join ', '))
}

# -d selects a USB-connected physical device. Backend LAN access is independent
# of whether Flutter deploys through USB or wireless ADB.
$isUsbDevice = $false
if ($Connection -ne 'LAN') {
    try {
        $devicePath = ((@(& $AdbPath -s $DeviceId get-devpath 2>$null)) -join '').Trim()
        $isUsbDevice = $LASTEXITCODE -eq 0 -and $devicePath.StartsWith('usb:')
        if (!$isUsbDevice) {
            $usbDevice = ((@(& $AdbPath -d get-serialno 2>$null)) -join '').Trim()
            $isUsbDevice = $LASTEXITCODE -eq 0 -and $usbDevice -eq $DeviceId
        }
    } catch {
        $isUsbDevice = $false
    }
}
if ($Connection -eq 'Auto') {
    $Connection = if ($isUsbDevice) { 'USB' } else { 'LAN' }
}
if ($Connection -eq 'USB') {
    if (!$isUsbDevice) { throw 'USB mode requires the selected phone to be connected through USB debugging.' }
    $backendHost = '127.0.0.1'
} else {
    if (!$LanHost) {
        $candidates = @(
            Get-NetIPConfiguration |
                Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } |
                ForEach-Object { $_.IPv4Address.IPAddress } |
                Where-Object { $_ -and $_ -notlike '169.254.*' -and $_ -ne '127.0.0.1' } |
                Sort-Object -Unique
        )
        if ($candidates.Count -ne 1) {
            throw 'Could not choose a single LAN IPv4 address. Specify -LanHost with the backend computer IP.'
        }
        $LanHost = $candidates[0]
    }
    $parsedAddress = $null
    if (![System.Net.IPAddress]::TryParse($LanHost, [ref]$parsedAddress) -or
        $parsedAddress.AddressFamily -ne [System.Net.Sockets.AddressFamily]::InterNetwork -or
        [System.Net.IPAddress]::IsLoopback($parsedAddress) -or
        $LanHost -eq '0.0.0.0') {
        throw 'LanHost must be a reachable LAN IPv4 address, without a scheme, port or path.'
    }
    $backendHost = $LanHost
}

$apiUrl = "http://${backendHost}:$Port/api"
$hubUrl = "http://${backendHost}:$Port/hubs/safety-alerts"
$flutterArguments = @('run', '-d', $DeviceId, '--flavor', 'user', "--dart-define=API_BASE_URL=$apiUrl", "--dart-define=SIGNALR_HUB_URL=$hubUrl")
Write-Output "Connection: $Connection | Device: $DeviceId"
Write-Output "API: $apiUrl"
Write-Output "SignalR: $hubUrl"
if ($DryRun) {
    Write-Output 'Dry run: no port forwarding or Flutter launch performed.'
    return
}

if (!(Test-LocalTcpPort $Port)) {
    if ($NoBackendStart) {
        throw "Backend is not listening on port $Port. Start Backend/SOS.API first or omit -NoBackendStart."
    }
    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    if (!$dotnetCommand) { throw 'dotnet was not found. Install the .NET SDK or start the backend manually.' }
    Write-Output "Backend is not running on port $Port. Starting SOS.API..."
    $backendProcess = Start-Process `
        -FilePath $dotnetCommand.Source `
        -ArgumentList @('run', '--project', 'Backend/SOS.API') `
        -WorkingDirectory $repositoryRoot `
        -WindowStyle Hidden `
        -PassThru
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while (!(Test-LocalTcpPort $Port) -and [DateTime]::UtcNow -lt $deadline -and !$backendProcess.HasExited) {
        Start-Sleep -Milliseconds 500
        $backendProcess.Refresh()
    }
    if (!(Test-LocalTcpPort $Port)) {
        if (!$backendProcess.HasExited) { Stop-Process -Id $backendProcess.Id -ErrorAction SilentlyContinue }
        throw 'SOS.API did not become ready within 30 seconds. Run dotnet run --project Backend/SOS.API to inspect its startup error.'
    }
    Write-Output "SOS.API is ready (process $($backendProcess.Id))."
}
if ($Connection -eq 'USB') {
    & $AdbPath -s $DeviceId reverse "tcp:$Port" "tcp:$Port"
    if ($LASTEXITCODE -ne 0) { throw 'USB backend port forwarding failed. Reconnect the phone and try again.' }
    $reverseRules = @(& $AdbPath -s $DeviceId reverse --list)
    if ($LASTEXITCODE -ne 0 -or !($reverseRules -match "tcp:$Port\s+tcp:$Port")) {
        throw "ADB did not retain reverse forwarding for port $Port. Reconnect the phone and authorize USB debugging."
    }
    Write-Output "USB backend forwarding is ready on port $Port."
}
Push-Location -LiteralPath $mobileRoot
try {
    & $FlutterPath @flutterArguments
    if ($LASTEXITCODE -ne 0) { throw "Flutter exited with code $LASTEXITCODE." }
} finally {
    Pop-Location
}
