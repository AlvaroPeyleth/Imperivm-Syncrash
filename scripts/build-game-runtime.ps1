# Windows x86. Build the two optional graphics components, never run the game.
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) ('syncrash-graphics-' + [guid]::NewGuid().ToString('N'))),
    [string]$UpstreamArchive,
    [switch]$Package
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'test-game-runtime.ps1') -OutputDirectory $OutputDirectory

function Export-ScreenInputs([string]$Destination) {
    # Read the source archive, license and profile as PE data. No assembly or code is loaded.
    $bundle = Join-Path $out 'screen-source-container.bin'
    $url = 'https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/download/v1.0.10/Syncrash.exe'
    Invoke-WebRequest -Uri $url -OutFile $bundle -MaximumRetryCount 2 -TimeoutSec 120
    Confirm-SourceHash $bundle '9eb767530ecade74d957a835a0bab604b4ef934e4474920b4c79c43955e058f6'
    $inputFile = [IO.File]::OpenRead($bundle)
    try {
        $pe = [System.Reflection.PortableExecutable.PEReader]::new($inputFile)
        try {
            $metadata = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
            $section = $pe.GetSectionData($pe.PEHeaders.CorHeader.ResourcesDirectory.RelativeVirtualAddress)
            foreach ($handle in $metadata.ManifestResources) {
                $resource = $metadata.GetManifestResource($handle)
                $name = $metadata.GetString($resource.Name)
                if ($name -cnotin @('Syncrash.ScreenSources','Syncrash.Screen.SmoothProfile')) { continue }
                $offset = [int]$resource.Offset
                $size = [BitConverter]::ToInt32([byte[]]$section.GetContent($offset, 4), 0)
                $bytes = [byte[]]$section.GetContent(($offset + 4), $size)
                if ($name -ceq 'Syncrash.Screen.SmoothProfile') {
                    [IO.File]::WriteAllBytes($smooth, $bytes)
                    continue
                }
                $memory = [IO.MemoryStream]::new($bytes, $false)
                try {
                    $zip = [IO.Compression.ZipArchive]::new($memory, [IO.Compression.ZipArchiveMode]::Read)
                    try {
                        $item = $zip.GetEntry('Sources/dxwnd-2.06.15-source.rar')
                        $notice = $zip.GetEntry('Syncrash-screen-LICENSE.txt')
                        if (-not $item -or -not $notice) { throw 'Faltan las fuentes o la licencia de DxWnd 2.06.15.' }
                        [IO.Compression.ZipFileExtensions]::ExtractToFile($item, $Destination)
                        [IO.Compression.ZipFileExtensions]::ExtractToFile($notice, $licenseFile)
                    } finally { $zip.Dispose() }
                } finally { $memory.Dispose() }
            }
        } finally { $pe.Dispose() }
    } finally { $inputFile.Dispose() }
}

