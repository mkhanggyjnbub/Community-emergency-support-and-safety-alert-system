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
