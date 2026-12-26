param(
    [Parameter(Mandatory=$true)][ValidateSet("Public","Personal")][string]$Edition,
    [Parameter(Mandatory=$true)][ValidateSet("win-x86","win-x64","win-arm64")][string]$Rid,
    [Parameter(Mandatory=$true)][string]$Directory,
    [Parameter(Mandatory=$true)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
if ($Edition -eq 'Personal' -and $Rid -ne 'win-x64') { throw 'Personal must be x64.' }
$root = (Resolve-Path -LiteralPath $Directory).Path
& "$PSScriptRoot/VerifyRuntime.ps1" -Edition $Edition -Rid $Rid -Directory $root
& "$PSScriptRoot/VerifyEdition.ps1" -Edition $Edition -Directory $root
$output = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'Setup output must be a new directory.' }
New-Item -ItemType Directory -Path $output | Out-Null
if ($output.StartsWith($root + '\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Setup output must not be within payload.' }
$work = Join-Path $env:RUNNER_TEMP ("rocky-setup-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null

# Pin the official Inno Setup compiler release (non-commercial project).
# This download happens only on the build runner, never on a user's PC.
$compilerInstaller = Join-Path $work 'innosetup-6.7.4.exe'
$url = 'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe'
$sha256 = 'a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c'
for ($attempt=1; $attempt -le 3; $attempt++) {
    try {
        Invoke-WebRequest -Uri $url -OutFile $compilerInstaller -TimeoutSec 120
        if ((Get-FileHash -LiteralPath $compilerInstaller -Algorithm SHA256).Hash -ne $sha256) { throw 'Compiler SHA256 mismatch.' }
        break
    } catch {
        if ($attempt -eq 3) { throw }
        Start-Sleep -Seconds (2 * $attempt)
    }
}
$sig=Get-AuthenticodeSignature -FilePath $compilerInstaller
if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'Pyrsys B\.V\.') {
    throw 'Official installer compiler signature is not valid.'
}
$compilerRoot = Join-Path $work 'compiler'
$proc=Start-Process -FilePath $compilerInstaller -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="' + $compilerRoot + '"')) -PassThru -Wait
if ($proc.ExitCode -ne 0) { throw "Inno Setup compiler installation failed: $($proc.ExitCode)" }
$iscc = Join-Path $compilerRoot 'ISCC.exe'
if (!(Test-Path -LiteralPath $iscc -PathType Leaf)) { throw 'Missing pinned ISCC.exe.' }
Write-Host "Verified Inno Setup compiler 6.7.4 SHA256 $sha256"

$arch = $Rid.Substring(4).ToUpperInvariant()
$product = if ($Edition -eq 'Personal') { 'Rocky Media Center Personal' } else { 'Rocky Media Center' }
$exe = if ($Edition -eq 'Personal') { 'Nebula.Windows.Personal.exe' } else { 'Nebula.Windows.exe' }
$filename = if ($Edition -eq 'Personal') { 'Rocky-Media-Center-Personal-Setup-x64' } else { "Rocky-Media-Center-Setup-$($Rid.Substring(4))" }
$allowed = @{ 'win-x86'='x86compatible'; 'win-x64'='x64compatible'; 'win-arm64'='arm64' }[$Rid]

# Original exact app artwork remains untouched. Compose a matching static
# navy/blue wizard sidebar using the same logo, not an external image.
Add-Type -AssemblyName System.Drawing
$logo = [Drawing.Image]::FromFile((Join-Path $root 'Assets/Brand/NEBULA.png'))
$navy = [Drawing.Color]::FromArgb(8,18,31)
$blue = [Drawing.Color]::FromArgb(0,168,255)
$white = [Drawing.Color]::FromArgb(237,246,255)
$muted = [Drawing.Color]::FromArgb(143,177,200)
$side = Join-Path $work 'wizard.png'
$small = Join-Path $work 'wizard-small.png'
function Draw-FittedLogo([Drawing.Graphics]$graphics,[int]$x,[int]$y,[int]$extent) {
    $scale = [Math]::Min($extent / [double]$logo.Width, $extent / [double]$logo.Height)
    $width = [int]($logo.Width * $scale)
    $height = [int]($logo.Height * $scale)
    $area = [Drawing.Rectangle]::new($x + [int](($extent-$width)/2),$y + [int](($extent-$height)/2),$width,$height)
    $graphics.DrawImage($logo,$area)
}
function Draw-Text([Drawing.Graphics]$graphics,[string]$text,[int]$size,[Drawing.Color]$color,[int]$x,[int]$y,[bool]$bold) {
    $style = if ($bold) { [Drawing.FontStyle]::Bold } else { [Drawing.FontStyle]::Regular }
    $font = [Drawing.Font]::new('Segoe UI',$size,$style,[Drawing.GraphicsUnit]::Pixel)
    $brush = [Drawing.SolidBrush]::new($color)
    try { $graphics.DrawString($text,$font,$brush,[single]$x,[single]$y) }
    finally { $brush.Dispose(); $font.Dispose() }
}
$bitmap = [Drawing.Bitmap]::new(328,628)
$g = [Drawing.Graphics]::FromImage($bitmap)
try {
    $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $gradient=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0,0,328,628),$navy,[Drawing.Color]::FromArgb(15,35,57),[Drawing.Drawing2D.LinearGradientMode]::Vertical)
    try { $g.FillRectangle($gradient,0,0,328,628) } finally { $gradient.Dispose() }
    $pen=[Drawing.Pen]::new($blue,3)
    try {
        $g.DrawLine($pen,28,34,300,34)
        $g.DrawEllipse($pen,45,94,238,238)
        $g.DrawLine($pen,28,548,300,548)
    } finally { $pen.Dispose() }
    Draw-FittedLogo $g 55 104 218
    Draw-Text $g 'ROCKY' 40 $white 32 360 $true
    Draw-Text $g 'MEDIA CENTER' 28 $blue 32 408 $true
    Draw-Text $g ($Edition.ToUpperInvariant() + '  /  ' + $arch) 20 $muted 32 470 $false
    Draw-Text $g 'OFFLINE SETUP  ·  1.2' 18 $white 32 567 $false
    $bitmap.Save($side,[Drawing.Imaging.ImageFormat]::Png)
} finally { $g.Dispose(); $bitmap.Dispose() }
$bitmap = [Drawing.Bitmap]::new(144,144)
$g = [Drawing.Graphics]::FromImage($bitmap)
try {
    $g.Clear($navy)
    $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    Draw-FittedLogo $g 8 8 128
    $bitmap.Save($small,[Drawing.Imaging.ImageFormat]::Png)
} finally { $g.Dispose(); $bitmap.Dispose(); $logo.Dispose() }

