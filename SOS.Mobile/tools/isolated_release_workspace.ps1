function Invoke-IsolatedRelease {
    param([string]$MobileRoot, [hashtable]$BuildArguments)

    $sourceRoot = [IO.Path]::GetFullPath($MobileRoot)
    $app = $BuildArguments.App
    if ($app -notin @('user', 'staff') -or $BuildArguments.Isolated) {
        throw 'Invalid isolated build arguments.'
    }
    $buildRoot = Join-Path $sourceRoot 'build'
    $workspace = [IO.Path]::GetFullPath((Join-Path $buildRoot "$app-release-workspace"))
    $buildPrefix = [IO.Path]::GetFullPath($buildRoot).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (!$workspace.StartsWith($buildPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Isolated workspace must be inside the project build directory.'
    }
    foreach ($path in @($buildRoot, $workspace)) {
        if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Isolated build directory must not be a symbolic link or junction.'
        }
    }
    $sourceLock = Join-Path $sourceRoot 'pubspec.lock'
    $sourceLockHash = (Get-FileHash -LiteralPath $sourceLock -Algorithm SHA256).Hash
    New-Item -ItemType Directory -Path $workspace -Force | Out-Null
    Write-Output "Isolated build workspace: $workspace"

    try {
        foreach ($directory in @('lib', 'assets', 'android', 'tools', 'config')) {
            $destination = [IO.Path]::GetFullPath((Join-Path $workspace $directory))
            $workspacePrefix = $workspace.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
            if (!$destination.StartsWith($workspacePrefix, [StringComparison]::OrdinalIgnoreCase) -or
                ((Test-Path -LiteralPath $destination) -and ((Get-Item -LiteralPath $destination).Attributes -band [IO.FileAttributes]::ReparsePoint))) {
                throw 'Unsafe isolated source destination.'
            }
            # Mirror source deletions too; excluded Gradle/build caches remain reusable.
            & robocopy (Join-Path $sourceRoot $directory) $destination /MIR /XJ /XD build .gradle .cxx .idea /XF local.properties /NFL /NDL /NJH /NJS /NP | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Could not stage $directory for the isolated build." }
        }
        foreach ($file in @('pubspec.yaml', 'pubspec.lock', 'analysis_options.yaml', '.metadata', '.gitignore', 'AGENTS.md')) {
            $source = Join-Path $sourceRoot $file
            if (Test-Path -LiteralPath $source -PathType Leaf) {
                Copy-Item -LiteralPath $source -Destination (Join-Path $workspace $file) -Force
            }
        }
        Push-Location $workspace
        try {
            & $BuildArguments.FlutterPath pub get
            if ($LASTEXITCODE -ne 0) { throw 'Could not resolve dependencies in the isolated workspace.' }
            # The nested builder must not apply Staff's default isolation again.
            $childArguments = @{} + $BuildArguments
            $childArguments.Isolated = $false
            & (Join-Path $workspace 'tools/build_release_apk.ps1') @childArguments
        } finally { Pop-Location }

        $artifact = if ($app -eq 'staff') { 'community-sos-staff' } else { 'community-sos' }
        $fileName = "$artifact-$($BuildArguments.Connection.ToLowerInvariant())-build$($BuildArguments.BuildNumber).apk"
        $stagedDistribution = Join-Path $workspace 'build/distribution'
        $stagedApk = Join-Path $stagedDistribution $fileName
        $metadata = Get-Content -LiteralPath ($stagedApk + '.json') -Raw | ConvertFrom-Json
        $apkHash = (Get-FileHash -LiteralPath $stagedApk -Algorithm SHA256).Hash
        if ($metadata.apkSha256 -ne $apkHash) { throw 'Isolated APK does not match its verified build metadata.' }
        $distribution = Join-Path $buildRoot 'distribution'
        New-Item -ItemType Directory -Path $distribution -Force | Out-Null
        foreach ($suffix in @('', '.json', '.txt')) {
            $source = Join-Path $stagedDistribution ($fileName + $suffix)
            if (Test-Path -LiteralPath $source -PathType Leaf) {
                Copy-Item -LiteralPath $source -Destination (Join-Path $distribution ($fileName + $suffix)) -Force
            }
        }
        $output = Join-Path $distribution $fileName
        if ((Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash -ne $apkHash) { throw 'Copied APK hash mismatch.' }
        Write-Output "Verified release APK: $output"
        Write-Output 'Original pubspec.lock preserved; dependency changes apply only to the isolated workspace.'
    } finally {
        if ((Get-FileHash -LiteralPath $sourceLock -Algorithm SHA256).Hash -ne $sourceLockHash) {
            throw 'The original pubspec.lock changed during the isolated build.'
        }
    }
}
