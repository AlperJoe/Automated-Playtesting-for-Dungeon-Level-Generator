@echo off
rem Builds the tool on Windows with the Visual Studio C++ tools.
rem   build.cmd        build, and copy ls_bridge.dll into the Unity project
rem   build.cmd run    build, then open the tool
rem   build.cmd test   build, then run the tests (the tool and the Unity bridge)
setlocal
cd /d "%~dp0"

rem Load the C++ compiler and CMake only if this terminal does not have them yet.
where cl >nul 2>nul && where cmake >nul 2>nul && goto build
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%VSWHERE%" goto no_vs
rem Pick a Visual Studio install that has both the C++ compiler and CMake.
rem A Visual Studio install from Unity may have the compiler without CMake.
set "VSDIR="
for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 Microsoft.VisualStudio.Component.VC.CMake.Project -property installationPath`) do set "VSDIR=%%i"
if not defined VSDIR goto no_vs
call "%VSDIR%\Common7\Tools\VsDevCmd.bat" -arch=x64 -host_arch=x64 -no_logo
where cl >nul 2>nul || goto no_vs
where cmake >nul 2>nul || goto no_vs

:build
if not exist build\build.ninja cmake -S . -B build -G Ninja
if errorlevel 1 goto failed
cmake --build build
if errorlevel 1 goto failed

rem Copy the LevelScript bridge into the Unity project. Unity keeps the DLL
rem locked while it is open, so a new DLL can only be copied with Unity closed.
if not exist unity\Assets\Plugins\x86_64 mkdir unity\Assets\Plugins\x86_64
fc /b build\ls_bridge.dll unity\Assets\Plugins\x86_64\ls_bridge.dll >nul 2>nul || copy /y build\ls_bridge.dll unity\Assets\Plugins\x86_64\ >nul 2>nul || echo Unity is open, so the Unity project still has the old ls_bridge.dll. Close Unity and run build.cmd again.

if /i "%~1"=="run" build\playtester.exe
if /i "%~1"=="test" (
    build\tool_tests.exe
    if errorlevel 1 exit /b 1
    build\bridge_tests.exe
)
exit /b %errorlevel%

:no_vs
echo Could not find the Visual Studio C++ tools. See "Build on Windows" in README.md.
exit /b 1

:failed
echo Build failed.
exit /b 1
