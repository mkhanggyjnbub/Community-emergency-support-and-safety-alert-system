# No real Flutter, signing keys or Android builds; exercises source refresh and failure paths.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'isolated_release_workspace.ps1')
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('sos-isolated-release-' + [guid]::NewGuid().ToString('N'))
$previousChildFailure = $env:SOS_TEST_ISOLATED_CHILD_FAIL
$script:isolatedPubFailure = $false
function Invoke-IsolatedFlutterFixture {
    if ($args[0] -ne 'pub' -or $args[1] -ne 'get') { throw 'Unexpected Flutter command.' }
    if ($pwd.Path -eq $fixture) { throw 'Dependency resolution must not run in the original project.' }
    $global:LASTEXITCODE = if ($script:isolatedPubFailure) { 9 } else { 0 }
    if (!$script:isolatedPubFailure) { Set-Content -LiteralPath 'pubspec.lock' 'resolved isolated dependencies' }
}
function Assert-IsolatedRejected([scriptblock]$Action, [string]$Message) {
    try { & $Action | Out-Null }
    catch {
        if ($_.Exception.Message -notlike "*$Message*") { throw }
        return
    }
    throw "Expected rejection: $Message"
}
try {
    foreach ($directory in @('lib', 'assets', 'android', 'tools', 'config')) {
        New-Item -ItemType Directory -Path (Join-Path $fixture $directory) -Force | Out-Null
    }
    Set-Content -LiteralPath (Join-Path $fixture 'pubspec.yaml') 'name: fixture'
    Set-Content -LiteralPath (Join-Path $fixture 'pubspec.lock') 'user-modified original dependencies'
    Set-Content -LiteralPath (Join-Path $fixture 'lib/main.dart') 'fresh-one'
    @'
param($App, $Connection, $BuildNumber, $FlutterPath, [switch]$Isolated)
if (!$PSBoundParameters.ContainsKey('Isolated') -or $Isolated) { throw 'The nested builder must explicitly disable isolation.' }
if ($env:SOS_TEST_ISOLATED_CHILD_FAIL -eq '1') { throw 'Fixture signing verification failed.' }
$root = Split-Path -Parent $PSScriptRoot
$distribution = Join-Path $root 'build/distribution'
New-Item -ItemType Directory -Path $distribution -Force | Out-Null
$apk = Join-Path $distribution "community-sos-staff-wan-build$BuildNumber.apk"
Set-Content -LiteralPath $apk (Get-Content -LiteralPath (Join-Path $root 'lib/main.dart') -Raw).Trim()
@{ apkSha256 = (Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash } | ConvertTo-Json | Set-Content -LiteralPath ($apk + '.json')
Set-Content -LiteralPath ($apk + '.txt') 'fixture install instructions'
'@ | Set-Content -LiteralPath (Join-Path $fixture 'tools/build_release_apk.ps1')

    $originalLockHash = (Get-FileHash -LiteralPath (Join-Path $fixture 'pubspec.lock') -Algorithm SHA256).Hash
    $buildArguments = @{ App = 'staff'; Connection = 'WAN'; BuildNumber = 3; FlutterPath = 'Invoke-IsolatedFlutterFixture' }
    Invoke-IsolatedRelease -MobileRoot $fixture -BuildArguments $buildArguments | Out-Null
    $output = Join-Path $fixture 'build/distribution/community-sos-staff-wan-build3.apk'
    if ((Get-Content -LiteralPath $output -Raw).Trim() -ne 'fresh-one') { throw 'Verified output was not copied to the original project.' }
    if (!(Test-Path -LiteralPath ($output + '.json')) -or !(Test-Path -LiteralPath ($output + '.txt'))) { throw 'APK sidecars were not copied.' }

    Set-Content -LiteralPath (Join-Path $fixture 'lib/main.dart') 'fresh-two'
    Set-Content -LiteralPath (Join-Path $fixture 'build/staff-release-workspace/lib/stale.dart') 'deleted source'
    Invoke-IsolatedRelease -MobileRoot $fixture -BuildArguments $buildArguments | Out-Null
    if ((Get-Content -LiteralPath $output -Raw).Trim() -ne 'fresh-two' -or
        (Test-Path -LiteralPath (Join-Path $fixture 'build/staff-release-workspace/lib/stale.dart'))) {
        throw 'The isolated build reused stale source.'
    }
    if ((Get-Content -LiteralPath (Join-Path $fixture 'build/staff-release-workspace/pubspec.lock') -Raw).Trim() -ne 'resolved isolated dependencies') {
        throw 'The copied lockfile was not resolved in isolation.'
    }
    $outputHash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash
    $script:isolatedPubFailure = $true
    Assert-IsolatedRejected { Invoke-IsolatedRelease $fixture $buildArguments } 'Could not resolve dependencies'
    $script:isolatedPubFailure = $false
    $env:SOS_TEST_ISOLATED_CHILD_FAIL = '1'
    Assert-IsolatedRejected { Invoke-IsolatedRelease $fixture $buildArguments } 'Fixture signing verification failed'
    if ((Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash -ne $outputHash) { throw 'A failed build published a new APK.' }
    if ((Get-FileHash -LiteralPath (Join-Path $fixture 'pubspec.lock') -Algorithm SHA256).Hash -ne $originalLockHash) { throw 'The original user lockfile changed.' }
    if ($pwd.Path -eq (Join-Path $fixture 'build/staff-release-workspace')) { throw 'The isolated build did not restore the caller directory.' }
    Write-Output 'PASS: fresh source, deleted-source refresh, original lockfile preservation, verified output copy, pub failure and signing failure.'
} finally {
    $env:SOS_TEST_ISOLATED_CHILD_FAIL = $previousChildFailure
    $resolved = [IO.Path]::GetFullPath($fixture)
    $tempPrefix = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($tempPrefix, [StringComparison]::OrdinalIgnoreCase) -or
        (Split-Path -Leaf $resolved) -notlike 'sos-isolated-release-*') { throw 'Unsafe fixture cleanup path.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
