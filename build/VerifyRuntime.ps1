param(
    [Parameter(Mandatory=$true)][ValidateSet("Public","Personal")][string]$Edition,
    [Parameter(Mandatory=$true)][ValidateSet("win-x86","win-x64","win-arm64")][string]$Rid,
    [Parameter(Mandatory=$true)][string]$Directory
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Directory).Path
$name = if($Edition -eq 'Personal') { 'Nebula.Windows.Personal' } else { 'Nebula.Windows' }
$expected = @{ 'win-x86'=0x014c; 'win-x64'=0x8664; 'win-arm64'=0xaa64 }[$Rid]
foreach ($file in @("$name.exe","$name.dll","$name.deps.json","$name.runtimeconfig.json",
        'coreclr.dll','hostfxr.dll','hostpolicy.dll','System.Private.CoreLib.dll',
        'Microsoft.UI.Xaml.dll','Microsoft.WindowsAppRuntime.dll')) {
    if (!(Test-Path -LiteralPath (Join-Path $root $file) -PathType Leaf)) { throw "Missing portable runtime file: $file" }
}
$config = Get-Content -Raw -LiteralPath (Join-Path $root "$name.runtimeconfig.json") | ConvertFrom-Json
if ($config.runtimeOptions.framework -or $config.runtimeOptions.frameworks) {
    throw 'Published runtime config still requires installed .NET.'
}
if (!(@($config.runtimeOptions.includedFrameworks) | Where-Object { $_.name -eq 'Microsoft.NETCore.App' -and $_.version -like '10.*' })) {
    throw 'Published .NET 10 included runtime missing.'
}
$appPri = Join-Path $root "$name.pri"
$defaultPri = Join-Path $root 'resources.pri'
foreach($file in @($appPri,$defaultPri)) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing application PRI: $file" }
}
$priHash=(Get-FileHash -LiteralPath $appPri -Algorithm SHA256).Hash
if($priHash -ne (Get-FileHash -LiteralPath $defaultPri -Algorithm SHA256).Hash) { throw 'Application PRI alias mismatch.' }
# Verify actual app strings rather than accepting an unrelated SDK PRI.
$kitBin=Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$makepri=Get-ChildItem -LiteralPath $kitBin -Directory |
    Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+
foreach ($file in @("$name.exe",'coreclr.dll','hostfxr.dll','Microsoft.UI.Xaml.dll')) {
    $stream = [IO.File]::OpenRead((Join-Path $root $file))
    $reader = [IO.BinaryReader]::new($stream)
    try {
        if ($reader.ReadUInt16() -ne 0x5a4d) { throw "Invalid PE: $file" }
        $stream.Position = 0x3c
        $stream.Position = $reader.ReadUInt32()
        if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne $expected) {
            throw "Wrong native architecture for $Rid : $file"
        }
    } finally { $reader.Dispose(); $stream.Dispose() }
}
Write-Host "Verified portable runtime: $Edition $Rid; app-local .NET 10 and Windows App SDK / WinUI; matching native architecture"
 } |
    Sort-Object { [version]$_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'x64\makepri.exe' } |
    Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
    Select-Object -First 1
if(!$makepri) { throw 'Windows SDK makepri.exe missing.' }
$dump=Join-Path $env:RUNNER_TEMP ("rocky-pri-" + [Guid]::NewGuid().ToString('N') + '.xml')
try {
    & $makepri dump /if $defaultPri /of $dump /dt detailed /o
    if($LASTEXITCODE -ne 0) { throw 'Could not read published app PRI.' }
    [xml]$xml=Get-Content -Raw -LiteralPath $dump
    $resources=$xml.SelectNodes("//*[local-name()='NamedResource']")
    foreach($key in @('PageHome','PageDefault','RadioPlaybackReady','ExportList')) {
        $matches=@($resources | Where-Object { $_.GetAttribute('name') -eq $key -or $_.GetAttribute('uri').EndsWith('/'+$key,[StringComparison]::OrdinalIgnoreCase) })
        if($matches.Count -eq 0) { throw "Missing application resource: $key" }
        $candidates=@($matches | ForEach-Object { $_.SelectNodes(".//*[local-name()='Candidate']") })
        if($candidates.Count -lt 2) { throw "Missing localized candidates for $key" }
        Write-Host "Verified app PRI resource: $key ($($candidates.Count) candidates)"
    }
} finally { Remove-Item -LiteralPath $dump -Force -ErrorAction SilentlyContinue }
Write-Host "Verified application PRI: $name.pri / resources.pri; identical SHA256 $priHash"
foreach ($file in @("$name.exe",'coreclr.dll','hostfxr.dll','Microsoft.UI.Xaml.dll')) {
    $stream = [IO.File]::OpenRead((Join-Path $root $file))
    $reader = [IO.BinaryReader]::new($stream)
    try {
        if ($reader.ReadUInt16() -ne 0x5a4d) { throw "Invalid PE: $file" }
        $stream.Position = 0x3c
        $stream.Position = $reader.ReadUInt32()
        if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne $expected) {
            throw "Wrong native architecture for $Rid : $file"
        }
    } finally { $reader.Dispose(); $stream.Dispose() }
}
Write-Host "Verified portable runtime: $Edition $Rid; app-local .NET 10 and Windows App SDK / WinUI; matching native architecture"
