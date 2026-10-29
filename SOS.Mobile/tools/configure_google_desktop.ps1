param(
    [Parameter(Mandatory = $true)]
    [string]$OAuthJsonPath
)

$ErrorActionPreference = 'Stop'
$mobileRoot = Split-Path -Parent $PSScriptRoot
$oauth = Get-Content -LiteralPath $OAuthJsonPath -Raw | ConvertFrom-Json
if (!$oauth.installed -or !$oauth.installed.client_id -or !$oauth.installed.client_secret) {
    throw 'Select the downloaded Desktop OAuth client JSON containing the installed client configuration.'
}
if ($oauth.installed.auth_uri -ne 'https://accounts.google.com/o/oauth2/auth' -and
    $oauth.installed.auth_uri -ne 'https://accounts.google.com/o/oauth2/v2/auth') {
    throw 'The downloaded JSON does not describe a Google OAuth client.'
}
$localPath = Join-Path $mobileRoot 'config/google_auth.local.json'
if (Test-Path -LiteralPath $localPath) {
    $config = Get-Content -LiteralPath $localPath -Raw | ConvertFrom-Json
} else {
    $config = Get-Content -LiteralPath (Join-Path $mobileRoot 'config/google_auth.example.json') -Raw | ConvertFrom-Json
}
$config | Add-Member -NotePropertyName 'GOOGLE_DESKTOP_CLIENT_ID' -NotePropertyValue $oauth.installed.client_id -Force
$config | Add-Member -NotePropertyName 'GOOGLE_DESKTOP_CLIENT_SECRET' -NotePropertyValue $oauth.installed.client_secret -Force
$config | ConvertTo-Json | Set-Content -LiteralPath $localPath -Encoding UTF8
Write-Output 'Desktop OAuth configuration imported into the Git-ignored local file. No credentials were printed.'
Write-Output 'Run: flutter run -d windows'
