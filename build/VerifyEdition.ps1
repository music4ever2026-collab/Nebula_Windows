param(
    [Parameter(Mandatory=$true)][ValidateSet("Public","Personal")][string]$Edition,
    [Parameter(Mandatory=$true)][string]$Directory
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Directory).Path
$publicDll = Join-Path $root 'Nebula.Windows.dll'
$personalDll = Join-Path $root 'Nebula.Windows.Personal.dll'
$markers = @('PersonalEditionMarker','PersonalAccessStore','PersonalFileStore','PersonalSession','PersonalEntryGesture','PersonalText','InitializePersonalEdition','BuildPersonalActions','PersonalPreviewPolicy','BuildPersonalPreviewLayout','PersonalBackupArchive','CreatePersonalBackupAsync','RestorePersonalBackupAsync','PersonalPlaylistStore','BuildPersonalPlaylistActions','PlayPersonalStream','PersonalAudioGate','AddPersonalViewerControls','SetPersonalExpanded','PersonalWebPolicy','PersonalWebWorkspace','BuildPersonalWebPane','OpenPersonalWebsiteAsync','PersonalCbDirectory','BuildPersonalCbActions','PlayPersonalCbAsync')
# Andre 25.12 21:40: remove DJane from every Windows edition.
$assembly = if($Edition -eq 'Public') { $publicDll } else { $personalDll }
if(!(Test-Path -LiteralPath $assembly -PathType Leaf)) { throw 'Missing edition assembly' }
$legacyExe = [IO.Path]::ChangeExtension($assembly, '.exe')
if(!(Test-Path -LiteralPath $legacyExe -PathType Leaf)) { throw 'Missing compatible executable filename' }
$expectedProduct = if($Edition -eq 'Public') { 'Rocky Media Center' } else { 'Rocky Media Center Personal' }
$versionInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($assembly)
if($versionInfo.ProductName -ne $expectedProduct -or $versionInfo.FileVersion -ne '1.2.0.0') {
    throw "Unexpected product metadata: $($versionInfo.ProductName) $($versionInfo.FileVersion)"
}
Write-Host "Verified product: $($versionInfo.ProductName) $($versionInfo.FileVersion); existing executable/assembly names retained"
$raw = [IO.File]::ReadAllBytes($assembly)
$ascii = [Text.Encoding]::ASCII.GetString($raw)
$unicode = [Text.Encoding]::Unicode.GetString($raw)
foreach($forbidden in @('PersonalDjaneSkin','PersonalSkinCatalog','NEBULA DJANE','nebula_djane.png')) {
    if($ascii.Contains($forbidden,[StringComparison]::OrdinalIgnoreCase) -or $unicode.Contains($forbidden,[StringComparison]::OrdinalIgnoreCase)) {
        throw 'Removed DJane code present in Windows assembly'
    }
}
$removed = @(Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object { $_.Name -match 'djane' })
if($removed.Count -ne 0) { throw 'Removed DJane artwork present in Windows output' }
Write-Host "Verified Windows edition: no DJane code or artwork"
if($Edition -eq 'Public') {
    if(!(Test-Path -LiteralPath $publicDll -PathType Leaf)) { throw 'Missing public assembly' }
    if(Test-Path -LiteralPath $personalDll) { throw 'Personal assembly in public output' }
    $data = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($publicDll))
    foreach($marker in $markers) {
        if($data.Contains($marker,[StringComparison]::Ordinal)) { throw "Personal type present in public assembly: $marker" }
    }
    $leaks = @(Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object {
        $relative=[IO.Path]::GetRelativePath($root,$_.FullName)
        $relative -match '(^|[\\/])Personal([\\/]|$)|DJane|Nebula\.Windows\.Personal'
    })
    if($leaks.Count -ne 0) { throw 'Personal resource present in public build output' }
    Write-Host "Verified public edition: no Personal core markers or Personal-only files"
} else {
    if(!(Test-Path -LiteralPath $personalDll -PathType Leaf)) { throw 'Missing Personal x64 assembly' }
    $data = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($personalDll))
    foreach($marker in $markers) {
        if(!$data.Contains($marker,[StringComparison]::Ordinal)) { throw "Personal type missing from separate assembly: $marker" }
    }
    Write-Host "Verified Personal x64 edition: separate assembly and all Personal core markers"
}
