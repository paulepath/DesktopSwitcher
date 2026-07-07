param(
    [string]$InstallDir = "$env:ProgramFiles\DesktopSwitcher",
    [switch]$RemoveLogs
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

$serviceNames = @("EPathDesktopSwitcher", "DesktopSwitcher")

foreach ($serviceName in $serviceNames) {
    $existingService = Get-Service -Name $serviceName -ErrorAction SilentlyContinue

    if ($existingService) {
        if ($existingService.Status -ne "Stopped") {
            Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
            $existingService.WaitForStatus("Stopped", "00:00:30")
        }

        sc.exe delete $serviceName | Out-Null
    }
}

Get-Process -Name "DesktopSwitcher.Agent" -ErrorAction SilentlyContinue | Stop-Process -Force

if (Test-Path $InstallDir) {
    Remove-Item -LiteralPath $InstallDir -Recurse -Force
}

if ($RemoveLogs) {
    $logRoot = Join-Path $env:ProgramData "DesktopSwitcher"
    if (Test-Path $logRoot) {
        Remove-Item -LiteralPath $logRoot -Recurse -Force
    }
}

Write-Host "EPath Desktop Switcher uninstalled."
