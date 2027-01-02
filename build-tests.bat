@echo off
setlocal EnableDelayedExpansion

REM Win7Note Self-Tests Build Script

set "CSC=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo ERROR: csc.exe not found at %CSC%
    exit /b 1
)

echo Building Win7Note Self-Tests...

REM Collect all source files from main project
set "MAIN_SRC="
for /r "src\Win7Note" %%f in (*.cs) do (
    set "MAIN_SRC=!MAIN_SRC! "%%f""
)

REM Collect test source files
set "TEST_SRC="
for /r "tests\Win7Note.SelfTests" %%f in (*.cs) do (
    set "TEST_SRC=!TEST_SRC! "%%f""
)

REM Compile main project as library
echo Compiling main project...
%CSC% /nologo /target:library /optimize+ /debug- ^
    /r:System.Web.Extensions.dll /r:Microsoft.VisualBasic.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ^
    /out:Win7Note.dll ^
    %MAIN_SRC%

if errorlevel 1 (
    echo MAIN BUILD FAILED
    exit /b 1
)

echo Main library built.

REM Compile test project as exe referencing the library
echo Compiling tests...
%CSC% /nologo /target:exe /optimize+ /debug- ^
    /r:System.Web.Extensions.dll /r:Microsoft.VisualBasic.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Win7Note.dll ^
    /out:Win7Note.SelfTests.exe ^
    %TEST_SRC%

if errorlevel 1 (
    echo TEST BUILD FAILED
    exit /b 1
)

echo.
echo Self-tests built successfully!
echo Output: %CD%\Win7Note.SelfTests.exe

endlocal