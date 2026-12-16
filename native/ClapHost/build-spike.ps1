# build-spike.ps1 — compile the ISS-077 spike host (spike/spike_main.cpp) with MSVC.
# Locates the VC toolset via vswhere, enters the x64 environment, runs cl.exe.
# Output: native/ClapHost/spike/spike.exe

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

$vswhere = "C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path $vswhere)) { throw "vswhere.exe not found - install VS Build Tools" }
$vs = & $vswhere -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -latest -property installationPath
if (-not $vs) { throw "No VC toolset found - install the VS Build Tools C++ workload" }

$vcvars = Join-Path $vs "VC\Auxiliary\Build\vcvars64.bat"
$src    = Join-Path $here "spike\spike_main.cpp"
$out    = Join-Path $here "spike\spike.exe"

cmd /c "set `"PATH=%PATH%;C:\Program Files (x86)\Microsoft Visual Studio\Installer`" && call `"$vcvars`" >nul && cd /d `"$here\spike`" && cl /nologo /std:c++17 /O2 /EHsc /W4 /D_CRT_SECURE_NO_WARNINGS spike_main.cpp /Fe:spike.exe && exit /b 0"
if ($LASTEXITCODE -ne 0) { throw "cl.exe failed with exit code $LASTEXITCODE" }
Write-Host "built $out"
