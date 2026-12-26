# Windows x86 tests of the code used inside the game. No installed copy required.
[CmdletBinding()]
param([string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) ('syncrash-native-' + [guid]::NewGuid().ToString('N'))))
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$screen = Join-Path $root 'src/Screen'
$changes = Join-Path $screen 'Runtime'
$out = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $out) { throw 'El destino de la prueba debe ser nuevo.' }
if (-not $IsWindows) { throw 'Esta prueba requiere Windows y PowerShell 7.' }

function Confirm-SourceHash([string]$File, [string]$Expected) {
    if ((Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash -ne $Expected) {
        throw "Contenido distinto del revisado en $File"
    }
}

function Invoke-NativeStep([string]$Program, [string[]]$Arguments = @()) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Falló $Program con código $LASTEXITCODE" }
}

$locator = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$vs = & $locator -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ($LASTEXITCODE -ne 0 -or -not $vs) { throw 'Se necesita Visual C++ para x86.' }
& (Join-Path $vs 'Common7/Tools/Launch-VsDevShell.ps1') -Arch x86 -HostArch amd64 -SkipAutomaticLocation
if ($env:VSCMD_ARG_TGT_ARCH -ne 'x86') { throw 'Se necesita el compilador x86.' }

$proxyZip = Join-Path $screen 'Sources/proxy-source.zip'
Confirm-SourceHash $proxyZip '9ff1a14853c56f5d97102486e844e5e7184b9077b857c10f0e715a990d60f2d8'
$build = (New-Item -ItemType Directory -Path (Join-Path $out 'build')).FullName
$bin = (New-Item -ItemType Directory -Path (Join-Path $out 'bin')).FullName
$proxy = Join-Path $out 'proxy'
Expand-Archive -LiteralPath $proxyZip -DestinationPath $proxy
$src = Join-Path $proxy 'source'
foreach ($file in @('init.cpp', 'adaptive_screen.cpp')) {
    Copy-Item -LiteralPath (Join-Path $changes "proxy/$file") -Destination $src -Force
}
$common = @('/nologo','/MT','/O2','/EHsc','/W3','/D_CRT_SECURE_NO_WARNINGS')
$dxZip = Join-Path $screen 'Sources/syncrash-dxwnd-changes.zip'
Confirm-SourceHash $dxZip 'a513116c3d82dc6a4d857b097f8ee23b10df3b341674c8cdd815c1e9620b6a26'
$dx = Join-Path $out 'dx'
Expand-Archive -LiteralPath $dxZip -DestinationPath $dx
$dll = Join-Path $dx 'source/dll'
Push-Location -LiteralPath $build
try {
    Copy-Item -LiteralPath (Join-Path $screen 'profiles/dxwnd-smooth.dxw') -Destination 'dxwnd.dxw'
    foreach ($test in @('geometry_tests','border_tests','startup')) {
        $file = if ($test -eq 'startup') { Join-Path $changes 'tests/startup.cpp' } else { Join-Path $src "$test.cpp" }
        Invoke-NativeStep cl.exe ($common + @("/I$src",$file,"/Fe:$test.exe",'/link','user32.lib','gdi32.lib'))
        Invoke-NativeStep (Join-Path $build "$test.exe")
    }
    Invoke-NativeStep (Join-Path $build "startup.exe") @('fixed')
    # Reproduce focus loss inside positioning with the original event handler.
    $focus = Join-Path $changes 'tests/focus.cpp'
    $ui = @('/link','user32.lib','gdi32.lib')
    Invoke-NativeStep cl.exe ($common + @("/I$src",'/DSYNCRASH_PREVIOUS',$focus,'/Fe:old-focus.exe') + $ui)
    Invoke-NativeStep (Join-Path $build 'old-focus.exe')
    Copy-Item -LiteralPath (Join-Path $changes 'proxy/black_borders.cpp') -Destination $src -Force
    Invoke-NativeStep cl.exe ($common + @("/I$src",$focus,'/Fe:focus.exe') + $ui)
    Invoke-NativeStep (Join-Path $build 'focus.exe')
    # Link the same implementation tested above into the existing graphics component.
    $sources = 'winmm.cpp','init.cpp','presentation.cpp','adaptive_screen.cpp','black_borders.cpp' |
        ForEach-Object { Join-Path $src $_ }
    Invoke-NativeStep cl.exe ($common + @('/LD','/DWIN32','/D_WINDOWS',"/I$src") + $sources +
        @('/link',"/DEF:$src\winmm.def","/OUT:$bin\winmm.dll",'/Brepro','/MACHINE:X86','/DYNAMICBASE','/NXCOMPAT',
            'user32.lib','gdi32.lib','ole32.lib','uuid.lib'))
    Get-FileHash -LiteralPath (Join-Path $bin 'winmm.dll') -Algorithm SHA256 | Format-List

    # Compare identical callbacks against the bundled code and the overlay.
    $frames = Join-Path $changes 'tests/frames.cpp'
    $graphics = @('/link','user32.lib','gdi32.lib')
    # The original file includes DxWnd declarations. The tests supply their own
    # small dxwCore implementation and exercise the unmodified drawing code.
    $stubs = (New-Item -ItemType Directory -Path (Join-Path $out 'test-headers')).FullName
    foreach ($header in 'dxwnd.h','dxwcore.hpp','syslibs.h','dxhelper.h','resource.h') {
        New-Item -ItemType File -Path (Join-Path $stubs $header) | Out-Null
    }
    Invoke-NativeStep cl.exe ($common + @("/I$stubs","/I$dll",'/DSYNCRASH_PREVIOUS',$frames,'/Fe:previous.exe') + $graphics)
    Invoke-NativeStep (Join-Path $build 'previous.exe')
    Invoke-NativeStep (Join-Path $build 'previous.exe') @('classic')
    Copy-Item -LiteralPath (Join-Path $screen 'profiles/dxwnd-smooth.dxw') -Destination 'dxwnd.dxw' -Force
    foreach ($file in @('emulateddc.cpp','syncrash_surface.h','syncrash_presenter.h','syncrash_paint.h')) {
        Copy-Item -LiteralPath (Join-Path $changes "dxwnd/$file") -Destination $dll -Force
    }
    Invoke-NativeStep cl.exe ($common + @("/I$dll",$frames,'/Fe:frames.exe') + $graphics)
    Invoke-NativeStep (Join-Path $build 'frames.exe')
    Invoke-NativeStep (Join-Path $build 'frames.exe') @('classic')
    Invoke-NativeStep cl.exe ($common + @((Join-Path $dx 'surface-tests.cpp'),'/Fe:surface.exe') + $graphics)
    Invoke-NativeStep (Join-Path $build 'surface.exe')
    # Exercise the actual SDK when the Windows session can create a D3D9 device.
    Invoke-NativeStep cl.exe ($common + @((Join-Path $dx 'presenter-tests.cpp'),'/Fe:presenter.exe') + $graphics)
    $probe = & (Join-Path $build 'presenter.exe') 2>&1 | ForEach-Object { "$_" }
    $code = $LASTEXITCODE
    $probe | Write-Host
    if ($code -eq 1 -and $probe -contains 'FAIL 1:1 device' -and
        ($probe -match '^Device creation HRESULT=(8876086a|88760868|80004002)$')) {
        Write-Host 'SKIP D3D9 unavailable on this desktop. Only the simulated device path is covered.'
        $global:LASTEXITCODE = 0
    } elseif ($code -ne 0) {
        throw "Falló la prueba Direct3D 9 con código $code"
    }
    # Exercise Acquire / Reset / Release together with real Windows handles.
    $windows = Join-Path $changes 'tests/windows.cpp'
    Invoke-NativeStep cl.exe ($common + @("/I$dll",$windows,'/Fe:windows.exe') + $graphics)
    Copy-Item -LiteralPath (Join-Path $screen 'profiles/dxwnd.dxw') -Destination 'dxwnd.dxw' -Force
    Invoke-NativeStep (Join-Path $build 'windows.exe')
    Copy-Item -LiteralPath (Join-Path $screen 'profiles/dxwnd-smooth.dxw') -Destination 'dxwnd.dxw' -Force
    $device = if ($code -eq 0) { @('device') } else { @() }
    Invoke-NativeStep (Join-Path $build 'windows.exe') $device
} finally {
    Pop-Location
}
