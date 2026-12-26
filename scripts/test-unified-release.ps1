# Windows CI for the one-file distribution. No Steam installation is used.
[CmdletBinding(DefaultParameterSetName='Build')]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory,ParameterSetName='Build')][string]$NativeDirectory,
    [Parameter(Mandatory,ParameterSetName='Verify')][string]$DownloadDirectory
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$out = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $out) { throw 'El destino de la comprobación debe ser nuevo.' }
New-Item -ItemType Directory -Path $out | Out-Null
$publishedFiles = @('Syncrash.exe','LICENSE','SHA256SUMS.txt')

if ($PSCmdlet.ParameterSetName -eq 'Build') {
    $kit = Join-Path $NativeDirectory 'package'
    $tests = Join-Path $out 'tests'
    $previous = Join-Path $NativeDirectory 'previous'
    & (Join-Path $root 'tests/run.ps1') -OutputDirectory $tests -ScreenBundleDirectory $kit -PreviousScreenDirectory $previous
    $app = Join-Path $tests 'Syncrash.exe'
    $compare = Join-Path $out 'compare'
    & (Join-Path $PSScriptRoot 'compare-builds.ps1') -OutputDirectory $compare -ScreenBundleDirectory $kit
    $release = Join-Path $out 'release'
    & (Join-Path $PSScriptRoot 'prepare-release.ps1') -ExePath $app -OutputDirectory $release -ScreenBundleDirectory $kit
    $report = Get-Content -Raw -LiteralPath (Join-Path $compare 'comparison.json') | ConvertFrom-Json
    if (!$report.byte_identical -or !$report.screen_embedded -or $report.working_tree_clean -ne $true -or
        $report.first.sha256 -ne (Get-FileHash -LiteralPath $app).Hash) { throw 'Diferencia entre las compilaciones completas.' }
    $folder = (New-Item -ItemType Directory -Path (Join-Path $out 'public')).FullName
    foreach ($file in $publishedFiles) {
        Copy-Item -LiteralPath (Join-Path $release "package/$file") -Destination $folder
    }
    Write-Host 'PASS four identical complete builds including the release preparer'
} else {
    $folder = [IO.Path]::GetFullPath($DownloadDirectory)
}
if (@(Get-ChildItem -LiteralPath $folder -Force).Count -ne $publishedFiles.Count) { throw 'Unexpected release contents' }
foreach ($file in $publishedFiles) {
    if (!(Test-Path -LiteralPath (Join-Path $folder $file) -PathType Leaf)) { throw "Missing $file" }
}
$app = Join-Path $folder 'Syncrash.exe'
$sha = (Get-FileHash -LiteralPath $app).Hash.ToLowerInvariant()
if ((Get-Content -Raw -LiteralPath (Join-Path $folder 'SHA256SUMS.txt')).Trim() -cne "$sha  Syncrash.exe") {
    throw 'La suma no corresponde al EXE.'
}
if ((Get-FileHash -LiteralPath (Join-Path $folder 'LICENSE')).Hash -ne (Get-FileHash -LiteralPath (Join-Path $root 'LICENSE')).Hash) {
    throw 'La licencia no coincide con la del repositorio.'
}
$version = [Reflection.AssemblyName]::GetAssemblyName($app).Version.ToString()
Write-Host "PASS unified Syncrash.exe $version $((Get-Item -LiteralPath $app).Length) bytes SHA256 $sha"
if ($PSCmdlet.ParameterSetName -eq 'Build') { return }

# Run only the export command. Rebuild the native libraries from the exported
# source tree and its pinned upstream archive, without downloading previous EXEs.
$zip = Join-Path $out 'export.zip'
& $app --export-screen-sources $zip | Out-Host
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $zip -PathType Leaf)) { throw 'Falló la exportación de fuentes.' }
$src = Join-Path $out 'exported'
Expand-Archive -LiteralPath $zip -DestinationPath $src
$expected = @(& (Join-Path $PSScriptRoot 'screen-source-list.ps1'))
foreach ($file in $expected) {
    if ((Get-FileHash -LiteralPath (Join-Path $src $file)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $root $file)).Hash) {
        throw "El archivo exportado difiere del commit probado: $file"
    }
}
$extras = @('src/Screen/Sources/dxwnd-2.06.15-source.rar','src/Screen/profiles/dxwnd.dxw',
    'src/Screen/profiles/dxwnd-smooth.dxw','src/Screen/LICENSE')
if (@(Get-ChildItem -LiteralPath $src -File -Recurse -Force).Count -ne $expected.Count + $extras.Count) {
    throw 'Número inesperado de archivos de fuentes.'
}
foreach ($file in $extras) {
    if (!(Test-Path -LiteralPath (Join-Path $src $file) -PathType Leaf)) { throw "Falta $file" }
}
Write-Host "PASS exported $($expected.Count + $extras.Count) source files, exact overlay and build scripts"
$native = Join-Path $out 'native'
& (Join-Path $src 'scripts/build-game-runtime.ps1') -OutputDirectory $native -Package -UpstreamArchive (Join-Path $src $extras[0])
$rebuilt = Join-Path $out 'rebuilt/Syncrash.exe'
& (Join-Path $root 'src/Syncrash/build.ps1') -OutputPath $rebuilt -ScreenBundleDirectory (Join-Path $native 'package') | Out-Host
if ((Get-FileHash -LiteralPath $rebuilt).Hash -ne $sha) { throw 'La reconstrucción no coincide con la entrega.' }
Write-Host "PASS independent rebuild from exported screen sources and application checkout SHA256 $sha"
