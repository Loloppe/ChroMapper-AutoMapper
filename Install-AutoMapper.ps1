<#
.SYNOPSIS
    Installs Builds\Dev\AutoMapper.dll into the ChroMapper Dev Plugins folder (Windows PowerShell 5.1).
    - Target is the configured ChroMapper Dev directory; every path is checked; Stable is never touched.
    - Stops if ChroMapper Dev is missing or running.
    - Stops if a foreign "Automapper.dll" (e.g. Loloppe's plugin) is in the Dev Plugins folder:
      on Windows it would have the same file name.
    - Backs up an existing AutoMapper.dll to Backups\Plugins\Dev (outside Plugins: ChroMapper loads
      every *.dll in Plugins recursively, so backups must never be stored there).
.EXAMPLE
    .\Install-AutoMapper.ps1
#>
[CmdletBinding()]
param()

. (Join-Path $PSScriptRoot 'AutoMapper.Common.ps1')

Write-AMStep 'Install AutoMapper into ChroMapper Dev'
Assert-AMDevInstallation

$source = Join-Path $script:AMRoot 'Builds\Dev\AutoMapper.dll'
if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Build not found: $source  (run .\Build-AutoMapper.ps1 first)" }
if (-not (Test-AMIsOurDll $source)) { throw "Refusing: $source is not an AutoMapper Dev build." }

$destination = Join-Path $script:AMDevPlugins 'AutoMapper.dll'
Assert-AMDevTarget $destination

if (Test-AMDevRunning) { throw 'ChroMapper Dev is running. Close it and run this script again.' }

$existing = @(Get-ChildItem -LiteralPath $script:AMDevPlugins -Filter '*.dll' -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -ieq 'AutoMapper.dll' })
$foreign = @($existing | Where-Object { -not (Test-AMIsOurDll $_.FullName) })
if ($foreign.Count -gt 0) {
    $list = ($foreign | ForEach-Object { $_.FullName }) -join "`n"
    throw "A different Automapper.dll is installed in ChroMapper Dev:`n$list`nNothing was changed. Move it out manually if you want to use this AutoMapper."
}

$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$backupDir = Join-Path $script:AMRoot 'Backups\Plugins\Dev'
if (-not (Test-Path -LiteralPath $backupDir)) { New-Item -ItemType Directory -Path $backupDir | Out-Null }

$backupIndex = 0
foreach ($file in $existing) {
    $backupIndex++
    Assert-AMDevTarget $file.FullName
    $backup = Join-Path $backupDir ("{0}_{1}_AutoMapper.dll" -f $stamp, $backupIndex)
    Copy-Item -LiteralPath $file.FullName -Destination $backup
    Write-AMOk "backup: $($file.FullName) -> $backup"
    if ($file.FullName -ne $destination) {
        Remove-Item -LiteralPath $file.FullName -Force
        Write-AMWarn "removed duplicate in subfolder: $($file.FullName)"
    }
}

Copy-Item -LiteralPath $source -Destination $destination -Force
$srcHash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
$dstHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
if ($srcHash -ne $dstHash) { throw 'Copy verification failed (hash mismatch).' }

$info = Get-Item -LiteralPath $destination
Write-AMOk ("installed: {0} ({1:N0} bytes)" -f $info.FullName, $info.Length)
Write-Host "     Settings file (created on first change): $(Join-Path $script:AMDevDataDir 'settings.json')"
