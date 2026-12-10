# Validation only: no build, install, ADB or network requests.
$ErrorActionPreference = 'Stop'
$builder = Join-Path $PSScriptRoot 'build_wan_release_apk.ps1'
$validApi = 'https://api.example.com/api'
$validHub = 'https://api.example.com/hubs/safety-alerts'
foreach ($entry in @(
    @('', $validHub),
    @('http://api.example.com/api', $validHub),
    @($validApi, 'http://api.example.com/hubs/safety-alerts'),
    @('https://127.0.0.1/api', $validHub),
    @('https://user:password@api.example.com/api', $validHub),
    @('https://api.example.com/api?token=example', $validHub),
    @('https://api.example.com/wrong', $validHub)
)) {
    $rejected = $false
    try { & $builder -ApiBaseUrl $entry[0] -SignalRHubUrl $entry[1] -DryRun | Out-Null }
    catch { $rejected = $true }
    if (!$rejected) { throw 'Unsafe or incomplete WAN configuration was accepted.' }
}
$output = @(& $builder -ApiBaseUrl $validApi -SignalRHubUrl $validHub -DryRun)
if (($output -join "`n") -notmatch 'API_CONNECTION=wan') { throw 'WAN mode was not passed to Flutter.' }
if (($output -join "`n") -notmatch 'Dry run: no build') { throw 'DryRun did not reach validation completion.' }
Write-Output 'PASS: seven invalid WAN configurations rejected; HTTPS dry run includes WAN mode.'

$releaseBuilder = Join-Path $PSScriptRoot 'build_release_apk.ps1'
$renderPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'config/render.json'
$render = Get-Content -LiteralPath $renderPath -Raw | ConvertFrom-Json
foreach ($app in @('user', 'staff')) {
    $output = (& $releaseBuilder -App $app -DryRun) -join "`n"
    if ($output -notmatch "--flavor $app " -or
        $output -notmatch 'API_CONNECTION=wan' -or
        $output -notmatch [regex]::Escape("--dart-define=API_BASE_URL=$($render.API_BASE_URL)") -or
        $output -notmatch [regex]::Escape("--dart-define=SIGNALR_HUB_URL=$($render.SIGNALR_HUB_URL)")) {
        throw "Expected the $app flavor and Render configuration."
    }
    if (($output -match 'Isolated mode:') -ne ($app -eq 'staff')) {
        throw 'Only Staff WAN builds should default to an isolated workspace.'
    }
    $expectedCertificate = if ($app -eq 'user') {
        '4D:F6:4D:F7:C9:EE:6A:75:4C:0C:6D:D2:F6:9B:E1:B7:2F:CB:37:F2'
    } else {
        '98:4B:0C:AF:07:1A:1C:AA:E9:57:EB:C3:7E:E5:BB:52:F5:0F:07:5A'
    }
    if ($output -notmatch [regex]::Escape("Expected signing certificate SHA-1: $expectedCertificate")) {
        throw "The $app build selected an unexpected signing certificate."
    }
}
$strictOutput = (& $releaseBuilder -App staff -Isolated:$false -DryRun) -join "`n"
if ($strictOutput -match 'Isolated mode:') { throw 'An explicit isolation opt-out was ignored.' }
Write-Output 'PASS: User and Staff select distinct flavors, the shared Render profile, Staff isolation by default and explicit opt-out.'
