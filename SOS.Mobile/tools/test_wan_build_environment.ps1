# Isolated toolchain fixtures; no real Flutter, Java, SDK configuration or device calls.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'wan_build_environment.ps1')
$profile = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'wan_build_profile.json') -Raw | ConvertFrom-Json
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('sos-wan-environment-' + [guid]::NewGuid().ToString('N'))
$originalJavaMajor = $env:SOS_TEST_JAVA_MAJOR
$script:fixtureFlutterVersion = $profile.flutterVersion
$script:fixtureRevision = $profile.frameworkRevision
$script:fixturePubFailure = $false
$script:fixturePubMutation = $false
function Invoke-FlutterFixture {
    $global:LASTEXITCODE = 0
    if ($args[0] -eq '--version') {
        @{ frameworkVersion = $script:fixtureFlutterVersion; frameworkRevision = $script:fixtureRevision
           engineRevision = 'test-engine'; dartSdkVersion = 'test-dart' } | ConvertTo-Json
    } elseif ($args[0] -eq 'doctor') {
        "Java binary at: $(Join-Path $fixture 'jdk/bin/java.cmd')"
        $global:LASTEXITCODE = 1 # An unrelated license warning must not hide valid Java.
    } elseif ($args[0] -eq 'pub') {
        if ($args -notcontains '--enforce-lockfile') { throw 'Restore failed to enforce the lockfile.' }
        if ($script:fixturePubFailure) { $global:LASTEXITCODE = 9 }
        if ($script:fixturePubMutation) { Add-Content -LiteralPath (Join-Path $fixture 'pubspec.lock') 'changed' }
    } else { throw 'Unexpected Flutter command in environment check.' }
}
function Assert-Rejected([scriptblock]$Action, [string]$Message) {
    try { & $Action | Out-Null }
    catch {
        if ($_.Exception.Message -notlike "*$Message*") { throw }
        return
    }
    throw "Expected rejection: $Message"
}
try {
    New-Item -ItemType Directory -Path (Join-Path $fixture 'jdk/bin') -Force | Out-Null
    @'
@echo off
echo openjdk version "%SOS_TEST_JAVA_MAJOR%.0.1"
exit /b 0
'@ | Set-Content -LiteralPath (Join-Path $fixture 'jdk/bin/java.cmd') -Encoding ASCII
    $lockPath = Join-Path $fixture 'pubspec.lock'
    Set-Content -LiteralPath $lockPath 'fixture lock'
    $env:SOS_TEST_JAVA_MAJOR = '21'
    $result = Get-WanBuildEnvironment -MobileRoot $fixture -FlutterPath Invoke-FlutterFixture
    if ($result.FlutterVersion -ne $profile.flutterVersion -or !$result.LockSha256 -or !$result.GoogleServerClientId) {
        throw 'Validated build metadata is incomplete.'
    }
    $script:fixtureFlutterVersion = '3.41.9'
    Assert-Rejected { Get-WanBuildEnvironment $fixture Invoke-FlutterFixture } 'requires Flutter'
    $script:fixtureFlutterVersion = $profile.flutterVersion
    $script:fixtureRevision = 'different-framework'
    Assert-Rejected { Get-WanBuildEnvironment $fixture Invoke-FlutterFixture } 'requires Flutter'
    $script:fixtureRevision = $profile.frameworkRevision
    $env:SOS_TEST_JAVA_MAJOR = '17'
    Assert-Rejected { Get-WanBuildEnvironment $fixture Invoke-FlutterFixture } 'requires JDK 21'
    $env:SOS_TEST_JAVA_MAJOR = '25'
    Assert-Rejected { Get-WanBuildEnvironment $fixture Invoke-FlutterFixture } 'requires JDK 21'
    $env:SOS_TEST_JAVA_MAJOR = '21'
    Assert-Rejected { Get-WanBuildEnvironment (Join-Path $fixture 'absent') Invoke-FlutterFixture } 'pubspec.lock is required'
    Restore-WanBuildDependencies $fixture Invoke-FlutterFixture $result.LockSha256
    $script:fixturePubFailure = $true
    Assert-Rejected { Restore-WanBuildDependencies $fixture Invoke-FlutterFixture $result.LockSha256 } 'Dependency restore failed'
    $script:fixturePubFailure = $false
    $script:fixturePubMutation = $true
    Assert-Rejected { Restore-WanBuildDependencies $fixture Invoke-FlutterFixture $result.LockSha256 } 'pubspec.lock changed'
    Write-Output 'PASS: pinned SDK, revision, JDK 17/25 rejection, doctor warning, lockfile presence, locked restore, restore failure and lock mutation.'
} finally {
    $env:SOS_TEST_JAVA_MAJOR = $originalJavaMajor
    $resolved = [IO.Path]::GetFullPath($fixture)
    if (!$resolved.StartsWith([IO.Path]::GetFullPath([IO.Path]::GetTempPath()), [StringComparison]::OrdinalIgnoreCase) -or
        (Split-Path -Leaf $resolved) -notlike 'sos-wan-environment-*') { throw 'Unsafe fixture cleanup path.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
