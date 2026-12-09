<#
.SYNOPSIS
    Creates a ZIP backup of source, documentation and scripts in Backups\ (Windows PowerShell 5.1).
.EXAMPLE
    .\Backup-AutoMapper.ps1 -Label "before-v0.2.0"
#>
[CmdletBinding()]
param(
    [string]$Label = 'manual'
)

$ErrorActionPreference = 'Stop'
$script:AMRoot = $PSScriptRoot
function Write-AMOk([string]$Text) { Write-Host "OK   $Text" -ForegroundColor Green }

$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$safeLabel = $Label -replace '[^A-Za-z0-9._-]', '_'
$backupDir = Join-Path $script:AMRoot 'Backups'
if (-not (Test-Path -LiteralPath $backupDir)) { New-Item -ItemType Directory -Path $backupDir | Out-Null }

$staging = Join-Path $env:TEMP "AutoMapperBackup_$stamp"
New-Item -ItemType Directory -Path $staging | Out-Null
try {
    $sourceDest = Join-Path $staging 'Source'
    New-Item -ItemType Directory -Path $sourceDest | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $script:AMRoot 'Source') -Force |
        Where-Object { $_.Name -notin @('obj', 'bin') } |
        Copy-Item -Destination $sourceDest -Recurse -Force

    foreach ($dir in 'Documentation', 'Tools') {
        $p = Join-Path $script:AMRoot $dir
        if (Test-Path -LiteralPath $p) { Copy-Item -LiteralPath $p -Destination $staging -Recurse -Force }
    }
    Get-ChildItem -LiteralPath $script:AMRoot -File | Copy-Item -Destination $staging -Force

    $zip = Join-Path $backupDir ("AutoMapper_{0}_{1}.zip" -f $stamp, $safeLabel)
    Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zip -Force
    Write-AMOk "backup created: $zip"
}
finally {
    Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
}
