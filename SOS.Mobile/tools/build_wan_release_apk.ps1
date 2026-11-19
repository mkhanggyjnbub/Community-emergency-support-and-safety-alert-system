param(
    [Parameter(Mandatory = $true)][string]$ApiBaseUrl,
    [Parameter(Mandatory = $true)][string]$SignalRHubUrl,
    [string]$GoogleServerClientId,
    [ValidateRange(1, 2147483647)][int]$BuildNumber = 2,
    [string]$ExpectedSigningSha1 = 'A9:3A:75:4A:9D:B5:D9:1D:B2:BA:54:B6:B0:DC:7B:82:26:C4:49:CB',
    [switch]$DryRun,
    [string]$FlutterPath = 'flutter'
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build_release_apk.ps1') -Connection WAN @PSBoundParameters
