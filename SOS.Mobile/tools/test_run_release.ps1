# Run without a phone, Flutter build or changes to the real ADB server.
$ErrorActionPreference = 'Stop'
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('sos-release-test-' + [guid]::NewGuid().ToString('N'))
$originalPath = $env:PATH
$listener = $null
try {
    New-Item -ItemType Directory -Path (Join-Path $fixture 'android') -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path (Split-Path $PSScriptRoot) 'run_release.ps1') -Destination $fixture
    Set-Content -LiteralPath (Join-Path $fixture 'android/key.properties') -Value '# Test fixture; no credentials.'
    @'
@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0adb-mock.ps1" %*
exit /b %errorlevel%
'@ | Set-Content -LiteralPath (Join-Path $fixture 'adb.cmd')
    @'
Add-Content -LiteralPath "$PSScriptRoot/adb-calls.txt" -Value ($args -join ' ')
if ($args[0] -eq 'devices') {
    if ($env:SOS_TEST_ADB_LIST_FAIL -eq '1') { exit 3 }
    Write-Output 'List of devices attached'
    foreach ($entry in ($env:SOS_TEST_DEVICES -split ';')) { if ($entry) { Write-Output $entry } }
    exit 0
}
if ($args -contains 'getprop') {
    if ($args[1] -eq 'network-emulator') { Write-Output '1' } else { Write-Output '0' }
    exit 0
}
if ($args -contains 'reverse') { exit ([int]$env:SOS_TEST_REVERSE_EXIT) }
exit 9
'@ | Set-Content -LiteralPath (Join-Path $fixture 'adb-mock.ps1')
    @'
@echo off
echo %*>>"%~dp0flutter-calls.txt"
exit /b %SOS_TEST_FLUTTER_EXIT%
'@ | Set-Content -LiteralPath (Join-Path $fixture 'flutter.cmd')
    $env:PATH = $fixture + [IO.Path]::PathSeparator + $originalPath
    $env:SOS_TEST_DEVICES = 'phone-one device model:Test;emulator-5554 device;network-emulator device;locked unauthorized'
    $env:SOS_TEST_REVERSE_EXIT = '0'
    $env:SOS_TEST_FLUTTER_EXIT = '0'
    $env:SOS_TEST_ADB_LIST_FAIL = '0'

    function Invoke-Case([string]$Name, [string]$Arguments, [int]$ExpectedExit, [string]$ExpectedOutput) {
        $start = New-Object System.Diagnostics.ProcessStartInfo
        $start.FileName = (Get-Command powershell.exe).Source
        $start.Arguments = '-NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $fixture 'run_release.ps1') + '" ' + $Arguments
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        $start.RedirectStandardOutput = $true
        $start.RedirectStandardError = $true
        $process = [Diagnostics.Process]::Start($start)
        $stdoutTask = $process.StandardOutput.ReadToEndAsync()
        $stderrTask = $process.StandardError.ReadToEndAsync()
        if (!$process.WaitForExit(20000)) { $process.Kill(); throw "$Name timed out." }
        $output = $stdoutTask.Result + $stderrTask.Result
        if ($process.ExitCode -ne $ExpectedExit -or $output -notmatch $ExpectedOutput) {
            throw "$Name failed: exit=$($process.ExitCode), output=$output"
        }
        Write-Output "PASS $Name"
    }

    Invoke-Case 'DryRun selects the physical phone and supplies both URLs' '-DryRun' 0 'flutter run --release -d phone-one --flavor user --dart-define=API_BASE_URL=http://127.0.0.1:5080/api --dart-define=SIGNALR_HUB_URL=http://127.0.0.1:5080/hubs/safety-alerts'
    $calls = Get-Content -LiteralPath (Join-Path $fixture 'adb-calls.txt') -Raw
    if ($calls -match 'reverse|install' -or (Test-Path (Join-Path $fixture 'flutter-calls.txt'))) { throw 'DryRun changed state.' }
    Invoke-Case 'Reject an explicit emulator' '-DryRun -DeviceId emulator-5554' 1 'not connected or authorized'
    Invoke-Case 'Reject a network emulator' '-DryRun -DeviceId network-emulator' 1 'not connected or authorized'
    $env:SOS_TEST_DEVICES = 'phone-one device;phone-two device'
    Invoke-Case 'Require DeviceId for multiple phones' '-DryRun' 1 'Multiple phones'
    Invoke-Case 'Allow explicit physical device' '-DryRun -DeviceId phone-two -Port 5099' 0 '127.0.0.1:5099/hubs/safety-alerts'
    $env:SOS_TEST_DEVICES = 'locked unauthorized;emulator-5554 device'
    Invoke-Case 'Reject no authorized phones' '-DryRun' 1 'No authorized physical Android phone'
    $env:SOS_TEST_ADB_LIST_FAIL = '1'
    Invoke-Case 'Report ADB discovery failure' '-DryRun' 1 'Could not list Android devices'
    $env:SOS_TEST_ADB_LIST_FAIL = '0'
    $env:SOS_TEST_DEVICES = 'phone-one device'

    $listener = New-Object System.Net.Sockets.TcpListener([Net.IPAddress]::Loopback, 0)
    $listener.Start()
    $testPort = $listener.LocalEndpoint.Port
    Invoke-Case 'Forward USB before invoking Flutter' "-Port $testPort" 0 'ADB reverse ready'
    $calls = Get-Content -LiteralPath (Join-Path $fixture 'flutter-calls.txt') -Raw
    if ($calls -notmatch "run --release -d phone-one --flavor user --dart-define=API_BASE_URL=http://127.0.0.1:$testPort/api" -or $calls -match 'uninstall') { throw 'Incorrect Flutter invocation.' }
    $env:SOS_TEST_FLUTTER_EXIT = '7'
    Invoke-Case 'Propagate Flutter exit code' "-Port $testPort" 7 'failed with exit code 7'
    $env:SOS_TEST_REVERSE_EXIT = '5'
    Invoke-Case 'Stop on forwarding failure' "-Port $testPort" 1 'USB backend forwarding failed'
    $listener.Stop(); $listener = $null
    Invoke-Case 'Stop before forwarding when Backend is down' "-Port $testPort" 1 "Start SOS.API on port $testPort first."
} finally {
    if ($listener) { $listener.Stop() }
    $env:PATH = $originalPath
    foreach ($name in @('SOS_TEST_DEVICES', 'SOS_TEST_REVERSE_EXIT', 'SOS_TEST_FLUTTER_EXIT', 'SOS_TEST_ADB_LIST_FAIL')) {
        Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue
    }
    $resolvedFixture = [IO.Path]::GetFullPath($fixture)
    $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if ($resolvedFixture.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase) -and (Split-Path $resolvedFixture -Leaf) -like 'sos-release-test-*') {
        Remove-Item -LiteralPath $resolvedFixture -Recurse -Force
    }
}