function Set-EmulatedPaint([string]$Source) {
    # The upstream translation unit contains non-UTF-8 comments. Map bytes
    # one-to-one and insert only ASCII, preserving all other bytes and EOLs.
    Confirm-SourceHash $Source 'ac1509f2dd1b8dd3ce17f33a76bdadd8f93389ac6f802a63afe7f92d5df1262f'
    $raw = [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($Source))
    $lines = [regex]::Split($raw, '(?<=\n)')
    $eol = if ($raw.Contains("`r`n")) { "`r`n" } else { "`n" }
    # All numbers below refer to the unchanged, hash-checked 2.06.15 source.
    # Secondary windows keep their own OS DC. They must not replace the game image.
    $lines[4749-1] = '            extern HDC SyncrashGetWindowDC(HWND);' + $eol +
        '            ret = SyncrashGetWindowDC(lochwnd);' + $eol
    # Close a loan even after a change of mode, before raw DC handling.
    $lines[4827-1] = '    extern bool SyncrashFinishDC(HWND, HDC, BOOL &);' + $eol +
        '    if (SyncrashFinishDC(hwnd, hDC, res)) return res;' + $eol
    # A ReleaseDC for a different handle must not end the game's live draw.
    $lines[4843-1] = '            res = dxw.IsVirtual(hDC) ? dxw.ReleaseEmulatedDC(hwnd) : (*pGDIReleaseDC)(hwnd, hDC);' + $eol
    $lines[4858-1] = '#include "syncrash_paint.h"' + $eol + $lines[4858-1]
    # FULLPAINTRECT uses a separate PAINTSTRUCT for the OS call.
    $lines[4873-1] += '        if (hdc && lpPaint && dxw.GDIEmulationMode == GDIMODE_EMULATED) *lpPaint = Paint;' + $eol
    # Replace the DeleteObject and unconditional substitution in extBeginPaint.
    $lines[4889-1] = '            hdc = SyncrashBorrowPaint(hwnd, lpPaint, hdc);' + $eol
    foreach ($number in 4890..4898) { $lines[$number-1] = '' }
    # Complete a saved pair before looking at the current display mode.
    $lines[4926-1] += '    if (SyncrashFinishPaint(hwnd, lpPaint, ret)) return ret;' + $eol
    $lines[4945-1] = '            ret = (*pEndPaint)(hwnd, lpPaint);' + $eol
    $modified = $lines -join ''
    if ($modified.Contains('DeleteObject(lpPaint->hdc)') -or -not $modified.Contains('SyncrashFinishPaint(hwnd')) {
        throw 'No se pudo adaptar el ciclo de dibujo de DxWnd.'
    }
    [IO.File]::WriteAllBytes($Source, [Text.Encoding]::Latin1.GetBytes($modified))
}

function Confirm-Exports([string]$Path, [string[]]$Required) {
    $headers = Invoke-NativeStep dumpbin.exe @('/nologo','/headers',$Path)
    if (-not ($headers -match '14C machine \(x86\)')) { throw "Arquitectura incorrecta en $Path" }
    $table = Invoke-NativeStep dumpbin.exe @('/nologo','/exports',$Path)
    $symbols = foreach ($line in $table) {
        if ($line -match '^\s*(\d+)\s+(?:[0-9A-F]+\s+)?[0-9A-F]{8}\s+(\S+)') { $Matches[2] }
    }
    foreach ($symbol in $Required) {
        if ($symbols -cnotcontains $symbol) { throw "Falta $symbol en $Path" }
    }
    Write-Host "PASS $([IO.Path]::GetFileName($Path)) x86, $($Required.Count) required exports"
    Get-FileHash -LiteralPath $Path -Algorithm SHA256 | Format-List
}

