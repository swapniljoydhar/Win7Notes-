<#
.SYNOPSIS
    The one canonical build: compiles Win7Note.sln (Release), runs the self-tests,
    and stages dist\Win7Note.exe + the installer for packaging/install.

.PARAMETER SkipTests
    Build and stage without running the self-tests.
#>
param([switch]$SkipTests)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($dotnet) {
    & dotnet build Win7Note.sln -c Release --nologo
} else {
    $msbuild = $null
    foreach ($edition in @("Community", "Professional", "Enterprise", "BuildTools")) {
        $candidate = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\$edition\MSBuild\Current\Bin\MSBuild.exe"
        if (Test-Path $candidate) { $msbuild = $candidate; break }
    }
    if (-not $msbuild) { throw "Neither the .NET SDK (dotnet) nor VS2022 MSBuild was found. Install one of them, then re-run." }
    & $msbuild Win7Note.sln /p:Configuration=Release /nologo
}
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit $LASTEXITCODE)." }

if (-not $SkipTests) {
    $tests = Join-Path $PSScriptRoot "tests\Win7Note.SelfTests\bin\Release\net472\Win7Note.SelfTests.exe"
    & $tests
    if ($LASTEXITCODE -ne 0) { throw "Self-tests failed (exit $LASTEXITCODE)." }
}

$dist = Join-Path $PSScriptRoot "dist"
New-Item -Path $dist -ItemType Directory -Force | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot "src\Win7Note\bin\Release\net472\Win7Note.exe") -Destination $dist -Force
Copy-Item -Path (Join-Path $PSScriptRoot "packaging\Install-Win7Note.ps1") -Destination $dist -Force

Write-Host ""
Write-Host "Done. Staged for install:"
Write-Host "  $dist\Win7Note.exe"
Write-Host "  $dist\Install-Win7Note.ps1   (run it, optionally with -AllUsers / -RegisterFileAssociation)"
