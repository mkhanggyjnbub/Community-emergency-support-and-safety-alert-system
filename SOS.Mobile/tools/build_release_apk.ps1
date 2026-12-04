param(
    [ValidateRange(1, 65535)]
    [int]$Port = 5080,
    [ValidateRange(1, 2147483647)]
    [int]$BuildNumber = 2,
    [string]$ExpectedSigningSha1,
    [switch]$DryRun,
    [switch]$Isolated,
    [ValidateSet('USB', 'WAN')]
    [string]$Connection = 'USB',
    [string]$ApiBaseUrl,
    [string]$SignalRHubUrl,
    [string]$GoogleServerClientId,
    [string]$FlutterPath = 'flutter',
    [ValidateSet('user', 'staff')]
    [string]$App = 'user'
)

$ErrorActionPreference = 'Stop'
$App = $App.ToLowerInvariant()
$mobileRoot = Split-Path -Parent $PSScriptRoot
$isStaff = $App -eq 'staff'
$applicationId = if ($isStaff) { 'com.example.community_emergency_sos_staff' } else { 'com.example.community_emergency_sos' }
$artifactName = if ($isStaff) { 'community-sos-staff' } else { 'community-sos' }
if (!$PSBoundParameters.ContainsKey('ExpectedSigningSha1')) {
    $ExpectedSigningSha1 = if ($isStaff) {
        '98:4B:0C:AF:07:1A:1C:AA:E9:57:EB:C3:7E:E5:BB:52:F5:0F:07:5A'
    } else {
        'A9:3A:75:4A:9D:B5:D9:1D:B2:BA:54:B6:B0:DC:7B:82:26:C4:49:CB'
    }
}
if ($PSBoundParameters.ContainsKey('App') -and !$PSBoundParameters.ContainsKey('Connection')) {
    $Connection = 'WAN'
}
if ($isStaff -and $Connection -eq 'WAN' -and !$PSBoundParameters.ContainsKey('Isolated')) {
    $Isolated = $true
}
if ($Connection -eq 'WAN') {
    if ($PSBoundParameters.ContainsKey('App') -and
        !$PSBoundParameters.ContainsKey('ApiBaseUrl') -and !$PSBoundParameters.ContainsKey('SignalRHubUrl')) {
        $render = Get-Content -LiteralPath (Join-Path $mobileRoot 'config/render.json') -Raw | ConvertFrom-Json
        $ApiBaseUrl = $render.API_BASE_URL
        $SignalRHubUrl = $render.SIGNALR_HUB_URL
        if (!$GoogleServerClientId) { $GoogleServerClientId = $render.GOOGLE_SERVER_CLIENT_ID }
    }
    foreach ($entry in @(@('API_BASE_URL', $ApiBaseUrl, '/api'), @('SIGNALR_HUB_URL', $SignalRHubUrl, '/hubs/safety-alerts'))) {
        $uri = $null
        if (![uri]::TryCreate($entry[1], [UriKind]::Absolute, [ref]$uri) -or
            $uri.Scheme -ne 'https' -or !$uri.Host -or $uri.UserInfo -or $uri.Query -or $uri.Fragment -or
            $uri.AbsolutePath -cne $entry[2] -or $uri.Host -in @('localhost', '127.0.0.1', '10.0.2.2', '[::1]')) {
            throw "$($entry[0]) must be an explicit public HTTPS URL ending in $($entry[2]), without credentials, query or fragment."
        }
    }
    if ($GoogleServerClientId -and $GoogleServerClientId -notmatch '^[A-Za-z0-9-]+\.apps\.googleusercontent\.com$') {
        throw 'GoogleServerClientId must be a Web OAuth client ID.'
    }
}
if ($Connection -eq 'WAN') {
    . (Join-Path $PSScriptRoot 'wan_build_environment.ps1')
    $FlutterPath = Resolve-WanFlutterPath -MobileRoot $mobileRoot -FlutterPath $FlutterPath -Explicit:($PSBoundParameters.ContainsKey('FlutterPath'))
}
$flutterCommand = Get-Command $FlutterPath -ErrorAction SilentlyContinue
if (!$flutterCommand) { throw 'Flutter was not found. Add Flutter/bin to PATH.' }
$wanEnvironment = $null
if ($Connection -eq 'WAN') {
    $wanEnvironment = Get-WanBuildEnvironment -MobileRoot $mobileRoot -FlutterPath $flutterCommand.Source
    if (!$GoogleServerClientId) { $GoogleServerClientId = $wanEnvironment.GoogleServerClientId }
    $wanEnvironment.GoogleServerClientId = $GoogleServerClientId
    Write-Output "WAN toolchain: Flutter $($wanEnvironment.FlutterVersion) | $($wanEnvironment.JavaVersion)"
    Write-Output "Flutter executable: $($flutterCommand.Source)"
    Write-Output "Dependency lock SHA-256: $($wanEnvironment.LockSha256)"
}
$expectedSha = ($ExpectedSigningSha1 -replace ':', '').ToLowerInvariant()
if ($expectedSha -notmatch '^[0-9a-f]{40}$') { throw 'ExpectedSigningSha1 must be a certificate SHA-1 fingerprint.' }
$apiUrl = "http://127.0.0.1:$Port/api"
$hubUrl = "http://127.0.0.1:$Port/hubs/safety-alerts"
if ($Connection -eq 'WAN') { $apiUrl = $ApiBaseUrl; $hubUrl = $SignalRHubUrl }
$arguments = @('build', 'apk', '--release', '--flavor', $App, "--build-number=$BuildNumber",
    "--dart-define=API_BASE_URL=$apiUrl", "--dart-define=SIGNALR_HUB_URL=$hubUrl")
