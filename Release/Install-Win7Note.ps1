<#
.SYNOPSIS
    Win7Note Installer
.DESCRIPTION
    Installs Win7Note - a lightweight sticky-note widget for Windows 11
.NOTES
    Run as Administrator for all-users install, or without for current user.
#>

param(
    [switch]$AllUsers,
    [switch]$Uninstall,
    [string]$InstallDir = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$AppName = "Win7Note"
$ExeName = "Win7Note.exe"
$Version = "1.0.0.0"
$Publisher = "Win7Note"

# Determine install directory
if (-not $InstallDir) {
    if ($AllUsers) {
        $InstallDir = "C:\Program Files\$AppName"
    } else {
        $InstallDir = Join-Path $env:LOCALAPPDATA "$AppName"
    }
}

$ExePath = Join-Path $InstallDir $ExeName
$StartMenuDir = if ($AllUsers) { "C:\ProgramData\Microsoft\Windows\Start Menu\Programs\$AppName" } else { Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\$AppName" }
$ShortcutPath = Join-Path $StartMenuDir "$AppName.lnk"
$UninstallKey = if ($AllUsers) { "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\$AppName" } else { "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppName" }
$RunKey = if ($AllUsers) { "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" } else { "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" }
$FileAssocKey = if ($AllUsers) { "HKLM:\Software\Classes" } else { "HKCU:\Software\Classes" }

function Write-Log {
    param([string]$Message)
    $timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    Write-Host "[$timestamp] $Message"
}

function Create-Shortcut {
    param([string]$TargetPath, [string]$ShortcutPath, [string]$Description = "", [string]$Arguments = "", [string]$IconPath = "")
    $wsh = New-Object -ComObject WScript.Shell
    $shortcut = $wsh.CreateShortcut($ShortcutPath)
    $shortcut.TargetPath = $TargetPath
    $shortcut.Arguments = $Arguments
    $shortcut.Description = $Description
    if ($IconPath) { $shortcut.IconLocation = $IconPath }
    $shortcut.Save()
}

function Install-FileAssociations {
    # .md files
    $ext = ".md"
    $progId = "Win7Note.Markdown"
    New-Item -Path "$FileAssocKey\$ext" -Force | Out-Null
    Set-ItemProperty -Path "$FileAssocKey\$ext" -Name "(default)" -Value $progId
    New-Item -Path "$FileAssocKey\$progId" -Force | Out-Null
    Set-ItemProperty -Path "$FileAssocKey\$progId" -Name "(default)" -Value "Markdown Document"
    New-Item -Path "$FileAssocKey\$progId\DefaultIcon" -Force | Out-Null
    Set-ItemProperty -Path "$FileAssocKey\$progId\DefaultIcon" -Name "(default)" -Value "`"$ExePath`",0"
    New-Item -Path "$FileAssocKey\$progId\shell\open\command" -Force | Out-Null
    Set-ItemProperty -Path "$FileAssocKey\$progId\shell\open\command" -Name "(default)" -Value "`"$ExePath`" `"%1`""

    # .txt files (optional, be careful)
    # $ext = ".txt"
    # $progId = "Win7Note.Text"
    # ... similar ...

    Write-Log "File associations registered"
}

function Remove-FileAssociations {
    $ext = ".md"
    $progId = "Win7Note.Markdown"
    Remove-Item -Path "$FileAssocKey\$ext" -Recurse -ErrorAction SilentlyContinue
    Remove-Item -Path "$FileAssocKey\$progId" -Recurse -ErrorAction SilentlyContinue
    Write-Log "File associations removed"
}

if ($Uninstall) {
    Write-Log "Uninstalling $AppName..."

    # Remove startup entry
    Remove-ItemProperty -Path $RunKey -Name $AppName -ErrorAction SilentlyContinue

    # Remove shortcuts
    Remove-Item -Path $ShortcutPath -ErrorAction SilentlyContinue
    Remove-Item -Path $StartMenuDir -Recurse -ErrorAction SilentlyContinue

    # Remove file associations
    Remove-FileAssociations

    # Remove uninstall registry key
    Remove-Item -Path $UninstallKey -Recurse -ErrorAction SilentlyContinue

    # Remove install directory
    if (Test-Path $InstallDir) {
        Remove-Item -Path $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
    }

    Write-Log "$AppName uninstalled successfully"
    exit 0
}

# ===== INSTALL =====
Write-Log "Installing $AppName v$Version to $InstallDir..."

# Create install directory
New-Item -Path $InstallDir -ItemType Directory -Force | Out-Null

# Copy executable
$sourceExe = Join-Path $PSScriptRoot "Win7Note.exe"
if (-not (Test-Path $sourceExe)) {
    Write-Error "Source exe not found at $sourceExe"
    exit 1
}
Copy-Item -Path $sourceExe -Destination $ExePath -Force
Write-Log "Copied executable to $ExePath"

# Copy manifest
$sourceManifest = Join-Path $PSScriptRoot "Win7Note.exe.manifest"
if (Test-Path $sourceManifest) {
    Copy-Item -Path $sourceManifest -Destination "$InstallDir\Win7Note.exe.manifest" -Force
}

# Copy icon
$sourceIcon = Join-Path $PSScriptRoot "Win7Note.ico"
if (Test-Path $sourceIcon) {
    Copy-Item -Path $sourceIcon -Destination "$InstallDir\Win7Note.ico" -Force
}

# Keep a local uninstaller so Add/Remove Programs still works if the Release folder is moved or deleted
$installedInstaller = Join-Path $InstallDir "Install-Win7Note.ps1"
Copy-Item -LiteralPath $PSCommandPath -Destination $installedInstaller -Force

# Create Start Menu shortcut
New-Item -Path $StartMenuDir -ItemType Directory -Force | Out-Null
Create-Shortcut -TargetPath $ExePath -ShortcutPath $ShortcutPath -Description "Win7Note - Lightweight sticky-note widget" -IconPath $ExePath
Write-Log "Created Start Menu shortcut"

# Register auto-start (optional, user can enable in app)
# Set-ItemProperty -Path $RunKey -Name $AppName -Value "`"$ExePath`" --tray" -Force

# File associations
Install-FileAssociations

# Uninstall registry key
New-Item -Path $UninstallKey -Force | Out-Null
Set-ItemProperty -Path $UninstallKey -Name "DisplayName" -Value $AppName
Set-ItemProperty -Path $UninstallKey -Name "DisplayVersion" -Value $Version
Set-ItemProperty -Path $UninstallKey -Name "Publisher" -Value $Publisher
$uninstallScope = if ($AllUsers) { " -AllUsers" } else { "" }
Set-ItemProperty -Path $UninstallKey -Name "UninstallString" -Value "powershell -ExecutionPolicy Bypass -File `"$installedInstaller`" -Uninstall$uninstallScope"
Set-ItemProperty -Path $UninstallKey -Name "DisplayIcon" -Value "$ExePath,0"
Set-ItemProperty -Path $UninstallKey -Name "NoModify" -Value 1 -Type DWord
Set-ItemProperty -Path $UninstallKey -Name "NoRepair" -Value 1 -Type DWord
Set-ItemProperty -Path $UninstallKey -Name "EstimatedSize" -Value ((Get-Item $ExePath).Length / 1KB) -Type DWord

Write-Log "$AppName installed successfully to $InstallDir"
Write-Log "Run from Start Menu or run: $ExePath"