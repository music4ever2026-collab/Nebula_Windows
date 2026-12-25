param(
  [Parameter(Mandatory=$true)][ValidateSet('Prepare','Verify')][string]$Mode,
  [Parameter(Mandatory=$true)][string]$Directory
)
$ErrorActionPreference = 'Stop'
# Explicitly authorized Android project artwork; no audio or new image generation.
$ref = '053c73e7f10483a556745a50142582bd53cf1fdf'
$sha = 'fd7571eac4123d1334f0e8300005b1d07673832d'
$bytes = 2120979
$name = 'nebula_djane.png'
if ($Mode -eq 'Prepare') { New-Item -ItemType Directory -Force -Path $Directory | Out-Null }
if (!(Test-Path -LiteralPath $Directory -PathType Container)) { throw 'Missing Personal artwork directory.' }
$file = Join-Path $Directory $name
function Test-PersonalArtwork {
  if (!(Test-Path -LiteralPath $file -PathType Leaf)) { return $false }
  if ((Get-Item -LiteralPath $file).Length -ne $bytes) { return $false }
  $actual = (& git hash-object -- $file).Trim()
  return ($LASTEXITCODE -eq 0 -and $actual -eq $sha)
}
if ($Mode -eq 'Prepare' -and !(Test-PersonalArtwork)) {
  if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
  $rawUrl = "https://raw.githubusercontent.com/music4ever2026-collab/Nebula2026/$ref/app/src/main/res/drawable-nodpi/$name"
  $blobUrl = "https://api.github.com/repos/music4ever2026-collab/Nebula2026/git/blobs/$sha"
  for ($attempt=1; $attempt -le 4; $attempt++) {
    try {
      if ($attempt % 2 -eq 1) {
        Invoke-WebRequest -Uri $rawUrl -OutFile $file -TimeoutSec 60 -ErrorAction Stop
      } else {
        Invoke-WebRequest -Uri $blobUrl -Headers @{Accept='application/vnd.github.raw+json';'X-GitHub-Api-Version'='2022-11-28'} -OutFile $file -TimeoutSec 60 -ErrorAction Stop
      }
      if (!(Test-PersonalArtwork)) { throw 'Personal artwork hash/length mismatch.' }
      break
    } catch {
      if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
      if ($attempt -eq 4) { throw }
      Write-Warning "Personal artwork attempt $attempt failed; retry alternate pinned source."
      Start-Sleep -Seconds (4 * $attempt + (Get-Random -Minimum 1 -Maximum 5))
    }
  }
}
if (!(Test-PersonalArtwork)) { throw 'Personal artwork hash/length mismatch.' }
foreach ($entry in @(Get-ChildItem -LiteralPath $Directory -Force)) {
  if ($entry.PSIsContainer -or $entry.Name -cne $name) { throw 'Unexpected Personal artwork resource.' }
}
Write-Host "Verified Personal artwork: $name / $sha"