if ($Connection -eq 'WAN') { $arguments += @('--no-pub', '--dart-define=API_CONNECTION=wan') }
if ($GoogleServerClientId) { $arguments += "--dart-define=GOOGLE_SERVER_CLIENT_ID=$GoogleServerClientId" }
Write-Output "Release APK for $App | Connection: $Connection | Build: $BuildNumber"
Write-Output "API: $apiUrl"
Write-Output "SignalR: $hubUrl"
Write-Output "Expected signing certificate SHA-1: $ExpectedSigningSha1"
if ($GoogleServerClientId) { Write-Output "Google Web client ID: $GoogleServerClientId" }
if ($DryRun) {
    Write-Output ('Flutter arguments: ' + ($arguments -join ' '))
    if ($Isolated) { Write-Output 'Isolated mode: build a fresh source copy and preserve the original lockfile.' }
    Write-Output 'Dry run: no build, installation, or USB configuration performed.'
    return
}
if ($Isolated) {
    . (Join-Path $PSScriptRoot 'isolated_release_workspace.ps1')
    $isolatedArguments = @{
        App = $App; Connection = $Connection; Port = $Port; BuildNumber = $BuildNumber
        ExpectedSigningSha1 = $ExpectedSigningSha1; FlutterPath = $flutterCommand.Source
    }
    if ($Connection -eq 'WAN') {
        $isolatedArguments.ApiBaseUrl = $ApiBaseUrl
        $isolatedArguments.SignalRHubUrl = $SignalRHubUrl
    }
    if ($GoogleServerClientId) { $isolatedArguments.GoogleServerClientId = $GoogleServerClientId }
    Invoke-IsolatedRelease -MobileRoot $mobileRoot -BuildArguments $isolatedArguments
    return
}
if (!$isStaff -and !(Test-Path -LiteralPath (Join-Path $mobileRoot 'android/key.properties'))) {
    throw 'Configure android/key.properties on the build computer. Do not distribute signing keys with the APK.'
}

$sdkRoots = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, (Join-Path $env:LOCALAPPDATA 'Android/sdk'))
$buildTools = $null
foreach ($sdkRoot in $sdkRoots) {
    if (!$sdkRoot -or !(Test-Path -LiteralPath (Join-Path $sdkRoot 'build-tools'))) { continue }
    $buildTools = Get-ChildItem -LiteralPath (Join-Path $sdkRoot 'build-tools') -Directory |
        Where-Object { $_.Name -match '^\d+\.\d+\.\d+$' -and
            (Test-Path -LiteralPath (Join-Path $_.FullName 'lib/apksigner.jar')) -and
            (Test-Path -LiteralPath (Join-Path $_.FullName 'aapt2.exe')) } |
        Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    if ($buildTools) { break }
}
if (!$buildTools) { throw 'Android SDK Build-Tools were not found. Set ANDROID_HOME.' }
$javaExe = if ($wanEnvironment) { $wanEnvironment.JavaExe } else { $null }
$javaHomes = @((Join-Path $env:ProgramFiles 'Android/Android Studio/jbr'), $env:JAVA_HOME)
foreach ($javaHome in $javaHomes) {
    if (!$javaExe -and $javaHome -and (Test-Path -LiteralPath (Join-Path $javaHome 'bin/java.exe'))) {
        $javaExe = Join-Path $javaHome 'bin/java.exe'
        break
    }
}
if (!$javaExe) { throw 'A Java 17+ runtime is required. Set JAVA_HOME or install Android Studio.' }

