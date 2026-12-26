param([string]$OutputPath = (Join-Path $PSScriptRoot '../../Syncrash.exe'), [string]$ScreenBundleDirectory)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$sdkLine = dotnet --list-sdks | Where-Object { $_ -match '^8\.0\.400 \[(.+)\]$' } | Select-Object -First 1
if (-not $sdkLine -or $sdkLine -notmatch '^8\.0\.400 \[(.+)\]$') { throw 'Se requiere el SDK oficial .NET 8.0.400.' }
$compiler = Join-Path $Matches[1] '8.0.400/Roslyn/bincore/csc.dll'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'No se encuentra Roslyn csc.dll del SDK .NET 8.0.400.' }
$referenceRoot = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8'
if (-not (Test-Path -LiteralPath $referenceRoot)) { throw 'Se requiere el paquete de referencias .NET Framework 4.8.' }
$output = [IO.Path]::GetFullPath($OutputPath)
if ([IO.Path]::GetFileName($output) -cne 'Syncrash.exe') { throw 'El nombre de salida debe ser Syncrash.exe para fijar el nombre del ensamblado.' }
if (Test-Path -LiteralPath $output) { throw "El destino ya existe; elige una ruta nueva: $output" }
New-Item -ItemType Directory -Force -Path (Split-Path $output) | Out-Null
$recipe = Join-Path $PSScriptRoot 'recipe.json'
$upgrade = Join-Path $PSScriptRoot 'upgrade-v2.json'
$banner = Join-Path $PSScriptRoot 'assets/banner.png'
$manifest = Join-Path $PSScriptRoot 'app.manifest'
$icon = Join-Path $PSScriptRoot 'assets/syncrash.ico'
$mark = Join-Path $PSScriptRoot 'assets/mark.png'
$voiceMap = Join-Path $PSScriptRoot 'voice-map.json'
$voicePin = [regex]::Match([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'VoiceCompatibility.cs')), 'CatalogHash = "([0-9a-f]{64})"')
if (-not $voicePin.Success -or (Get-FileHash -LiteralPath $voiceMap -Algorithm SHA256).Hash.ToLowerInvariant() -ne $voicePin.Groups[1].Value) {
    throw 'El mapa de voces no coincide con el revisado.'
}
$licenseSource = Join-Path $PSScriptRoot '../../LICENSE'
$sources = @('Program.cs', 'PatchEngine.cs', 'Window.cs', 'ScreenCompatibility.cs', 'VoiceCompatibility.cs', 'AssemblyInfo.cs', 'CurseGuard.cs', 'MenuGuard.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$references = @('mscorlib', 'System', 'System.Core', 'System.Windows.Forms', 'System.Drawing', 'System.Runtime.Serialization', 'System.Xml') |
    ForEach-Object { '/r:' + (Join-Path $referenceRoot ($_.ToString() + '.dll')) }
$screenResources = @()
$resourceDirectory = Join-Path ([IO.Path]::GetTempPath()) ('syncrash-resources-' + [Guid]::NewGuid().ToString('N'))
try {
if ($ScreenBundleDirectory) {
    $screenResources = @(& (Join-Path $PSScriptRoot 'screen-resources.ps1') -BundleDirectory $ScreenBundleDirectory -OutputDirectory $resourceDirectory)
} else {
    New-Item -ItemType Directory -Path $resourceDirectory | Out-Null
}
# The published v1.0.9 resource uses CRLF even when Git checks out LICENSE with LF.
$license = Join-Path $resourceDirectory 'LICENSE'
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$licenseText = [IO.File]::ReadAllText($licenseSource, $utf8)
[IO.File]::WriteAllText($license, ($licenseText -replace '\r?\n', "`r`n"), $utf8)
$guardResources = @(
    "/resource:$(Join-Path $PSScriptRoot 'curse-rc1.json'),Syncrash.curse-rc1",
    "/resource:$(Join-Path $PSScriptRoot 'curse-rc1-remove.json'),Syncrash.curse-rc1-remove",

    "/resource:$(Join-Path $PSScriptRoot 'menu-rc1.json'),Syncrash.menu-rc1",
    "/resource:$(Join-Path $PSScriptRoot 'menu-only-rc1.json'),Syncrash.menu-only-rc1",
    "/resource:$(Join-Path $PSScriptRoot 'menu-rc1-remove.json'),Syncrash.menu-rc1-remove",
    "/resource:$(Join-Path $PSScriptRoot 'menu-only-rc1-remove.json'),Syncrash.menu-only-rc1-remove",
    "/resource:$(Join-Path $PSScriptRoot 'upgrade-rc1-minus.json'),Syncrash.upgrade-rc1-minus",

    "/resource:$(Join-Path $PSScriptRoot 'upgrade-laa.json'),Syncrash.upgrade-laa",
    "/resource:$(Join-Path $PSScriptRoot 'menu-guard.json'),Syncrash.menu-guard",
    "/resource:$(Join-Path $PSScriptRoot 'menu-guard-remove.json'),Syncrash.menu-guard-remove",
    "/resource:$(Join-Path $PSScriptRoot 'menu-only-remove.json'),Syncrash.menu-only-remove",
    "/resource:$(Join-Path $PSScriptRoot 'menu-only.json'),Syncrash.menu-only",
    "/resource:$(Join-Path $PSScriptRoot 'curse-with-menu.json'),Syncrash.curse-with-menu",
    "/resource:$(Join-Path $PSScriptRoot 'curse-with-menu-remove.json'),Syncrash.curse-with-menu-remove",

    "/resource:$(Join-Path $PSScriptRoot 'curse-guard.json'),Syncrash.CurseGuard",
    "/resource:$(Join-Path $PSScriptRoot 'curse-guard-remove.json'),Syncrash.CurseGuardRemove")
& dotnet exec $compiler /nologo /target:winexe /platform:anycpu /optimize+ /deterministic+ /nostdlib+ /langversion:5 `
    ("/pathmap:$root=/_/syncrash") ("/out:$output") ("/win32manifest:$manifest") ("/win32icon:$icon") `
    ("/resource:$icon,Syncrash.Icon") ("/resource:$mark,Syncrash.Mark") ("/resource:$recipe,Syncrash.Recipe") `
    ("/resource:$upgrade,Syncrash.UpgradeV2") ("/resource:$(Join-Path $PSScriptRoot 'voice-map.json'),Syncrash.Voices") `
    ("/resource:$banner,Syncrash.Banner") ("/resource:$license,Syncrash.License") $screenResources $guardResources $references $sources
if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar Syncrash.' }
} finally {
    # Delete only files created here; never recursively delete a computed path.
    if (Test-Path -LiteralPath $resourceDirectory) {
        Get-ChildItem -LiteralPath $resourceDirectory -File | ForEach-Object { Remove-Item -LiteralPath $_.FullName }
        Remove-Item -LiteralPath $resourceDirectory
    }
}
Get-FileHash -Algorithm SHA256 -LiteralPath $output
