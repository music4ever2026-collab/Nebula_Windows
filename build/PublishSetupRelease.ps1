param([Parameter(Mandatory=$true)][string]$InputDirectory)
$ErrorActionPreference='Stop'
# No personal access token or secrets in installation bundles. The scoped
# release job token is used only here after all four build jobs pass.
# Use the stable repository ID so a name change does not break release uploads.
if($env:GITHUB_REPOSITORY_ID -ne '1488893819' -or
   $env:GITHUB_REPOSITORY_OWNER -ne 'music4ever2026-collab' -or
   $env:GITHUB_EVENT_NAME -ne 'push' -or $env:GITHUB_REF -ne 'refs/heads/development' -or
   $env:GITHUB_SHA -notmatch '^[a-f0-9]{40}$' -or
   $env:GITHUB_RUN_NUMBER -notmatch '^\d+$' -or $env:GITHUB_RUN_ATTEMPT -notmatch '^\d+$') {
    throw 'Only an automatic development-branch build may publish a test release.'
}
$root=(Resolve-Path -LiteralPath $InputDirectory).Path
$expected=[ordered]@{
    'rocky-media-center-setup-win-x86'='Rocky-Media-Center-Setup-x86.exe'
    'rocky-media-center-setup-win-x64'='Rocky-Media-Center-Setup-x64.exe'
    'rocky-media-center-setup-win-arm64'='Rocky-Media-Center-Setup-arm64.exe'
    'rocky-media-center-personal-setup-win-x64'='Rocky-Media-Center-Personal-Setup-x64.exe'
}
$dirs=@(Get-ChildItem -LiteralPath $root -Directory)
if($dirs.Count -ne $expected.Count -or @($dirs | Where-Object { !$expected.Contains($_.Name) }).Count -ne 0) {
    throw 'Unexpected installer artifact directories.'
}
$out=Join-Path $env:RUNNER_TEMP ("rocky-release-"+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
$files=@()
$checks=@()
$hashes=@{}
$sizes=@{}
foreach($entry in $expected.GetEnumerator()) {
    $directory=Join-Path $root $entry.Key
    $filename=$entry.Value
    $file=Join-Path $directory $filename
    $checksum=Join-Path $directory 'SHA256SUMS.txt'
    if(!(Test-Path -LiteralPath $file -PathType Leaf) -or !(Test-Path -LiteralPath $checksum -PathType Leaf)) {
        throw "Missing verified installer artifact: $filename"
    }
    $artifactFiles=@(Get-ChildItem -LiteralPath $directory -Recurse -File)
    if($artifactFiles.Count -ne 2) { throw "Unexpected files in setup artifact: $($entry.Key)" }
    $hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    if((Get-Content -Raw -LiteralPath $checksum).Trim() -ne "$hash  $filename") {
        throw "Installer checksum mismatch: $filename"
    }
    $info=Get-Item -LiteralPath $file
    if($info.Length -lt 20000000) { throw "Installer payload unexpectedly small: $filename" }
    $product=if($entry.Key -like '*personal*'){'Rocky Media Center Personal'}else{'Rocky Media Center'}
    $metadata=[Diagnostics.FileVersionInfo]::GetVersionInfo($file)
    if(([string]$metadata.ProductName).TrimEnd([char]0).Trim() -ne $product) {
        throw "Wrong installer product: $filename"
    }
    $target=Join-Path $out $filename
    Copy-Item -LiteralPath $file -Destination $target
    if((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash){throw "Staging checksum mismatch: $filename"}
    $files+=$target
    $checks+="$hash  $filename"
    $hashes[$filename]=$hash
    $sizes[$filename]=$info.Length
    Write-Host "Verified release payload: $filename; $($info.Length) bytes; SHA256 $hash"
}
$sums=Join-Path $out 'SHA256SUMS.txt'
$checks | Set-Content -LiteralPath $sums -Encoding ascii
$files+=$sums
$hashes['SHA256SUMS.txt']=(Get-FileHash -LiteralPath $sums -Algorithm SHA256).Hash.ToLowerInvariant()
$sizes['SHA256SUMS.txt']=(Get-Item -LiteralPath $sums).Length
$tag="rocky-windows-build-$($env:GITHUB_RUN_NUMBER)-$($env:GITHUB_RUN_ATTEMPT)"
$title="Rocky Media Center Windows - Build #$($env:GITHUB_RUN_NUMBER)"
$notes=Join-Path $out 'notes.md'
@"
Entwicklungs-Testversion von Rocky Media Center Windows. Alle vier Setups enthalten die .NET- und Windows-App-SDK-Laufzeiten und installieren offline. Die Geräteabnahme ist separat; dieses Release ist kein als stabil freigegebenes Main-Release.

- x64: normale 64-Bit-Windows-Rechner
- x86: 32-Bit-Windows
- ARM64: Windows auf ARM
- Personal x64: getrennte Personal-Ausgabe

Passende EXE direkt herunterladen; kein ZIP nötig. Dieselbe Edition/Architektur kann über die bisherige Installation installiert werden. Die App vorher schließen. AppData bleibt erhalten. Die Installer sind nicht code-signiert; SHA256SUMS.txt enthält die Prüfsummen. Defender nicht abschalten.

Development prerelease: choose the matching installer EXE. App-local runtimes are included; device acceptance is separate.

Development commit: $($env:GITHUB_SHA)
"@ | Set-Content -LiteralPath $notes -Encoding utf8
# Unique tag for the run and attempt, always points at the tested SHA.
# No previous release or Main is replaced. gh stages assets before publishing.
& gh release create $tag @files --repo $env:GITHUB_REPOSITORY --target $env:GITHUB_SHA --prerelease --latest=false --title $title --notes-file $notes
if($LASTEXITCODE -ne 0){throw 'Could not publish development prerelease.'}
$releaseJson=& gh api "repos/$($env:GITHUB_REPOSITORY)/releases/tags/$tag"
if($LASTEXITCODE -ne 0){throw 'Could not verify published release.'}
$release=$releaseJson | ConvertFrom-Json
if($release.draft -or !$release.prerelease -or $release.tag_name -ne $tag -or @($release.assets).Count -ne 5) {
    throw 'Unexpected release state or number of assets.'
}
foreach($asset in $release.assets){
    if(!$hashes.ContainsKey($asset.name) -or $asset.state -ne 'uploaded' -or $asset.size -ne $sizes[$asset.name] -or
        $asset.digest -ne ('sha256:'+$hashes[$asset.name])) {throw "Published asset verification failed: $($asset.name)"}
    Write-Host "Verified direct release asset: $($asset.name); $($asset.digest)"
}
$tagJson=& gh api "repos/$($env:GITHUB_REPOSITORY)/git/ref/tags/$tag"
if($LASTEXITCODE -ne 0){throw 'Could not verify release tag.'}
$ref=$tagJson | ConvertFrom-Json
if($ref.object.type -ne 'commit' -or $ref.object.sha -ne $env:GITHUB_SHA){throw 'Release tag does not point to tested revision.'}
Write-Host "Verified development prerelease $tag at $($env:GITHUB_SHA)"