$linkName = "$product ($arch)"
$definitions=@{
    Edition=$Edition; Rid=$Rid; ProductName=$product; LinkName=$linkName; ExeName=$exe
    PayloadDir=$root; OutputDir=$output; OutputName=$filename; AllowedArchitecture=$allowed
    WizardImage=$side; WizardSmallImage=$small
}
$prefix=($definitions.GetEnumerator() | Sort-Object Name | ForEach-Object {
    if ($_.Value -match '["\r\n]') { throw 'Invalid installer definition' }
    '#define ' + $_.Name + ' "' + $_.Value + '"'
}) -join [Environment]::NewLine
$generated=Join-Path $work 'RockySetup.iss'
($prefix + [Environment]::NewLine + (Get-Content -Raw -LiteralPath "$PSScriptRoot/RockySetup.iss")) |
    Set-Content -LiteralPath $generated -Encoding utf8BOM
& $iscc $generated
if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed: $LASTEXITCODE" }
$file=Join-Path $output "$filename.exe"
if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw 'Installer is missing.' }
$info=Get-Item -LiteralPath $file
$version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($file)
$actualProduct = ([string]$version.ProductName).TrimEnd([char]0).Trim()
Write-Host "Compiled Setup metadata: ProductName='$actualProduct'; FileVersion='$($version.FileVersion)'; size=$($info.Length)"
if ($info.Length -lt 20000000) { throw "Installer payload unexpectedly small: $($info.Length)" }
if ($actualProduct -ne $product) { throw "Installer product metadata mismatch: '$actualProduct', expected '$product'" }
$hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $filename.exe" | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding ascii
Write-Host "Verified offline Setup: $Edition $Rid; $filename.exe; $($info.Length) bytes; SHA256 $hash"
