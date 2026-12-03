# Installs the latest Glow for Windows and starts it.
#   irm https://raw.githubusercontent.com/Danielskauge/glow/main/install.ps1 | iex
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$url = 'https://github.com/Danielskauge/glow/releases/latest/download/Glow.exe'
$dir = Join-Path $env:LOCALAPPDATA 'Programs\Glow'
$exe = Join-Path $dir 'Glow.exe'

New-Item -ItemType Directory -Force -Path $dir | Out-Null
Get-Process Glow -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

Write-Host 'Downloading Glow...'
Invoke-WebRequest $url -OutFile $exe -UseBasicParsing
Unblock-File $exe

# Start menu shortcut
$lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'Glow.lnk'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($lnk)
$shortcut.TargetPath = $exe
$shortcut.Save()

# Windows blocks strong tints (deep red) unless this one setting is changed. f.lux sets the same one.
$icm = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM'
$range = (Get-ItemProperty $icm -Name GdiIcmGammaRange -ErrorAction SilentlyContinue).GdiIcmGammaRange
if ($range -ne 256) {
    $answer = Read-Host 'Unlock deep red? Windows will ask for admin permission once. [Y/n]'
    if ($answer -notmatch '^[nN]') {
        try {
            $p = Start-Process reg.exe -Verb RunAs -Wait -PassThru -WindowStyle Hidden -ArgumentList `
                'add "HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM" /v GdiIcmGammaRange /t REG_DWORD /d 256 /f /reg:64'
            if ($p.ExitCode -eq 0) { Write-Host 'Deep red unlocked. Sign out and back in for it to take effect.' }
        } catch {
            Write-Host 'Skipped. You can unlock it later from Glow Settings.'
        }
    }
}

Start-Process $exe -ArgumentList '--first-run'
Write-Host "Installed Glow. Look for the orange dot in the taskbar tray (click ^ if it's hidden)."
if (Get-Process flux -ErrorAction SilentlyContinue) {
    Write-Host 'Note: f.lux is running. Quit it, or the two apps will fight over your screen colours.'
}
