param(
    [Parameter(Mandatory = $true)][string]$ApkPath,
    [string]$DeviceId,
    [string]$AdbPath,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$resolvedApk = (Resolve-Path -LiteralPath $ApkPath).Path
$metadataPath = $resolvedApk + '.json'
if (!(Test-Path -LiteralPath $metadataPath)) {
    throw 'Build the WAN release with tools/build_wan_release_apk.ps1 first. Its APK metadata (.apk.json) is required.'
}
$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
if ($metadata.connection -ne 'WAN' -or
    $metadata.applicationId -ne 'com.example.community_emergency_sos' -or
    $metadata.signingCertificateSha1 -ne '4D:F6:4D:F7:C9:EE:6A:75:4C:0C:6D:D2:F6:9B:E1:B7:2F:CB:37:F2') {
    throw 'Expected a WAN release built with the registered application ID and release certificate.'
}
if ((Get-FileHash -LiteralPath $resolvedApk -Algorithm SHA256).Hash -ne $metadata.apkSha256) {
    throw 'APK hash does not match the verified build metadata. Rebuild or copy the matching APK and .apk.json together.'
}
Write-Output "Verified build metadata matches APK | Build: $($metadata.buildNumber) | Connection: WAN"
$installArguments = @{ ApkPath = $resolvedApk; Connection = 'WAN'; DryRun = $DryRun }
if ($DeviceId) { $installArguments.DeviceId = $DeviceId }
if ($AdbPath) { $installArguments.AdbPath = $AdbPath }
# Reuse device selection and install -r. Never fall back to uninstall on a signature mismatch.
& (Join-Path $PSScriptRoot 'connect_release_usb.ps1') @installArguments
