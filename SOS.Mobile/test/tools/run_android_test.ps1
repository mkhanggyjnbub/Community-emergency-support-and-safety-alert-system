$ErrorActionPreference = 'Stop'
$mobileRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$runner = Join-Path $mobileRoot 'tools/run_android.ps1'
$fixture = Join-Path ([System.IO.Path]::GetTempPath()) ('sos-android-run-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$originalMode = $env:SOS_ANDROID_RUN_TEST_MODE
$adb = Join-Path $fixture 'adb.cmd'
$flutter = Join-Path $fixture 'flutter.cmd'
@'
@echo off
if "%3"=="reverse" if "%SOS_ANDROID_RUN_TEST_MODE%"=="reverse-failure" exit /b 1
if "%1"=="devices" (
  echo List of devices attached
  if "%SOS_ANDROID_RUN_TEST_MODE%"=="none" exit /b 0
  echo phone-test device product:test model:Test transport_id:1
  if "%SOS_ANDROID_RUN_TEST_MODE%"=="multiple" echo phone-second device product:test model:Second transport_id:2
  exit /b 0
)
if "%3"=="get-devpath" (
  if "%SOS_ANDROID_RUN_TEST_MODE%"=="lan" (
    echo tcp:192.168.1.5
  ) else (
    echo usb:1-1
  )
  exit /b 0
)
if "%1"=="-d" (
  if "%SOS_ANDROID_RUN_TEST_MODE%"=="lan" exit /b 1
  echo phone-test
  exit /b 0
)
if "%3"=="reverse" (
  echo REVERSE:%*
  if "%SOS_ANDROID_RUN_TEST_MODE%"=="reverse-failure" exit /b 1
  exit /b 0
)
exit /b 1
'@ | Set-Content -LiteralPath $adb -Encoding ASCII
@'
@echo off
echo FLUTTER:%*
exit /b 0
'@ | Set-Content -LiteralPath $flutter -Encoding ASCII

function Assert-Output($Output, [string]$Expected) {
    if (($Output -join "`n") -notlike "*$Expected*") { throw "Missing expected output: $Expected" }
}
function Assert-Failure([scriptblock]$Action, [string]$Expected) {
    try { & $Action | Out-Null } catch {
        if ($_.Exception.Message -notlike "*$Expected*") { throw }
        return
    }
    throw "Expected failure: $Expected"
}
try {
    $env:SOS_ANDROID_RUN_TEST_MODE = 'usb'
    $output = & $runner -AdbPath $adb -FlutterPath $flutter -Connection Auto -DryRun
    Assert-Output $output 'Connection: USB'
    Assert-Output $output 'http://127.0.0.1:5080/api'
    if (($output -join '') -match 'REVERSE:|FLUTTER:') { throw 'DryRun performed a mutation.' }
    $output = & $runner -AdbPath $adb -FlutterPath $flutter -Connection USB
    Assert-Output $output 'REVERSE:-s phone-test reverse tcp:5080 tcp:5080'
    Assert-Output $output 'FLUTTER:run -d phone-test'
    Assert-Output $output '--dart-define=SIGNALR_HUB_URL=http://127.0.0.1:5080/hubs/safety-alerts'

    $env:SOS_ANDROID_RUN_TEST_MODE = 'lan'
    $output = & $runner -AdbPath $adb -FlutterPath $flutter -Connection Auto -LanHost 192.168.1.10
    Assert-Output $output 'Connection: LAN'
    Assert-Output $output '--dart-define=API_BASE_URL=http://192.168.1.10:5080/api'
    if (($output -join '') -match 'REVERSE:') { throw 'LAN mode configured USB forwarding.' }
    Assert-Failure { & $runner -AdbPath $adb -FlutterPath $flutter -Connection USB } 'USB mode requires'
    Assert-Failure { & $runner -AdbPath $adb -FlutterPath $flutter -Connection LAN -LanHost 127.0.0.1 } 'LanHost must'

    $env:SOS_ANDROID_RUN_TEST_MODE = 'multiple'
    Assert-Failure { & $runner -AdbPath $adb -FlutterPath $flutter -DryRun } 'Multiple phones'
    $output = & $runner -AdbPath $adb -FlutterPath $flutter -DeviceId phone-second -Connection USB -DryRun
    Assert-Output $output 'Device: phone-second'

    $env:SOS_ANDROID_RUN_TEST_MODE = 'none'
    Assert-Failure { & $runner -AdbPath $adb -FlutterPath $flutter -DryRun } 'No authorized Android phone'
    $env:SOS_ANDROID_RUN_TEST_MODE = 'reverse-failure'
    Assert-Failure { & $runner -AdbPath $adb -FlutterPath $flutter -Connection USB } 'port forwarding failed'
    Write-Output 'Android runner checks passed: USB, LAN, Auto, DryRun, device selection and failure handling.'
} finally {
    $env:SOS_ANDROID_RUN_TEST_MODE = $originalMode
    $resolvedFixture = [System.IO.Path]::GetFullPath($fixture)
    $resolvedTemp = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
    if (!$resolvedFixture.StartsWith($resolvedTemp, [System.StringComparison]::OrdinalIgnoreCase) -or
        (Split-Path -Leaf $resolvedFixture) -notlike 'sos-android-run-*') {
        throw 'Refusing to remove a directory outside the test fixture.'
    }
    Remove-Item -LiteralPath $resolvedFixture -Recurse -Force
}
