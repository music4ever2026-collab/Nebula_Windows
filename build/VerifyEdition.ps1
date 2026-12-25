param(
    [Parameter(Mandatory=$true)][ValidateSet("Public","Personal")][string]$Edition,
    [Parameter(Mandatory=$true)][string]$Directory
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Directory).Path
$publicDll = Join-Path $root 'Nebula.Windows.dll'
$personalDll = Join-Path $root 'Nebula.Windows.Personal.dll'
$markers = @('PersonalEditionMarker','PersonalAccessStore','PersonalFileStore','PersonalSession','PersonalEntryGesture','PersonalText','InitializePersonalEdition','BuildPersonalActions','PersonalPreviewPolicy','BuildPersonalPreviewLayout','PersonalBackupArchive','CreatePersonalBackupAsync','RestorePersonalBackupAsync','PersonalSkinCatalog','PersonalDjaneSkin','PersonalPlaylistStore','BuildPersonalPlaylistActions','PlayPersonalStream','PersonalAudioGate','AddPersonalViewerControls','SetPersonalExpanded','PersonalWebPolicy','PersonalWebWorkspace','BuildPersonalWebPane','OpenPersonalWebsiteAsync','PersonalCbDirectory','BuildPersonalCbActions','PlayPersonalCbAsync')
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
