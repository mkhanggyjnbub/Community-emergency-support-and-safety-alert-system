# Deterministic resize/format conversion of the supplied artwork; no redrawing.
# Run using Windows PowerShell 5.1 (System.Drawing).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$mobile = Split-Path -Parent $PSScriptRoot
$web = Join-Path (Split-Path -Parent $mobile) 'SOS.Web'
$source = [Drawing.Image]::FromFile((Join-Path $mobile 'assets/images/SOS_Community.png'))
function Export-Logo([string]$Path, [int]$Size, [bool]$Opaque = $false, [double]$Scale = 1, [bool]$Jpeg = $false) {
    $bitmap = New-Object Drawing.Bitmap($Size, $Size)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear($(if ($Opaque) { [Drawing.Color]::FromArgb(247,249,242) } else { [Drawing.Color]::Transparent }))
        $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $side = [int]($Size * $Scale)
        $ratio = [Math]::Min($side / $source.Width, $side / $source.Height)
        $width = [int]($source.Width * $ratio); $height = [int]($source.Height * $ratio)
        $graphics.DrawImage($source, [int](($Size-$width)/2), [int](($Size-$height)/2), $width, $height)
        [IO.Directory]::CreateDirectory((Split-Path -Parent $Path)) | Out-Null
        $bitmap.Save($Path, $(if ($Jpeg) { [Drawing.Imaging.ImageFormat]::Jpeg } else { [Drawing.Imaging.ImageFormat]::Png }))
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
}
try {
    Copy-Item -LiteralPath (Join-Path $mobile 'assets/images/SOS_Community.png') -Destination (Join-Path $web 'assets/images/SOS_Community.png')
    foreach ($root in @($mobile,$web)) { Export-Logo (Join-Path $root 'assets/images/SOS_Community.jpg') 1280 $true 1 $true }
    foreach ($density in @{ mdpi=48; hdpi=72; xhdpi=96; xxhdpi=144; xxxhdpi=192 }.GetEnumerator()) {
        Export-Logo (Join-Path $mobile "android/app/src/main/res/mipmap-$($density.Key)/ic_launcher.png") $density.Value
    }
    # Adaptive foreground safe zone: entire original artwork inside the central 66/108 region.
    Export-Logo (Join-Path $mobile 'android/app/src/main/res/drawable-nodpi/ic_launcher_foreground.png') 432 $false 0.60
    Export-Logo (Join-Path $mobile 'android/app/src/main/res/drawable-mdpi/brand_splash.png') 144
    Export-Logo (Join-Path $mobile 'android/app/src/main/res/drawable-xhdpi/brand_splash.png') 288
    Export-Logo (Join-Path $mobile 'android/app/src/main/res/drawable-xxxhdpi/brand_splash.png') 576
    $catalog = Join-Path $mobile 'ios/Runner/Assets.xcassets/AppIcon.appiconset'
    $icons = Get-Content -LiteralPath (Join-Path $catalog 'Contents.json') -Raw | ConvertFrom-Json
    foreach ($icon in $icons.images) {
        $size = [int]([double]($icon.size -split 'x')[0] * [double]($icon.scale -replace 'x',''))
        Export-Logo (Join-Path $catalog $icon.filename) $size $true
    }
    foreach ($scale in @(1,2,3)) {
        $name = if ($scale -eq 1) { 'LaunchImage.png' } else { "LaunchImage@${scale}x.png" }
        Export-Logo (Join-Path $mobile "ios/Runner/Assets.xcassets/LaunchImage.imageset/$name") (144*$scale)
    }
    Export-Logo (Join-Path $mobile 'web/favicon.png') 32
    foreach ($size in @(192,512)) {
        Export-Logo (Join-Path $mobile "web/icons/Icon-$size.png") $size
        Export-Logo (Join-Path $mobile "web/icons/Icon-maskable-$size.png") $size $true 0.65
    }
    # PNG-backed ICO directory entries preserve alpha and support Windows scaling.
    $sizes = @(16,24,32,48,64,128,256)
    $payloads = @()
    foreach ($size in $sizes) {
        $temp = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()+'.png')
        try { Export-Logo $temp $size; $payloads += ,([IO.File]::ReadAllBytes($temp)) }
        finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp } }
    }
    $file = [IO.File]::Create((Join-Path $mobile 'windows/runner/resources/app_icon.ico'))
    $writer = New-Object IO.BinaryWriter($file)
    try {
        $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
        $offset = 6 + 16*$sizes.Count
        for ($i=0;$i -lt $sizes.Count;$i++) {
            $dimension = if ($sizes[$i] -eq 256) { 0 } else { $sizes[$i] }
            $writer.Write([byte]$dimension); $writer.Write([byte]$dimension); $writer.Write([byte]0); $writer.Write([byte]0)
            $writer.Write([uint16]1); $writer.Write([uint16]32); $writer.Write([uint32]$payloads[$i].Length); $writer.Write([uint32]$offset)
            $offset += $payloads[$i].Length
        }
        foreach ($payload in $payloads) { $writer.Write([byte[]]$payload) }
    } finally { $writer.Dispose() }
} finally { $source.Dispose() }
Write-Output 'Generated brand icons from the supplied PNG.'
