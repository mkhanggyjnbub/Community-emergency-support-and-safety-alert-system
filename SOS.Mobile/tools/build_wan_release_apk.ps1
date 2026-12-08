param(
    [Parameter(Mandatory = $true)][string]$ApiBaseUrl,
    [Parameter(Mandatory = $true)][string]$SignalRHubUrl,
    [string]$GoogleServerClientId,
    [ValidateRange(1, 2147483647)][int]$BuildNumber = 2,
    [string]$ExpectedSigningSha1 = '4D:F6:4D:F7:C9:EE:6A:75:4C:0C:6D:D2:F6:9B:E1:B7:2F:CB:37:F2',
    [switch]$DryRun,
    [string]$FlutterPath = 'flutter'
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build_release_apk.ps1') -Connection WAN @PSBoundParameters
