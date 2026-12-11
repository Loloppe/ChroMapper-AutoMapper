<#
.SYNOPSIS
    Shared paths and safety checks for all AutoMapper scripts (Windows PowerShell 5.1).
    Dot-source it:  . (Join-Path $PSScriptRoot 'AutoMapper.Common.ps1')

    SAFETY RULES
    - The ONLY install target is the explicitly configured ChroMapper Dev Plugins folder.
    - Any path that is not inside that folder, or that contains "Stable", is rejected.
    - If the Dev folder does not exist, the scripts stop. They never fall back to another folder.
#>

$ErrorActionPreference = 'Stop'

$script:AMRoot          = $PSScriptRoot
if (-not $env:CHROMAPPER_DEV_DIR) { throw 'Set CHROMAPPER_DEV_DIR to your ChroMapper Dev installation root (containing chromapper). See README.md.' }
$script:AMDevRoot = [System.IO.Path]::GetFullPath($env:CHROMAPPER_DEV_DIR)
if ($script:AMDevRoot -match '(?i)stable') { throw 'Stable is not supported.' }
$script:AMDevApp        = Join-Path $script:AMDevRoot 'chromapper'
$script:AMDevExe        = Join-Path $script:AMDevApp 'ChroMapper.exe'
$script:AMDevManaged    = Join-Path $script:AMDevApp 'ChroMapper_Data\Managed'
$script:AMDevPlugins    = Join-Path $script:AMDevApp 'Plugins'
$script:AMDevDataDir    = Join-Path $script:AMDevPlugins 'AutoMapper'

function Write-AMStep([string]$Text) { Write-Host ''; Write-Host "=== $Text ===" -ForegroundColor Cyan }
function Write-AMOk([string]$Text)   { Write-Host "OK   $Text" -ForegroundColor Green }
function Write-AMWarn([string]$Text) { Write-Host "WARN $Text" -ForegroundColor Yellow }

function Assert-AMDevInstallation {
    if (-not (Test-Path -LiteralPath $script:AMDevExe -PathType Leaf)) {
        throw "ChroMapper Dev not found at '$script:AMDevExe'. Stopping (no other folder is used)."
    }
    if (-not (Test-Path -LiteralPath (Join-Path $script:AMDevManaged 'Main.dll') -PathType Leaf)) {
        throw "ChroMapper Dev Main.dll not found in '$script:AMDevManaged'. Stopping."
    }
    if (-not (Test-Path -LiteralPath $script:AMDevPlugins -PathType Container)) {
        throw "ChroMapper Dev Plugins folder not found: '$script:AMDevPlugins'. Stopping."
    }
}

# Throws unless $Path is inside the ChroMapper Dev Plugins folder and has nothing to do with Stable.
function Assert-AMDevTarget([string]$Path) {
    $full = [System.IO.Path]::GetFullPath($Path)
    $plugins = [System.IO.Path]::GetFullPath($script:AMDevPlugins).TrimEnd('\') + '\'
    if ($full -match '(?i)stable') {
        throw "Refusing target '$full': it refers to ChroMapper Stable."
    }
    if (-not $full.StartsWith($plugins, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing target '$full': not inside the ChroMapper Dev Plugins folder '$plugins'."
    }
}

function Test-AMDevRunning {
    $procs = Get-Process -Name 'ChroMapper' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($script:AMDevApp, [System.StringComparison]::OrdinalIgnoreCase) }
    return [bool]$procs
}

# True if the DLL is our AutoMapper build (and not e.g. Loloppe's "Automapper.dll").
function Test-AMIsOurDll([string]$Path) {
    try {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
        # Our builds carry the assembly description (Win32 'Comments' field) set in AutoMapper.csproj.
        return ($info.ProductName -eq 'AutoMapper') -and ($info.Comments -like '*generator for ChroMapper Dev*')
    }
    catch { return $false }
}

# Runs git without turning its stderr progress output into terminating errors (PowerShell 5.1 quirk).
function Invoke-AMGit {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & git @args }
    finally { $ErrorActionPreference = $previous }
}
