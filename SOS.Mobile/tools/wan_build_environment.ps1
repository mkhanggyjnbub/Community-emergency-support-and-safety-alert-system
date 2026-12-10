function Resolve-WanFlutterPath {
    param(
        [string]$MobileRoot,
        [string]$FlutterPath = 'flutter',
        [switch]$Explicit,
        [string]$SdkRoot = [IO.Path]::GetPathRoot($MobileRoot)
    )

    if (!$Explicit) {
        $profile = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'wan_build_profile.json') -Raw | ConvertFrom-Json
        $pinnedFlutter = Join-Path $SdkRoot "flutter-sos-$($profile.flutterVersion)/bin/flutter.bat"
        if (Test-Path -LiteralPath $pinnedFlutter -PathType Leaf) { return $pinnedFlutter }
    }
    $command = Get-Command $FlutterPath -ErrorAction SilentlyContinue
    if (!$command) { throw 'Flutter was not found. Install the pinned SDK or pass -FlutterPath.' }
    return $command.Source
}

function Get-WanBuildEnvironment {
    param([string]$MobileRoot, [string]$FlutterPath)

    $profile = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'wan_build_profile.json') -Raw | ConvertFrom-Json
    $versionOutput = @(& $FlutterPath --version --machine)
    if ($LASTEXITCODE -ne 0) { throw 'Could not inspect the selected Flutter SDK.' }
    $version = ($versionOutput -join "`n") | ConvertFrom-Json
    if ($version.frameworkVersion -ne $profile.flutterVersion -or $version.frameworkRevision -ne $profile.frameworkRevision) {
        throw "WAN build requires Flutter $($profile.flutterVersion) ($($profile.frameworkRevision)). Selected: $($version.frameworkVersion) at $FlutterPath. Install the pinned SDK separately and select its bin directory in PATH. See tools/TEAM_WAN_BUILD.md."
    }
    $doctor = @(& $FlutterPath doctor -v) -join "`n"
    # doctor can return nonzero for unrelated desktop tools/licenses. Inspect its actual Java path.
    $match = [regex]::Match($doctor, 'Java binary at:\s*([^\r\n]+)')
    if (!$match.Success) { throw 'Flutter did not report its Java binary. Run flutter doctor -v and configure a JDK 21.' }
    $javaExe = $match.Groups[1].Value.Trim()
    if (!(Test-Path -LiteralPath $javaExe) -and (Test-Path -LiteralPath ($javaExe + '.exe'))) { $javaExe += '.exe' }
    if (!(Test-Path -LiteralPath $javaExe)) { throw 'The Java binary selected by Flutter does not exist.' }
    # Windows PowerShell 5.1 wraps Java's normal stderr version output as ErrorRecords.
    $savedErrorPreference = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $javaOutput = @(& $javaExe -version 2>&1) -join "`n"
        $javaExitCode = $LASTEXITCODE
    } finally { $ErrorActionPreference = $savedErrorPreference }
    if ($javaExitCode -ne 0) { throw 'Could not inspect the JDK selected by Flutter.' }
    $javaMatch = [regex]::Match($javaOutput, '(?:openjdk|java) version "(\d+)')
    if (!$javaMatch.Success -or [int]$javaMatch.Groups[1].Value -ne $profile.javaMajorVersion) {
        throw "WAN build requires JDK $($profile.javaMajorVersion) selected by Flutter. Run flutter config --jdk-dir with the real JDK 21 directory, then retry. Selected binary: $javaExe"
    }
    $lockPath = Join-Path $MobileRoot 'pubspec.lock'
    if (!(Test-Path -LiteralPath $lockPath)) { throw 'pubspec.lock is required. Use the committed lockfile from the same checkout.' }
    [pscustomobject]@{
        FlutterVersion = $version.frameworkVersion
        FlutterExecutablePath = $FlutterPath
        FrameworkRevision = $version.frameworkRevision
        EngineRevision = $version.engineRevision
        DartVersion = $version.dartSdkVersion
        JavaExe = $javaExe
        JavaHome = Split-Path -Parent (Split-Path -Parent $javaExe)
        JavaVersion = ($javaOutput -split "`n")[0]
        LockSha256 = (Get-FileHash -LiteralPath $lockPath -Algorithm SHA256).Hash
        GoogleServerClientId = $profile.googleServerClientId
    }
}

function Restore-WanBuildDependencies {
    param([string]$MobileRoot, [string]$FlutterPath, [string]$ExpectedLockSha256)
    Push-Location -LiteralPath $MobileRoot
    try {
        & $FlutterPath pub get --enforce-lockfile
        if ($LASTEXITCODE -ne 0) { throw 'Dependency restore failed against pubspec.lock. Check the resolver output above, including minimum Dart/Flutter SDK requirements in the lockfile. Do not run pub upgrade to bypass this; use the committed lockfile and pinned Flutter SDK.' }
        if ((Get-FileHash -LiteralPath (Join-Path $MobileRoot 'pubspec.lock') -Algorithm SHA256).Hash -ne $ExpectedLockSha256) {
            throw 'pubspec.lock changed during restore. WAN build stopped before compiling.'
        }
    } finally { Pop-Location }
}
