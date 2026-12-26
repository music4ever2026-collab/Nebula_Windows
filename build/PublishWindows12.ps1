$ErrorActionPreference='Stop'
# One explicitly approved official release. Reuse tested, byte-identical
# standard installers from build #158; do not rebuild or publish Personal.
$sourceSha='0cfb289f9ca2b1d5b5e29dce835af44d3398db69'
$sourceTag='rocky-windows-build-158-1'
$tag='v1.2.0'
if($env:GITHUB_REPOSITORY_ID -ne '1488893819' -or
   $env:GITHUB_REPOSITORY_OWNER -ne 'music4ever2026-collab' -or
   $env:GITHUB_REF -ne 'refs/heads/main' -or $env:GITHUB_EVENT_NAME -ne 'push' -or
   $env:GITHUB_SHA -notmatch '^[a-f0-9]{40}$') { throw 'Only the approved Windows main push may promote 1.2.' }
$repo=$env:GITHUB_REPOSITORY
$headJson=& gh api "repos/$repo/git/ref/heads/main"
if($LASTEXITCODE -ne 0){throw 'Could not verify the current main ref.'}
if(($headJson | ConvertFrom-Json).object.sha -ne $env:GITHUB_SHA){throw 'Main moved before release.'}
& git merge-base --is-ancestor $sourceSha $env:GITHUB_SHA
if($LASTEXITCODE -ne 0){throw 'The approved main must descend from the verified build.'}
$allowed=@('README.md','docs/README_DEVELOPMENT_HISTORY_2026-12-26.md','docs/RMC_WINDOWS_1.2_RELEASE.md',
   '.github/workflows/windows-release-1.2.yml','build/PublishWindows12.ps1')
$changed=@(& git diff --name-only $sourceSha $env:GITHUB_SHA)
if($LASTEXITCODE -ne 0 -or @($changed | Where-Object {$_ -notin $allowed}).Count -ne 0){
    throw 'Application or build source differs from verified #158.'
}
Write-Host "Verified main source matches tested $sourceSha (documentation/publication only)."

# Do not replace an existing release or tag.
$remoteTags=@(& git ls-remote --tags origin "refs/tags/$tag")
if($LASTEXITCODE -ne 0 -or $remoteTags.Count -ne 0){throw 'Official release tag already exists or could not be checked.'}
$existingJson=& gh api "repos/$repo/releases?per_page=100"
if($LASTEXITCODE -ne 0){throw 'Could not check existing releases.'}
if(@(($existingJson | ConvertFrom-Json) | Where-Object {$_.tag_name -eq $tag}).Count -ne 0){throw 'Release already exists.'}

$sourceTagJson=& gh api "repos/$repo/git/ref/tags/$sourceTag"
if($LASTEXITCODE -ne 0){throw 'Could not verify source tag.'}
$sourceRef=$sourceTagJson | ConvertFrom-Json
if($sourceRef.object.type -ne 'commit' -or $sourceRef.object.sha -ne $sourceSha){throw 'Source release tag moved.'}
$sourceJson=& gh api "repos/$repo/releases/tags/$sourceTag"
if($LASTEXITCODE -ne 0){throw 'Could not verify source release.'}
$sourceRelease=$sourceJson | ConvertFrom-Json
if(!$sourceRelease.prerelease -or $sourceRelease.draft -or $sourceRelease.tag_name -ne $sourceTag){throw 'Unexpected source release.'}

