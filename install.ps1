param(
    [string]$InstallDir = "$env:ProgramFiles\DesktopSwitcher",
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

function Assert-Admin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw "Run this script from an elevated PowerShell session."
    }
}

Assert-Admin

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$serviceName = "EPathDesktopSwitcher"
$legacyServiceName = "DesktopSwitcher"
$logDir = Join-Path $env:ProgramData "DesktopSwitcher\logs"

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

& icacls $logDir /grant "*S-1-5-32-545:(OI)(CI)M" | Out-Null

foreach ($name in @($serviceName, $legacyServiceName)) {
    $service = Get-Service -Name $name -ErrorAction SilentlyContinue
    if ($service -and $service.Status -ne "Stopped") {
        Stop-Service -Name $name -Force -ErrorAction SilentlyContinue
        $service.WaitForStatus("Stopped", "00:00:30")
    }
}

Get-Process -Name "DesktopSwitcher.Agent" -ErrorAction SilentlyContinue | Stop-Process -Force

dotnet publish (Join-Path $root "DesktopSwitcher.Agent\DesktopSwitcher.Agent.csproj") `
    -c $Configuration `
    -p:Platform=x64 `
    -r win-x64 `
    --self-contained false `
    -o $InstallDir

dotnet publish (Join-Path $root "DesktopSwitcher.Service\DesktopSwitcher.Service.csproj") `
    -c $Configuration `
    -p:Platform=x64 `
    -r win-x64 `
    --self-contained false `
    -o $InstallDir

foreach ($name in @($serviceName, $legacyServiceName)) {
    $service = Get-Service -Name $name -ErrorAction SilentlyContinue
    if ($service) {
        sc.exe delete $name | Out-Null
        Start-Sleep -Seconds 2
    }
}

$serviceExe = Join-Path $InstallDir "DesktopSwitcher.Service.exe"
New-Service `
    -Name $serviceName `
    -BinaryPathName "`"$serviceExe`"" `
    -DisplayName "EPath Desktop Switcher" `
    -Description "Starts hidden per-user agents for EPath Ctrl+Alt virtual desktop switching." `
    -StartupType Automatic

Start-Service -Name $serviceName

Write-Host "EPath Desktop Switcher installed to $InstallDir"
Write-Host "Logs: $logDir\DesktopSwitcher.log"