$originalJavaHome = $env:JAVA_HOME
Push-Location $mobileRoot
try {
    if ($wanEnvironment) {
        $env:JAVA_HOME = $wanEnvironment.JavaHome
        Restore-WanBuildDependencies -MobileRoot $mobileRoot -FlutterPath $flutterCommand.Source -ExpectedLockSha256 $wanEnvironment.LockSha256
    }
    & $flutterCommand.Source @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Flutter release build failed.' }
    $apk = Join-Path $mobileRoot "build/app/outputs/flutter-apk/app-$App-release.apk"
    if (!(Test-Path -LiteralPath $apk)) { throw 'The release APK was not produced.' }
    $certificate = @(& $javaExe -jar (Join-Path $buildTools.FullName 'lib/apksigner.jar') verify --print-certs $apk)
    if ($LASTEXITCODE -ne 0) { throw 'APK signature verification failed.' }
    $shaLines = @($certificate | Where-Object { $_ -match 'certificate SHA-1 digest:\s*([0-9a-fA-F]+)' })
    if ($shaLines.Count -ne 1) {
        throw 'Expected exactly one APK signing certificate.'
    }
    $shaMatch = [regex]::Match($shaLines[0], 'certificate SHA-1 digest:\s*([0-9a-fA-F]+)')
    if (!$shaMatch.Success -or $shaMatch.Groups[1].Value.ToLowerInvariant() -ne $expectedSha) {
        throw 'The APK signing certificate differs from the registered release certificate. APK not packaged for distribution.'
    }
    $badging = @(& (Join-Path $buildTools.FullName 'aapt2.exe') dump badging $apk)
    if ($LASTEXITCODE -ne 0) { throw 'Could not inspect the release APK package.' }
    $packageLine = $badging | Where-Object { $_ -match '^package:' } | Select-Object -First 1
    if ($packageLine -notmatch "name='$([regex]::Escape($applicationId))'") {
        throw "Unexpected application ID in the release APK. Expected $applicationId."
    }
    if ($badging -match '^application-debuggable') { throw 'The release APK is unexpectedly debuggable.' }
    $distribution = Join-Path $mobileRoot 'build/distribution'
    New-Item -ItemType Directory -Force -Path $distribution | Out-Null
    $output = Join-Path $distribution "$artifactName-$($Connection.ToLowerInvariant())-build$BuildNumber.apk"
    Copy-Item -LiteralPath $apk -Destination $output
    $hash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash
    [ordered]@{
        file = Split-Path -Leaf $output
        applicationId = $applicationId
        app = $App
        buildNumber = $BuildNumber
        connection = $Connection
        googleServerClientIdOverride = $GoogleServerClientId
        googleServerClientId = $GoogleServerClientId
        buildEnvironment = $wanEnvironment
        apiBaseUrl = $apiUrl
        signalRHubUrl = $hubUrl
        signingCertificateSha1 = $ExpectedSigningSha1
        apkSha256 = $hash
    } | ConvertTo-Json | Set-Content -Encoding UTF8 -LiteralPath ($output + '.json')
    if ($Connection -eq 'USB') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'connect_release_usb.ps1') -Destination $distribution
    $apkName = Split-Path -Leaf $output
    @"
Community SOS release APK for USB demos

APK: $apkName
Certificate SHA-1: $ExpectedSigningSha1

1. Start the current Backend on this computer, port $Port.
2. Connect the Android phone with USB and authorize USB debugging.
3. To install/update this APK and forward the Backend port, run:
   .\connect_release_usb.ps1 -ApkPath .\$apkName -Port $Port
4. For an already installed APK, run:
   .\connect_release_usb.ps1 -Port $Port
5. Open the app. Internet is still required for Google account selection.

The demo computer needs Android Platform-Tools/ADB. Recipients do not need
Flutter or a signing keystore. Do not use flutter run to launch this release.
Keep the cable connected; reconnect forwarding when changing computers.

A debug APK signed with a different key cannot be updated in place by this APK.
Preserve pending SOS/evidence before deciding how to replace a debug installation.
The connection script never automatically uninstalls an existing app.
"@ | Set-Content -Encoding UTF8 -LiteralPath (Join-Path $distribution 'README.txt')
    } else {
        "WAN APK: $(Split-Path -Leaf $output)`nAPI: $apiUrl`nSignalR: $hubUrl`nInstall/update the signed APK. No USB or ADB reverse required. Internet and Google Play services are required." |
            Set-Content -Encoding UTF8 -LiteralPath ($output + '.txt')
    }
    Write-Output "Verified release APK: $output"
    Write-Output "APK SHA-256: $hash"
    Write-Output 'Distribute the APK only. The recipient does not need Flutter or the signing keystore.'
} finally {
    $env:JAVA_HOME = $originalJavaHome
    Pop-Location
}
