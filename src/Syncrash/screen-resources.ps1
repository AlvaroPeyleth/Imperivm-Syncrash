# Package the listed resources in a fixed order; read them from the local bundle.
param(
    [Parameter(Mandatory=$true)][string]$BundleDirectory,
    [string]$OutputDirectory,
    [switch]$ListInputs
)
$ErrorActionPreference = 'Stop'
$bundle = [IO.Path]::GetFullPath($BundleDirectory)
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (!$ListInputs) {
    if (!$OutputDirectory) { throw 'Falta el destino de los recursos de pantalla.' }
    $output = [IO.Path]::GetFullPath($OutputDirectory)
    if (Test-Path -LiteralPath $output) { throw 'Screen resource output already exists.' }
}
$code = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'ScreenCompatibility.cs'))
$specs = [regex]::Matches($code, 'new ScreenFile\("([^"\\/]+)", "([0-9a-f]{64})"\)')
if ($specs.Count -ne 4) { throw 'Review the screen component list.' }
$smooth = [regex]::Match($code, 'SmoothProfileHash = "([0-9a-f]{64})"')
if (-not $smooth.Success) { throw 'Missing smooth profile hash.' }

# The directory is produced by build-game-runtime.ps1 -Package. Hash and
# embed the same bytes. Only named files enter the assembly or its source ZIP.
$data = @{}
$inputs = [ordered]@{}
function Read-ScreenInput([string]$Name, [string]$Relative, [string]$Expected) {
    $bytes = [IO.File]::ReadAllBytes((Join-Path $bundle $Relative))
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $hash = ([BitConverter]::ToString($sha.ComputeHash($bytes))).Replace('-','').ToLowerInvariant() }
    finally { $sha.Dispose() }
    if ($hash -ne $Expected) { throw "Unreviewed screen input: $Relative" }
    $data[$Name] = $bytes
    $inputs[$Name] = [pscustomobject]@{ file=$Relative; sha256=$hash; bytes=$bytes.Length }
}
foreach ($spec in $specs) {
    $file = $spec.Groups[1].Value
    $location = if ($file -ceq 'dxwnd.dxw') { 'fuentes/src/Screen/profiles/dxwnd.dxw' } else { "bin/$file" }
    Read-ScreenInput $file $location $spec.Groups[2].Value
}
Read-ScreenInput 'dxwnd-smooth.dxw' 'bin/dxwnd.dxw' $smooth.Groups[1].Value
$sourceFiles = @(& (Join-Path $root 'scripts/screen-source-list.ps1'))
$sourceFiles += @('src/Screen/Sources/dxwnd-2.06.15-source.rar','src/Screen/profiles/dxwnd.dxw',
    'src/Screen/profiles/dxwnd-smooth.dxw','src/Screen/LICENSE')
$pins = @{
    'src/Screen/Sources/dxwnd-2.06.15-source.rar' = 'c0f7632332c5389a1876b0c561286b82594729c192d72e5b9d815f1828f70d38'
    'src/Screen/Sources/proxy-source.zip' = '9ff1a14853c56f5d97102486e844e5e7184b9077b857c10f0e715a990d60f2d8'
    'src/Screen/Sources/syncrash-dxwnd-changes.zip' = 'a513116c3d82dc6a4d857b097f8ee23b10df3b341674c8cdd815c1e9620b6a26'
    'src/Screen/profiles/dxwnd.dxw' = $inputs['dxwnd.dxw'].sha256
    'src/Screen/profiles/dxwnd-smooth.dxw' = $inputs['dxwnd-smooth.dxw'].sha256
    'src/Screen/LICENSE' = $inputs['Syncrash-screen-LICENSE.txt'].sha256
}
foreach ($name in $sourceFiles) {
    $expected = $pins[$name]
    if (!$expected) {
        # The overlay, build scripts and notices must match this checkout.
        $expected = (Get-FileHash -LiteralPath (Join-Path $root $name) -Algorithm SHA256).Hash
    }
    Read-ScreenInput $name "fuentes/$name" $expected
}
if ($ListInputs) { return $inputs.Values }
New-Item -ItemType Directory -Path $output | Out-Null
$resources = @()
foreach ($spec in $specs) {
    $name = $spec.Groups[1].Value
    $path = Join-Path $output $name
    [IO.File]::WriteAllBytes($path, $data[$name])
    $resources += "/resource:$path,Syncrash.Screen.$name"
}
$smoothPath = Join-Path $output 'dxwnd-smooth.dxw'
[IO.File]::WriteAllBytes($smoothPath, $data['dxwnd-smooth.dxw'])
$resources += "/resource:$smoothPath,Syncrash.Screen.SmoothProfile"
Add-Type -AssemblyName System.IO.Compression
$zipPath = Join-Path $output 'screen-sources.zip'
$zipStream = [IO.File]::Open($zipPath, [IO.FileMode]::CreateNew)
try {
    $archive = New-Object IO.Compression.ZipArchive($zipStream, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        foreach ($name in $sourceFiles) {
            $entry = $archive.CreateEntry($name, [IO.Compression.CompressionLevel]::NoCompression)
            $entry.LastWriteTime = [DateTimeOffset]::new(1980,1,1,0,0,0,[TimeSpan]::Zero)
            $stream = $entry.Open()
            try { $stream.Write($data[$name], 0, $data[$name].Length) } finally { $stream.Dispose() }
        }
    } finally { $archive.Dispose() }
} finally { $zipStream.Dispose() }
$hashPath = Join-Path $output 'screen-sources.sha256'
[IO.File]::WriteAllText($hashPath, (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant(), [Text.Encoding]::ASCII)
$resources += "/resource:$zipPath,Syncrash.ScreenSources"
$resources += "/resource:$hashPath,Syncrash.ScreenSourcesHash"
$resources
