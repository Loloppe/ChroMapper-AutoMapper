<#
.SYNOPSIS
    Builds AutoMapper.dll against ChroMapper Dev (Windows PowerShell 5.1).
    Output: Builds\Dev\AutoMapper.dll. With -Install it is then copied into ChroMapper Dev only.
.EXAMPLE
    .\Build-AutoMapper.ps1
    .\Build-AutoMapper.ps1 -Install
#>
[CmdletBinding()]
param(
    [switch]$Install
)

. (Join-Path $PSScriptRoot 'AutoMapper.Common.ps1')

Assert-AMDevInstallation
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'dotnet not found. Install the .NET 8 SDK.' }

$project = Join-Path $script:AMRoot 'Automapper.csproj'
Write-AMStep 'Building AutoMapper for ChroMapper Dev'
& dotnet build $project -c Release -nologo "-p:ChroMapperDevDir=$($script:AMDevRoot)"
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit code $LASTEXITCODE)." }

$dll = Join-Path $script:AMRoot 'Builds\Dev\AutoMapper.dll'
$info = Get-Item -LiteralPath $dll
Write-AMOk ("{0} ({1:N0} bytes, {2})" -f $info.FullName, $info.Length, $info.LastWriteTime)

if ($Install) { & (Join-Path $script:AMRoot 'Install-AutoMapper.ps1') }
