param(
  [Parameter(Mandatory=$true)][ValidateSet('Prepare','Verify')][string]$Mode,
  [Parameter(Mandatory=$true)][string]$Directory
)
$ErrorActionPreference = 'Stop'
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'public-radio-assets.json') -Raw | ConvertFrom-Json
$ref = $manifest.Ref
if ($ref -notmatch '^[a-f0-9]{40}$') { throw 'Android asset ref must be pinned.' }
$assets = @($manifest.Files)
$expectedNames = @($assets | ForEach-Object { $_.Name })
if ($assets.Count -lt 1 -or $assets.Count -gt 6 -or ($expectedNames | Select-Object -Unique).Count -ne $assets.Count) {
  throw 'Invalid public asset allowlist.'
}
if ($Mode -eq 'Prepare') { New-Item -ItemType Directory -Force -Path $Directory | Out-Null }
if (!(Test-Path -LiteralPath $Directory -PathType Container)) { throw "Missing public assets: $Directory" }

function Test-Asset($file, $asset) {
  if (!(Test-Path -LiteralPath $file -PathType Leaf)) { return $false }
  if ((Get-Item -LiteralPath $file).Length -ne $asset.Bytes) { return $false }
  $actual = (& git hash-object -- $file).Trim()
  return ($LASTEXITCODE -eq 0 -and $actual -eq $asset.Sha)
}
foreach ($asset in $assets) {
  if ($asset.Name -notmatch '^[A-Za-z0-9_][A-Za-z0-9_.-]*\.(png|mp4)$' -or
      $asset.Source -notmatch '^app/src/main/(res/drawable-nodpi|assets/skins)/[A-Za-z0-9_.-]+$' -or
      $asset.Source.Contains('..') -or $asset.Sha -notmatch '^[a-f0-9]{40}$' -or
      $asset.Bytes -le 0 -or $asset.Bytes -gt 30000000) { throw 'Invalid public asset record.' }
  $file = Join-Path $Directory $asset.Name
  if ($Mode -eq 'Prepare' -and !(Test-Asset $file $asset)) {
    if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
    # CDN can fail even after retries. Alternate the raw pinned path with
    # GitHub's documented raw Git-blob API for the same verified public object.
    $rawUrl = "https://raw.githubusercontent.com/music4ever2026-collab/Nebula2026/$ref/$($asset.Source)"
    $blobUrl = "https://api.github.com/repos/music4ever2026-collab/Nebula2026/git/blobs/$($asset.Sha)"
    for ($attempt=1; $attempt -le 4; $attempt++) {
      try {
        if ($attempt % 2 -eq 1) {
          Invoke-WebRequest -Uri $rawUrl -OutFile $file -TimeoutSec 60 -ErrorAction Stop
        } else {
          Invoke-WebRequest -Uri $blobUrl -Headers @{Accept='application/vnd.github.raw+json';'X-GitHub-Api-Version'='2022-11-28'} -OutFile $file -TimeoutSec 60 -ErrorAction Stop
        }
        if (!(Test-Asset $file $asset)) { throw "Downloaded bytes did not match $($asset.Name)." }
        break
      } catch {
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
        if ($attempt -eq 4) { throw }
        Write-Warning "Public asset attempt $attempt failed for $($asset.Name); alternate source/retry."
        Start-Sleep -Seconds (4 * $attempt + (Get-Random -Minimum 1 -Maximum 5))
      }
    }
  }
  if (!(Test-Asset $file $asset)) { throw "Public asset length/hash validation failed: $($asset.Name)" }
  Write-Host "Verified public artwork: $($asset.Name) / $($asset.Sha)"
}
foreach ($entry in @(Get-ChildItem -LiteralPath $Directory -Force)) {
  if ($entry.PSIsContainer -or $expectedNames -cnotcontains $entry.Name) { throw "Unexpected public asset: $($entry.Name)" }
}
