# Builds native\x64\MotdWeb.dll, the mod's in-game browser, and with -Test also out\bench.exe, which
# shows what it does without the game (see README.md).
#
#   build.ps1 [-Out <folder for the DLL>] [-Test]
#
# Needs Visual Studio 2022 or its Build Tools with "Desktop development with C++". Microsoft's
# WebView2 SDK is fetched the first time.
param([string]$Out = "$PSScriptRoot\..\..\native\x64", [switch]$Test)
$ErrorActionPreference = 'Stop'
$version = '1.0.3800.47'

$sdk = "$PSScriptRoot\packages\Microsoft.Web.WebView2.$version"
if (-not (Test-Path "$sdk\build\native\include\WebView2.h")) {
    New-Item -ItemType Directory -Force $sdk | Out-Null
    $zip = "$sdk.zip"
    Invoke-WebRequest "https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/$version" -OutFile $zip -UseBasicParsing
    Expand-Archive $zip $sdk -Force
    Remove-Item $zip
}

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs = & $vswhere -latest -products * -version '[17.0,)' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath | Select-Object -First 1
if (-not $vs) { throw 'No Visual Studio 2022 with the C++ tools found.' }

$obj = "$PSScriptRoot\out\obj"
New-Item -ItemType Directory -Force $obj, $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$flags = '/nologo /std:c++17 /EHa /O2 /MT /W4 /wd4100 /utf-8 /permissive- /MP /DUNICODE /D_UNICODE /DWIN32_LEAN_AND_MEAN /DNOMINMAX'
# /MT: the DLL brings its C++ runtime along. The game doesn't need Microsoft's to be installed, so not everybody has it.
$libs = 'WebView2LoaderStatic.lib windowsapp.lib CoreMessaging.lib d3d11.lib dxgi.lib user32.lib ole32.lib shlwapi.lib windowscodecs.lib advapi32.lib version.lib'
$lines = @(
    '@echo off'
    "set PATH=%PATH%;${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
    "call `"$vs\VC\Auxiliary\Build\vcvars64.bat`" >nul || exit /b 1"
    "cl $flags /I`"$sdk\build\native\include`" /Fo`"$obj\\`" /LD `"$PSScriptRoot\src\*.cpp`" /Fe`"$obj\MotdWeb.dll`" /link /INCREMENTAL:NO /OPT:REF /OPT:ICF /LIBPATH:`"$sdk\build\native\x64`" $libs || exit /b 1"
)
if ($Test) { $lines += "cl $flags /Fo`"$obj\\`" `"$PSScriptRoot\test\bench.cpp`" /Fe`"$PSScriptRoot\out\bench.exe`" /link /INCREMENTAL:NO d3d11.lib dxgi.lib user32.lib advapi32.lib ole32.lib winmm.lib dwmapi.lib || exit /b 1" }
Set-Content "$obj\build.cmd" $lines -Encoding Oem
& cmd.exe /c "$obj\build.cmd"
if ($LASTEXITCODE) { throw 'The build failed.' }
Copy-Item "$obj\MotdWeb.dll" $Out -Force
"{0}  {1:N0} bytes" -f "$Out\MotdWeb.dll", (Get-Item "$Out\MotdWeb.dll").Length
