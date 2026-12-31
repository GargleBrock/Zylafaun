# build-dll.ps1 — compile ZyClapHost.dll (the D238 format-neutral plugin-host DLL)
# with MSVC, then copy it to lib\ClapHost\ZyClapHost.dll (the committed binary the
# csproj copies beside Zylafaun.exe, the FluidSynth pattern).

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = Split-Path -Parent (Split-Path -Parent $here)

$vswhere = "C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path $vswhere)) { throw "vswhere.exe not found - install VS Build Tools" }
$vs = & $vswhere -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -latest -property installationPath
if (-not $vs) { throw "No VC toolset found - install the VS Build Tools C++ workload" }
$vcvars = Join-Path $vs "VC\Auxiliary\Build\vcvars64.bat"

$buildDir = Join-Path $here "build"
if (-not (Test-Path $buildDir)) { New-Item -ItemType Directory $buildDir | Out-Null }

cmd /c "set `"PATH=%PATH%;C:\Program Files (x86)\Microsoft Visual Studio\Installer`" && call `"$vcvars`" >nul && cd /d `"$buildDir`" && cl /nologo /std:c++17 /O2 /EHsc /W4 /D_CRT_SECURE_NO_WARNINGS /LD `"$here\src\zy_clap_host.cpp`" /Fe:ZyClapHost.dll && exit /b 0"
if ($LASTEXITCODE -ne 0) { throw "cl.exe failed with exit code $LASTEXITCODE" }

$libDir = Join-Path $repo "lib\ClapHost"
if (-not (Test-Path $libDir)) { New-Item -ItemType Directory $libDir | Out-Null }
Copy-Item (Join-Path $buildDir "ZyClapHost.dll") (Join-Path $libDir "ZyClapHost.dll") -Force
Write-Host "built and copied to $libDir\ZyClapHost.dll"
