@echo off
rem Builds the EVA Control sound module (EvaApo.dll) and its offline test host (EvaApoTest.exe).
rem Usage: build.cmd <output folder> <RNNoise folder (already prepared by build.ps1)>
rem Needs: Visual Studio 2022 (or Build Tools) with "Desktop development with C++" and a Windows 10/11 SDK.
setlocal
set OUT=%~1
set RN=%~2
if "%OUT%"=="" set OUT=%~dp0..\build\engine
if "%RN%"=="" set RN=%~dp0..\build\rnnoise

set VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe
if not exist "%VSWHERE%" ( echo Visual Studio / Build Tools not found. & exit /b 1 )
for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set VS=%%i
if "%VS%"=="" ( echo The C++ build tools are not installed in Visual Studio. & exit /b 1 )
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1

if not exist "%OUT%\rn" mkdir "%OUT%\rn"
set SRC=%~dp0src
set CFLAGS=/nologo /std:c++17 /O2 /EHsc /W4 /WX /permissive- /MT /DUNICODE /D_UNICODE /DNDEBUG /wd4815

rem RNNoise (BSD, Xiph.Org / Mozilla): third-party C code, built with its own (quiet) warning level.
cl /nologo /c /O2 /MT /W0 /DNDEBUG /D_USE_MATH_DEFINES /D_CRT_SECURE_NO_WARNINGS /I"%RN%\include" ^
   "%RN%\src\denoise.c" "%RN%\src\rnn.c" "%RN%\src\rnn_data.c" "%RN%\src\pitch.c" "%RN%\src\kiss_fft.c" "%RN%\src\celt_lpc.c" ^
   /Fo"%OUT%\rn\\" || exit /b 1

cl %CFLAGS% /I"%RN%\include" /LD "%SRC%\apo.cpp" "%OUT%\rn\*.obj" /Fo"%OUT%\\" /Fe"%OUT%\EvaApo.dll" /link /DEF:"%SRC%\EvaApo.def" ^
   AudioBaseProcessingObjectV140.lib audiomediatypecrt.lib audioeng.lib ole32.lib oleaut32.lib propsys.lib advapi32.lib || exit /b 1

cl %CFLAGS% "%~dp0test\host.cpp" /Fo"%OUT%\\" /Fe"%OUT%\EvaApoTest.exe" /link audiomediatypecrt.lib ole32.lib || exit /b 1
echo ENGINE BUILD OK
