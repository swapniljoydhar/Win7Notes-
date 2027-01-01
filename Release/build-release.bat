@echo off
REM Win7Note Release Build Script
REM Requires: .NET Framework SDK (csc.exe), Windows SDK (rc.exe)

setlocal EnableDelayedExpansion

set "CSC=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "RC=%ProgramFiles(x86)%\Windows Kits\10\bin\10.0.22621.0\x64\rc.exe"
REM Adjust RC path if needed - check your Windows SDK version

if not exist "%CSC%" (
    echo ERROR: csc.exe not found at %CSC%
    echo Install .NET Framework SDK
    exit /b 1
)

if not exist "!RC!" (
    echo WARNING: rc.exe not found at !RC!
    echo Version resource will not be embedded. Checking alternative locations...
    where rc.exe >nul 2>&1
    if !errorlevel! equ 0 (
        set "RC=rc.exe"
    ) else (
        echo WARNING: rc.exe not found in PATH. Skipping version resource.
        set "RC="
    )
)

echo Building Win7Note Release...

REM Compile the application
%CSC% /nologo /target:winexe /optimize+ /debug- ^
    /r:System.Web.Extensions.dll /r:Microsoft.VisualBasic.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ^
    /win32icon:..\Win7Note.ico ^
    /win32manifest:..\Win7Note.exe.manifest ^
    /out:Win7Note.exe ^
    "..\Program.cs" "..\Win7Note.cs" "..\NoteWindow.Files.cs" "..\NoteWindow.Editing.cs" "..\NoteWindow.Novel.cs" "..\Models.cs" "..\Core.cs" "..\NovelTools.cs" "..\NativeSpellChecker.cs" "..\SpellCheckDialog.cs" "..\Theme.cs" "..\TrayBar.cs" "..\SelfTests.cs" "..\UIHelpers.cs" "..\IPaletteTarget.cs"

if errorlevel 1 (
    echo BUILD FAILED
    exit /b 1
)

echo.
echo Build successful! Win7Note.exe created.

REM Embed version resource if rc.exe available
if defined RC (
    echo Embedding version resource...
    !RC! /r ..\Win7Note.rc Win7Note.exe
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