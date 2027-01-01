@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo .NET Framework C# compiler not found.
    exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /r:System.Web.Extensions.dll /r:Microsoft.VisualBasic.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /out:"%~dp0Win7Note.exe" "%~dp0Program.cs" "%~dp0Win7Note.cs" "%~dp0NoteWindow.Files.cs" "%~dp0NoteWindow.Editing.cs" "%~dp0NoteWindow.Novel.cs" "%~dp0Core.cs" "%~dp0NovelTools.cs" "%~dp0Models.cs" "%~dp0NativeSpellChecker.cs" "%~dp0SpellCheckDialog.cs" "%~dp0Theme.cs" "%~dp0TrayBar.cs" "%~dp0SelfTests.cs" "%~dp0UIHelpers.cs" "%~dp0IPaletteTarget.cs"
if errorlevel 1 (
    echo Build failed.
    exit /b 1
)
echo Built Win7Note.exe
endlocal