$rar = Join-Path $out 'dxwnd-2.06.15-source.rar'
$smooth = Join-Path $out 'dxwnd-smooth.dxw'
$licenseFile = Join-Path $out 'Syncrash-screen-LICENSE.txt'
if ($UpstreamArchive) {
    Copy-Item -LiteralPath $UpstreamArchive -Destination $rar
    if ($Package) {
        # The source kit preserves the original, hash-checked files byte for byte.
        Copy-Item -LiteralPath (Join-Path $screen 'profiles/dxwnd-smooth.dxw') -Destination $smooth
        Copy-Item -LiteralPath (Join-Path $screen 'LICENSE') -Destination $licenseFile
    }
} else {
    Export-ScreenInputs $rar
}
Confirm-SourceHash $rar 'c0f7632332c5389a1876b0c561286b82594729c192d72e5b9d815f1828f70d38'
Write-Host 'PASS verified DxWnd 2.06.15 source archive'
$upstream = Join-Path $out 'upstream'
Invoke-NativeStep 7z.exe @('x','-y','-bd','-bb0',"-o$upstream",$rar)
$defs = @(Get-ChildItem -LiteralPath $upstream -Recurse -File -Filter 'dxwnd.def' |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.DirectoryName 'dxwcore.hpp') })
if ($defs.Count -ne 1) { throw "Se esperaba un directorio de DxWnd, encontrados $($defs.Count)." }
$native = $defs[0].DirectoryName
$include = Join-Path (Split-Path $native) 'Include'
Rename-Item -LiteralPath (Join-Path $include 'apiset.h') -NewName 'apiset.upstream-mingw.h'
Get-ChildItem -LiteralPath $dll -File | Copy-Item -Destination $native -Force
Push-Location -LiteralPath $native
try {
    Set-EmulatedPaint (Join-Path $native 'user32.cpp')
    New-Item -ItemType Directory -Path 'syncrash-build' | Out-Null
    $sdk = Join-Path $env:WindowsSdkDir ('Include\' + $env:WindowsSDKVersion)
    Invoke-NativeStep cl.exe @('/nologo','/c','/MP4','/MT','/O2','/W0','/EHa','/Zc:strictStrings-',
        '/DDIDFT_OPTIONAL=0x80000000','/DWIN32','/DNDEBUG','/D_WINDOWS','/D_USRDLL','/DDXWND_EXPORTS',
        '/D_CRT_SECURE_NO_WARNINGS','/I.',"/I$sdk\um","/I$sdk\shared",'/I..\Include',
        '/Fosyncrash-build\','@syncrash-sources.rsp')
    Invoke-NativeStep rc.exe @('/nologo','/dNDEBUG','/fosyncrash-build\dxwnd.res','dxwnd.rc')
    Invoke-NativeStep link.exe @('/nologo','/DLL','/Brepro','/OUT:syncrash-build\dxwnd.dll','/DEF:dxwnd.def',
        '/MACHINE:X86','/DYNAMICBASE','/NXCOMPAT','syncrash-build\*.obj','syncrash-build\dxwnd.res',
        'libMinHook.x86.lib','detours.lib','dinput.lib','kernel32.lib','user32.lib','gdi32.lib','winspool.lib',
        'comdlg32.lib','advapi32.lib','shell32.lib','ole32.lib','oleaut32.lib','uuid.lib','odbc32.lib',
        'odbccp32.lib','opengl32.lib','msimg32.lib','xinput.lib','version.lib','winmm.lib','shlwapi.lib',
        'comctl32.lib','legacy_stdio_definitions.lib')
    Copy-Item -LiteralPath 'syncrash-build/dxwnd.dll' -Destination $bin
} finally {
    Pop-Location
}

$media = foreach ($line in (Get-Content -LiteralPath (Join-Path $src 'winmm.def'))) {
    if ($line -match '^(\w+)=.*@\d+$') { $Matches[1] }
}
if ($media.Count -ne 180) { throw 'Revisar la lista de exportaciones multimedia.' }
Confirm-Exports (Join-Path $bin 'winmm.dll') $media
Confirm-Exports (Join-Path $bin 'dxwnd.dll') @('StartHook','SetTarget','HookInit','EndHook','GetHookInfo')

if (-not $Package) { return }

# The version under Git can have normalized line endings. Ship the original
# release bytes only, and compare the nonblank INI lines used by the tests.
Confirm-SourceHash $smooth '17992547c419d5a92f6aa445eb06cdc0be5bbbdbf439132fc93c9859744bc92a'
Confirm-SourceHash $licenseFile '3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986'
$tested = [IO.File]::ReadAllLines((Join-Path $screen 'profiles/dxwnd-smooth.dxw')) -match '\S'
$delivered = [IO.File]::ReadAllLines($smooth) -match '\S'
if (($tested -join "`n") -cne ($delivered -join "`n")) {
    Compare-Object $tested $delivered -CaseSensitive | Format-Table | Out-Host
    throw 'Las opciones del perfil distribuido difieren de las probadas.'
}
Write-Host 'PASS original profile, same tested settings and verified license'

# Collect from an explicit list. Never publish the downloaded EXE, object files,
# local profiles changed by tests, test logs or data from a game installation.
$dist = (New-Item -ItemType Directory -Path (Join-Path $out 'package')).FullName
$testBin = (New-Item -ItemType Directory -Path (Join-Path $dist 'bin')).FullName
foreach ($file in 'winmm.dll','dxwnd.dll') {
    Copy-Item -LiteralPath (Join-Path $bin $file) -Destination $testBin
}
Copy-Item -LiteralPath $smooth -Destination (Join-Path $testBin 'dxwnd.dxw')
Copy-Item -LiteralPath $licenseFile -Destination $testBin
$sourceFiles = @(
    'LICENSE','scripts/build-game-runtime.ps1','scripts/test-game-runtime.ps1',
    'src/Screen/PROVENANCE.txt','src/Screen/profiles/dxwnd.dxw',
    'src/Screen/Sources/proxy-source.zip','src/Screen/Sources/syncrash-dxwnd-changes.zip',
    'src/Screen/Runtime/proxy/init.cpp','src/Screen/Runtime/proxy/adaptive_screen.cpp',
    'src/Screen/Runtime/proxy/black_borders.cpp','src/Screen/Runtime/tests/focus.cpp',
    'src/Screen/Runtime/dxwnd/emulateddc.cpp','src/Screen/Runtime/dxwnd/syncrash_surface.h',
    'src/Screen/Runtime/dxwnd/syncrash_presenter.h','src/Screen/Runtime/dxwnd/syncrash_paint.h',
    'src/Screen/Runtime/tests/startup.cpp','src/Screen/Runtime/tests/frames.cpp','src/Screen/Runtime/tests/windows.cpp'
)
foreach ($file in $sourceFiles) {
    $target = Join-Path $dist "fuentes/$file"
    [IO.Directory]::CreateDirectory((Split-Path $target)) | Out-Null
    Copy-Item -LiteralPath (Join-Path $root $file) -Destination $target
}
Copy-Item -LiteralPath $rar -Destination (Join-Path $dist 'fuentes/src/Screen/Sources')
Copy-Item -LiteralPath $smooth -Destination (Join-Path $dist 'fuentes/src/Screen/profiles')
Copy-Item -LiteralPath $licenseFile -Destination (Join-Path $dist 'fuentes/src/Screen/LICENSE')
$guide = @'
Syncrash · Pantalla x86 en evaluación · 27/12/2026

Paquete independiente para probar la estabilidad gráfica de Imperivm RTC HD.
Las bibliotecas cambian el arranque opcional, la gestión del dibujo y la
recuperación del dispositivo. No incluyen el juego ni modifican sus archivos
de partida. La ejecución en partida real sigue pendiente.

Solo para una copia aislada de prueba de Steam sin mods, con el juego cerrado
y sin otra capa de pantalla instalada. El directorio bin contiene los cuatro
archivos que deben estar junto a gbr.exe en esa copia. Si ya existe cualquiera
de esos nombres, no lo sustituyas. No copies DLL a carpetas de Windows.
Para terminar la prueba, cierra el juego y retira la copia de prueba.

La versión pública v1.0.10 usa otros hashes y no administra estas DLL.
No mezcles este paquete con una instalación gestionada por Syncrash.
Las seis protecciones del motor y los menús son independientes de esta prueba.
Esta variante no aporta cambios de lógica de partida ni de red.

Las bibliotecas nativas se distribuyen con la licencia GPL-3.0 de DxWnd.
Los archivos de procedencia describen la base histórica. Los cambios del
26 y 27/12 están en fuentes/src/Screen/Runtime y en los scripts de compilación.
La licencia MIT del repositorio se aplica al código propio independiente.
SHA256SUMS.txt enumera el contenido, excepto el propio manifiesto.

Para reproducir el paquete sin descargar fuentes, usa PowerShell 7 en Windows,
Visual Studio 2022 con C++ x86, Windows SDK y 7-Zip en PATH. Desde fuentes
ejecuta esta orden con una carpeta de salida nueva.

./scripts/build-game-runtime.ps1 -OutputDirectory ./salida -UpstreamArchive ./src/Screen/Sources/dxwnd-2.06.15-source.rar

El script compila y ejecuta ensayos aislados sin iniciar el juego.
'@
if ($env:GITHUB_SHA -match '^[0-9a-f]{40}$') {
    $guide += "`n`nhttps://github.com/AlvaroPeyleth/Imperivm-Syncrash/tree/$env:GITHUB_SHA/src/Screen"
}
Set-Content -LiteralPath (Join-Path $dist 'LEEME.txt') -Value $guide -Encoding utf8NoBOM
$checksums = foreach ($item in (Get-ChildItem -LiteralPath $dist -File -Recurse | Sort-Object FullName)) {
    $relative = [IO.Path]::GetRelativePath($dist, $item.FullName).Replace('\','/')
    $digest = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$digest  $relative"
}
Set-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt') -Value $checksums -Encoding ascii
Write-Host "PASS packaged $($checksums.Count) files plus manifest"
