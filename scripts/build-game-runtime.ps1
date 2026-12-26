# Windows x86. Build the two optional graphics components, never run the game.
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) ('syncrash-graphics-' + [guid]::NewGuid().ToString('N'))),
    [string]$UpstreamArchive
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'test-game-runtime.ps1') -OutputDirectory $OutputDirectory

function Export-DxWndSource([string]$Destination) {
    # Only read the embedded source ZIP as PE data. No assembly or code is loaded.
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
                if ($metadata.GetString($resource.Name) -cne 'Syncrash.ScreenSources') { continue }
                $offset = [int]$resource.Offset
                $size = [BitConverter]::ToInt32([byte[]]$section.GetContent($offset, 4), 0)
                $memory = [IO.MemoryStream]::new([byte[]]$section.GetContent(($offset + 4), $size), $false)
                try {
                    $zip = [IO.Compression.ZipArchive]::new($memory, [IO.Compression.ZipArchiveMode]::Read)
                    try {
                        $item = $zip.GetEntry('Sources/dxwnd-2.06.15-source.rar')
                        if (-not $item) { throw 'Faltan las fuentes de DxWnd 2.06.15.' }
                        [IO.Compression.ZipFileExtensions]::ExtractToFile($item, $Destination)
                        return
                    } finally { $zip.Dispose() }
                } finally { $memory.Dispose() }
            }
            throw 'Falta el recurso de fuentes de pantalla.'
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
if ($UpstreamArchive) {
    Copy-Item -LiteralPath $UpstreamArchive -Destination $rar
} else {
    Export-DxWndSource $rar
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
