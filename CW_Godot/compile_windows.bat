@echo off
rem Installs what the build needs (if missing) and compiles the game for Windows:
rem   build\windows\CWRecomp.exe (+ CWRecomp.pck and data_CWRecomp_windows_x86_64\)
rem
rem   compile_windows.bat            release build
rem   compile_windows.bat debug      debug build (console output, debug checks)
rem
rem What it installs, without admin rights, only when missing:
rem   - .NET SDK 10 (the game's C#)                       -> %LOCALAPPDATA%\Microsoft\dotnet (dotnet-install.ps1)
rem   - Godot .NET editor, the version in CWRecomp.csproj  -> CW_Godot\.tools\ (used when %GODOT% is not set)
rem   - Godot's .NET export templates for that version    -> %APPDATA%\Godot\export_templates\<ver>.stable.mono
rem Needs Windows 10 1803 or later (curl.exe and tar.exe come with it).
rem
rem The game's assets (assets\, data\, levels\) are not in git: compile from a working copy that has them. The export
rem is big (several GB): keep ~15 GB free. The first run imports the whole project, which takes a long time.
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0"
set "HERE=%CD%"
set "TOOLS=%HERE%\.tools"

set "MODE=release"
set "CONF=ExportRelease"
if /i "%~1"=="debug" ( set "MODE=debug" & set "CONF=Debug" )

rem Godot version from CWRecomp.csproj (Sdk="Godot.NET.Sdk/4.7.2")
set "VER="
for /f "usebackq delims=" %%v in (`powershell -NoProfile -Command "if ((Get-Content CWRecomp.csproj -Raw) -match 'Godot\.NET\.Sdk/([0-9.]+)') { $Matches[1] }"`) do set "VER=%%v"
if not defined VER ( echo [compile] can't read the Godot version from CWRecomp.csproj & exit /b 1 )

rem --- .NET SDK 10 ---
set "HAVE_NET="
where dotnet >nul 2>nul && for /f %%s in ('dotnet --list-sdks 2^>nul ^| findstr /b "10."') do set "HAVE_NET=1"
if not defined HAVE_NET (
  set "DOTNET_ROOT=%LOCALAPPDATA%\Microsoft\dotnet"
  set "PATH=%LOCALAPPDATA%\Microsoft\dotnet;!PATH!"
  if exist "%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" for /f %%s in ('"%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" --list-sdks 2^>nul ^| findstr /b "10."') do set "HAVE_NET=1"
)
if not defined HAVE_NET (
  echo [compile] installing the .NET 10 SDK into %LOCALAPPDATA%\Microsoft\dotnet
  powershell -NoProfile -ExecutionPolicy Bypass -Command "$f=Join-Path $env:TEMP 'dotnet-install.ps1'; Invoke-WebRequest https://dot.net/v1/dotnet-install.ps1 -OutFile $f; & $f -Channel 10.0 -InstallDir (Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet')" || goto :fail
)
for /f %%v in ('dotnet --version') do echo [compile] dotnet %%v

rem --- Godot .NET editor (console build, so its output shows here) ---
if not defined GODOT (
  set "GODOT=%TOOLS%\godot-%VER%\Godot_v%VER%-stable_mono_win64\Godot_v%VER%-stable_mono_win64_console.exe"
  if not exist "!GODOT!" (
    echo [compile] downloading Godot %VER% .NET
    if not exist "%TOOLS%" mkdir "%TOOLS%"
    curl.exe -fL --progress-bar -o "%TOOLS%\godot-%VER%.zip" "https://github.com/godotengine/godot/releases/download/%VER%-stable/Godot_v%VER%-stable_mono_win64.zip" || goto :fail
    if exist "%TOOLS%\godot-%VER%" rmdir /s /q "%TOOLS%\godot-%VER%"
    mkdir "%TOOLS%\godot-%VER%"
    tar.exe -xf "%TOOLS%\godot-%VER%.zip" -C "%TOOLS%\godot-%VER%" || goto :fail
    del "%TOOLS%\godot-%VER%.zip"
  )
)
if not exist "%GODOT%" ( echo [compile] Godot not found: %GODOT% & goto :fail )
echo [compile] godot %GODOT%

rem --- export templates ---
set "TPL=%APPDATA%\Godot\export_templates\%VER%.stable.mono"
if not exist "%TPL%\windows_release_x86_64.exe" (
  echo [compile] downloading Godot %VER% .NET export templates
  if not exist "%TOOLS%" mkdir "%TOOLS%"
  curl.exe -fL --progress-bar -o "%TOOLS%\templates-%VER%.tpz" "https://github.com/godotengine/godot/releases/download/%VER%-stable/Godot_v%VER%-stable_mono_export_templates.tpz" || goto :fail
  if exist "%TOOLS%\templates" rmdir /s /q "%TOOLS%\templates"
  tar.exe -xf "%TOOLS%\templates-%VER%.tpz" -C "%TOOLS%" || goto :fail
  if not exist "%TPL%" mkdir "%TPL%"
  xcopy /e /i /y /q "%TOOLS%\templates" "%TPL%" >nul || goto :fail
  rmdir /s /q "%TOOLS%\templates"
  del "%TOOLS%\templates-%VER%.tpz"
)

rem --- compile ---
if not exist "assets" echo [compile] warning: assets\ is missing: the build will lack the game's assets
if not exist "data\unity" echo [compile] warning: data\unity\ is missing: the build will lack the game's assets
echo [compile] building the C# code
dotnet build CWRecomp.csproj -c %CONF% -v quiet -nologo || goto :fail
echo [compile] importing the project (slow the first time)
"%GODOT%" --headless --path "%HERE%" --import || goto :fail
set "OUT=%HERE%\build\windows"
if not exist "%OUT%" mkdir "%OUT%"
echo [compile] exporting (%MODE%) to %OUT%
"%GODOT%" --headless --path "%HERE%" --export-%MODE% "Client (Windows)" "%OUT%\CWRecomp.exe"
if not exist "%OUT%\CWRecomp.exe" ( echo [compile] export failed: no %OUT%\CWRecomp.exe & goto :fail )
echo [compile] done: %OUT%\CWRecomp.exe
exit /b 0

:fail
echo [compile] failed
exit /b 1
