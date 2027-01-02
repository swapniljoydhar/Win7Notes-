@echo off
setlocal EnableDelayedExpansion

REM Win7Note Modern Build Script
REM Requires: .NET Framework SDK (csc.exe), Windows SDK (rc.exe)

set "CSC=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "RC=%ProgramFiles(x86)%\Windows Kits\10\bin\10.0.22621.0\x64\rc.exe"

if not exist "%CSC%" (
    echo ERROR: csc.exe not found at %CSC%
    echo Install .NET Framework SDK
    exit /b 1
)

if not exist "!RC!" (
    echo WARNING: rc.exe not found at !RC!
    where rc.exe >nul 2>&1
    if !errorlevel! equ 0 (
        set "RC=rc.exe"
    ) else (
        echo WARNING: rc.exe not found in PATH. Skipping version resource.
        set "RC="
    )
)

echo Building Win7Note Release...

REM Collect all source files
set "SRC_FILES="
for /r "src\Win7Note" %%f in (*.cs) do (
    set "SRC_FILES=!SRC_FILES! "%%f""
)

echo Source files found: %SRC_FILES%

REM Compile
%CSC% /nologo /target:winexe /optimize+ /debug- ^
    /r:System.Web.Extensions.dll /r:Microsoft.VisualBasic.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ^
    /win32icon:src\Win7Note\Assets\Win7Note.ico ^
    /win32manifest:src\Win7Note\Assets\Win7Note.exe.manifest ^
    /out:Win7Note.exe ^
    %SRC_FILES%

if errorlevel 1 (
    echo BUILD FAILED
    exit /b 1
)

echo.
echo Build successful! Win7Note.exe created.

REM Embed version resource if rc.exe available
if defined RC (
    echo Embedding version resource...
    !RC! /r src\Win7Note\Win7Note.rc Win7Note.exe
    if errorlevel 1 (
        echo WARNING: Failed to embed version resource
    ) else (
        echo Version resource embedded.
    )
)

echo.
echo Release build complete!
echo Output: %CD%\Win7Note.exe

endlocal