$expected=[ordered]@{
  'Rocky-Media-Center-Setup-x86.exe'=@{size=71463643;hash='ff50f2fd3b1f27d9d31b5fae984a7c7b486b914234f3f8de32ab60f912237778'}
  'Rocky-Media-Center-Setup-x64.exe'=@{size=75971333;hash='605efe4954e54a84085648ec56a45a5af4820085675eeaee9b6220a292ed371c'}
  'Rocky-Media-Center-Setup-arm64.exe'=@{size=72683583;hash='79b46fe51f7ddc5116e4a55baec048c305f614ef34c5e1fefe0d4afee602884f'}
}
$out=Join-Path $env:RUNNER_TEMP ("rmc-1.2-"+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
$files=@();$checks=@();$hashes=@{};$sizes=@{}
foreach($pair in $expected.GetEnumerator()){
    $name=$pair.Key;$data=$pair.Value
    $assets=@($sourceRelease.assets | Where-Object {$_.name -eq $name})
    if($assets.Count -ne 1 -or $assets[0].state -ne 'uploaded' -or $assets[0].size -ne $data.size -or
        $assets[0].digest -ne ('sha256:'+$data.hash)){throw "Source metadata mismatch: $name"}
    & gh release download $sourceTag --repo $repo --pattern $name --dir $out
    if($LASTEXITCODE -ne 0){throw "Could not download verified standard installer: $name"}
    $file=Join-Path $out $name
    if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing installer: $name"}
    $info=Get-Item -LiteralPath $file
    $hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    $meta=[Diagnostics.FileVersionInfo]::GetVersionInfo($file)
    if($info.Length -ne $data.size -or $hash -ne $data.hash -or
        ([string]$meta.ProductName).TrimEnd([char]0).Trim() -ne 'Rocky Media Center'){
        throw "Downloaded standard installer mismatch: $name"
    }
    $files+=$file;$checks+="$hash  $name";$hashes[$name]=$hash;$sizes[$name]=$info.Length
    Write-Host "Verified original standard payload: $name; $($info.Length) bytes; SHA256 $hash"
}
if(@(Get-ChildItem -LiteralPath $out -File).Count -ne 3){throw 'Unexpected payload file.'}
$sums=Join-Path $out 'SHA256SUMS.txt'
$checks | Set-Content -LiteralPath $sums -Encoding ascii
$files+=$sums
$hashes['SHA256SUMS.txt']=(Get-FileHash -LiteralPath $sums -Algorithm SHA256).Hash.ToLowerInvariant()
$sizes['SHA256SUMS.txt']=(Get-Item -LiteralPath $sums).Length
if($files.Count -ne 4 -or @($files | Where-Object {$_ -match 'Personal'}).Count -ne 0){throw 'Unexpected edition in official release.'}

function Assert-ReleaseAssets($release,[bool]$draft){
    if($null -eq $release -or $release.tag_name -ne $tag -or [bool]$release.draft -ne $draft -or $release.prerelease -or
        @($release.assets).Count -ne 4){throw 'Unexpected 1.2 release state or number of files.'}
    foreach($asset in $release.assets){
        if(!$hashes.ContainsKey($asset.name) -or $asset.state -ne 'uploaded' -or $asset.size -ne $sizes[$asset.name] -or
           $asset.digest -ne ('sha256:'+$hashes[$asset.name])){throw "1.2 asset metadata mismatch: $($asset.name)"}
        Write-Host "Verified official release asset: $($asset.name); $($asset.digest)"
    }
}

# Check the uploaded draft before exposing it as the latest stable release.
& gh release create $tag @files --repo $repo --target $env:GITHUB_SHA --title 'Rocky Media Center Windows 1.2' --draft --latest=false --notes-file 'docs/RMC_WINDOWS_1.2_RELEASE.md'
if($LASTEXITCODE -ne 0){throw 'Could not stage 1.2 release.'}
$draftJson=& gh api "repos/$repo/releases?per_page=100"
if($LASTEXITCODE -ne 0){throw 'Could not verify staged release.'}
$drafts=@(($draftJson | ConvertFrom-Json) | Where-Object {$_.tag_name -eq $tag})
if($drafts.Count -ne 1 -or $drafts[0].target_commitish -ne $env:GITHUB_SHA){throw 'Draft release target mismatch.'}
Assert-ReleaseAssets $drafts[0] $true

# Recheck current main and publish only the verified draft.
$currentJson=& gh api "repos/$repo/git/ref/heads/main"
if($LASTEXITCODE -ne 0 -or ($currentJson | ConvertFrom-Json).object.sha -ne $env:GITHUB_SHA){throw 'Main moved while staging.'}
& gh release edit $tag --repo $repo --draft=false --latest
if($LASTEXITCODE -ne 0){throw 'Could not publish verified draft.'}

$publishedJson=& gh api "repos/$repo/releases/tags/$tag"
if($LASTEXITCODE -ne 0){throw 'Could not verify public release.'}
$published=$publishedJson | ConvertFrom-Json
Assert-ReleaseAssets $published $false
$tagJson=& gh api "repos/$repo/git/ref/tags/$tag"
if($LASTEXITCODE -ne 0){throw 'Could not verify public tag.'}
$ref=$tagJson | ConvertFrom-Json
if($ref.object.type -ne 'commit' -or $ref.object.sha -ne $env:GITHUB_SHA){throw 'Official tag is not the approved main commit.'}
$latestJson=& gh api "repos/$repo/releases/latest"
if($LASTEXITCODE -ne 0 -or ($latestJson | ConvertFrom-Json).tag_name -ne $tag){throw 'Official 1.2 release is not Latest.'}
Write-Host "Verified official public 1.2 release $tag at $($env:GITHUB_SHA). Three standard installers, no Personal."
