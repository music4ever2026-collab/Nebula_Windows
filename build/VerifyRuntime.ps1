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
if (!(Get-ChildItem -LiteralPath $root -File -Filter '*.pri')) { throw 'Missing WinUI resource index.' }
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
