# Isolated fixtures: no real APK, device, install, or ADB server is used.
$ErrorActionPreference = 'Stop'
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('sos-wan-install-' + [guid]::NewGuid().ToString('N'))
$originalFailure = $env:SOS_WAN_INSTALL_TEST_FAIL
try {
    New-Item -ItemType Directory -Path $fixture | Out-Null
    $apk = Join-Path $fixture 'fixture.apk'
    $adb = Join-Path $fixture 'adb.cmd'
    $calls = Join-Path $fixture 'calls.txt'
    Set-Content -LiteralPath $apk -Value 'APK fixture for hash tests, not an Android package.'
    @'
@echo off
echo %*>>"%~dp0calls.txt"
if "%1"=="devices" (
  echo List of devices attached
  echo phone-test device
  exit /b 0
)
if "%3"=="install" goto install
if "%3"=="reverse" exit /b 0
exit /b 9
:install
if "%SOS_WAN_INSTALL_TEST_FAIL%"=="1" exit /b 1
echo Success
exit /b 0
'@ | Set-Content -LiteralPath $adb -Encoding ASCII
    $metadata = @{
        connection = 'WAN'; applicationId = 'com.example.community_emergency_sos'; buildNumber = 3
        signingCertificateSha1 = '4D:F6:4D:F7:C9:EE:6A:75:4C:0C:6D:D2:F6:9B:E1:B7:2F:CB:37:F2'
        apkSha256 = (Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash
    }
    $installer = Join-Path $PSScriptRoot 'install_wan_release.ps1'
    function Assert-Rejected([string]$Expected) {
        try { & $installer -ApkPath $apk -AdbPath $adb | Out-Null }
        catch {
            if ($_.Exception.Message -notlike "*$Expected*") { throw }
            return
        }
        throw "Expected rejection: $Expected"
    }
    Assert-Rejected 'metadata'
    $metadata | ConvertTo-Json | Set-Content -LiteralPath ($apk + '.json')
    $output = @(& $installer -ApkPath $apk -AdbPath $adb -DryRun)
    if (Test-Path -LiteralPath $calls) { throw 'DryRun invoked ADB.' }
    if (($output -join ' ') -notmatch 'install -r') { throw 'DryRun omitted safe update command.' }
    $env:SOS_WAN_INSTALL_TEST_FAIL = '0'
    & $installer -ApkPath $apk -AdbPath $adb | Out-Null
    $trace = Get-Content -LiteralPath $calls -Raw
    if ($trace -notmatch '-s phone-test install -r' -or $trace -match 'reverse|uninstall|clear') {
        throw 'WAN installer used an unexpected device command.'
    }
    $env:SOS_WAN_INSTALL_TEST_FAIL = '1'
    Assert-Rejected 'never uninstalls'
    $trace = Get-Content -LiteralPath $calls -Raw
    if ($trace -match 'reverse|uninstall|clear') { throw 'Failed install attempted a destructive fallback.' }
    $env:SOS_WAN_INSTALL_TEST_FAIL = '0'
    & (Join-Path $PSScriptRoot 'connect_release_usb.ps1') -ApkPath $apk -AdbPath $adb | Out-Null
    $trace = Get-Content -LiteralPath $calls -Raw
    if ($trace -notmatch '-s phone-test reverse tcp:5080 tcp:5080') { throw 'Default USB forwarding regressed.' }
    $metadata.connection = 'USB'
    $metadata | ConvertTo-Json | Set-Content -LiteralPath ($apk + '.json')
    Assert-Rejected 'Expected a WAN release'
    $metadata.connection = 'WAN'
    $metadata.signingCertificateSha1 = 'WRONG'
    $metadata | ConvertTo-Json | Set-Content -LiteralPath ($apk + '.json')
    Assert-Rejected 'Expected a WAN release'
    $metadata.signingCertificateSha1 = 'A9:3A:75:4A:9D:B5:D9:1D:B2:BA:54:B6:B0:DC:7B:82:26:C4:49:CB'
    $metadata | ConvertTo-Json | Set-Content -LiteralPath ($apk + '.json')
    Assert-Rejected 'Expected a WAN release'
    $metadata.signingCertificateSha1 = '4D:F6:4D:F7:C9:EE:6A:75:4C:0C:6D:D2:F6:9B:E1:B7:2F:CB:37:F2'
    $metadata.apkSha256 = 'WRONG'
    $metadata | ConvertTo-Json | Set-Content -LiteralPath ($apk + '.json')
    Assert-Rejected 'hash does not match'
    Write-Output 'PASS: missing metadata, DryRun, WAN install, failed install without uninstall, default USB forwarding, wrong mode, wrong certificate, hash mismatch.'
} finally {
    $env:SOS_WAN_INSTALL_TEST_FAIL = $originalFailure
    $resolved = [IO.Path]::GetFullPath($fixture)
    $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if (!$resolved.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase) -or
        (Split-Path -Leaf $resolved) -notlike 'sos-wan-install-*') { throw 'Unsafe fixture cleanup path.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
