# Uninstalls QueryCat (qcat) installed by scripts/install.ps1.
#
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -Command "irm https://raw.githubusercontent.com/krasninja/querycat/main/scripts/uninstall.ps1 | iex"
#
# - Supported: Windows. Linux/macOS: use scripts/uninstall.sh.
# - Default install directory: %LOCALAPPDATA%\Programs\QueryCat; when elevated: %ProgramFiles%\QueryCat.
# - Removes qcat.exe and qcat-plugins-proxy.exe, the install directory if it becomes empty
#   and its entry in PATH (User scope, or Machine scope when elevated).
# - Environment: QCAT_INSTALL_DIR (overrides target directory),
#   QCAT_PURGE=1 (also removes user configuration, installed plugins, caches and auth tokens).
# - Requires: PowerShell 5.1 or newer.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Write-Step {
    param([Parameter(Mandatory)][string] $Message)
    Write-Host "==> $Message"
}

function Fail {
    param([Parameter(Mandatory)][string] $Message)
    throw $Message
}

# --- Platform detection -----------------------------------------------------

$IsWindowsOs = if ($PSVersionTable.PSVersion.Major -ge 6) { $IsWindows } else { $true }
if (-not $IsWindowsOs) {
    Fail 'This script supports Windows only. On Linux and macOS run scripts/uninstall.sh instead.'
}

$Identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$Principal = New-Object Security.Principal.WindowsPrincipal($Identity)
$IsAdmin = $Principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

# --- Helpers ----------------------------------------------------------------

# Must match install.ps1.
function Get-InstallDir {
    $Override = [Environment]::GetEnvironmentVariable('QCAT_INSTALL_DIR')
    if ($Override) {
        return $Override
    }
    if ($IsAdmin) {
        return (Join-Path $env:ProgramFiles 'QueryCat')
    }
    return (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\QueryCat')
}

function Remove-DirFromPath {
    param(
        [Parameter(Mandatory)][string] $Dir,
        [Parameter(Mandatory)][string] $Scope
    )
    $Current = [Environment]::GetEnvironmentVariable('Path', $Scope)
    if (-not $Current) {
        return
    }
    $Entries = @($Current -split ';' | Where-Object { $_ })
    $Kept = @($Entries | Where-Object { $_.TrimEnd('\') -ine $Dir.TrimEnd('\') })
    if ($Kept.Count -ne $Entries.Count) {
        [Environment]::SetEnvironmentVariable('Path', ($Kept -join ';'), $Scope)
        Write-Step "Removed $Dir from the $Scope PATH."
    }
}

# --- Main -------------------------------------------------------------------

$InstallDir = Get-InstallDir
$Removed = 0
foreach ($Package in @('qcat', 'qcat-plugins-proxy')) {
    $Binary = Join-Path $InstallDir "$Package.exe"
    if (Test-Path -Path $Binary -PathType Leaf) {
        try {
            Remove-Item -Path $Binary -Force
        }
        catch {
            Fail "Cannot remove '$Binary': $($_.Exception.Message). Close any running qcat instances and try again."
        }
        Write-Step "Removed $Binary"
        $Removed++
    }
}
if ($Removed -eq 0) {
    Write-Warning "QueryCat binaries not found in $InstallDir."
}

if ((Test-Path -Path $InstallDir -PathType Container) -and -not (Get-ChildItem -Path $InstallDir -Force | Select-Object -First 1)) {
    Remove-Item -Path $InstallDir -Force
    Write-Step "Removed $InstallDir"
}

# PATH entry is only removed for the default directories, a custom QCAT_INSTALL_DIR may be shared with other tools.
if (-not [Environment]::GetEnvironmentVariable('QCAT_INSTALL_DIR')) {
    Remove-DirFromPath -Dir $InstallDir -Scope 'User'
    if ($IsAdmin) {
        Remove-DirFromPath -Dir $InstallDir -Scope 'Machine'
    }
}

$Remaining = Get-Command -Name 'qcat' -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
if ($Remaining -and (Test-Path -Path $Remaining.Source)) {
    Write-Warning "Another qcat is still on PATH: $($Remaining.Source)."
    Write-Warning 'Remove it from an elevated PowerShell or re-run with $env:QCAT_INSTALL_DIR set to its directory.'
}

$DataDirs = @(
    (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'qcat'),
    (Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'qcat')
)
foreach ($Dir in $DataDirs) {
    if (-not (Test-Path -Path $Dir -PathType Container)) {
        continue
    }
    if ([Environment]::GetEnvironmentVariable('QCAT_PURGE') -eq '1') {
        Remove-Item -Path $Dir -Recurse -Force
        Write-Step "Removed $Dir"
    }
    else {
        Write-Step "Kept user data in $Dir (set `$env:QCAT_PURGE = '1' to remove it)."
    }
}

Write-Step 'QueryCat uninstalled.'
