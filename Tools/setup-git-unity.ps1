<#
.SYNOPSIS
    Registers UnityYAMLMerge (Smart Merge) as git merge driver and mergetool for this repo,
    and enables Git LFS. Run once after cloning.

.PARAMETER UnityYamlMergePath
    Full path to UnityYAMLMerge.exe. Only needed if Unity 6000.6.5f1 is not installed
    in the default Unity Hub location.

.EXAMPLE
    .\Tools\setup-git-unity.ps1
.EXAMPLE
    .\Tools\setup-git-unity.ps1 -UnityYamlMergePath "D:\Unity\6000.6.5f1\Editor\Data\Tools\UnityYAMLMerge.exe"
#>
param(
    [string]$UnityYamlMergePath
)

$ErrorActionPreference = 'Stop'
$UnityVersion = '6000.6.5f1'
$ToolRelativePath = "$UnityVersion\Editor\Data\Tools\UnityYAMLMerge.exe"

# --- find UnityYAMLMerge.exe ---
if ($UnityYamlMergePath) {
    $candidates = @($UnityYamlMergePath)
}
else {
    $candidates = @(Join-Path $env:ProgramFiles "Unity\Hub\Editor\$ToolRelativePath")

    # Custom install folder chosen in Unity Hub (Preferences > Installs)
    $hubInstallPathFile = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json'
    if (Test-Path $hubInstallPathFile) {
        $hubInstallPath = (Get-Content $hubInstallPathFile -Raw).Trim().Trim('"')
        if ($hubInstallPath) {
            $candidates += Join-Path $hubInstallPath $ToolRelativePath
        }
    }
}

$mergeExe = $candidates | Where-Object { Test-Path $_ -PathType Leaf } | Select-Object -First 1
if (-not $mergeExe) {
    Write-Host "ERROR: UnityYAMLMerge.exe not found. Looked in:" -ForegroundColor Red
    $candidates | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    Write-Host ""
    Write-Host "Install Unity $UnityVersion via Unity Hub, or pass the path yourself:" -ForegroundColor Red
    Write-Host "  .\Tools\setup-git-unity.ps1 -UnityYamlMergePath `"<path>\UnityYAMLMerge.exe`"" -ForegroundColor Red
    exit 1
}

# --- run git in the repo root (the folder above Tools/) ---
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path (Join-Path $repoRoot '.git'))) {
    Write-Host "ERROR: $repoRoot is not a git repository root." -ForegroundColor Red
    exit 1
}

# git config wants forward slashes; single quotes keep the space in "Program Files" together
$exe = "'" + ($mergeExe -replace '\\', '/') + "'"

$settings = [ordered]@{
    'merge.unityyamlmerge.name'              = 'Unity SmartMerge'
    'merge.unityyamlmerge.driver'            = "$exe merge -h -p --force %O %B %A %A"
    'merge.unityyamlmerge.recursive'         = 'binary'
    'merge.tool'                             = 'unityyamlmerge'
    'mergetool.unityyamlmerge.trustExitCode' = 'false'
    'mergetool.unityyamlmerge.cmd'           = "$exe merge -p `"`$BASE`" `"`$REMOTE`" `"`$LOCAL`" `"`$MERGED`""
}

# Windows PowerShell 5.1 (and PowerShell < 7.3) drop embedded double quotes when calling
# native programs, so they have to be escaped by hand there.
$escapeQuotes = $PSVersionTable.PSVersion -lt [version]'7.3'

$failed = $false
foreach ($key in $settings.Keys) {
    $value = $settings[$key]
    $arg = if ($escapeQuotes) { $value -replace '"', '\"' } else { $value }

    git -C $repoRoot config --local $key $arg
    $actual = git -C $repoRoot config --local --get $key
    if ($LASTEXITCODE -ne 0 -or $actual -ne $value) {
        Write-Host "ERROR: $key was not set correctly. Got: $actual" -ForegroundColor Red
        $failed = $true
    }
}
if ($failed) { exit 1 }

# --- Git LFS ---
git lfs version *> $null
if ($LASTEXITCODE -eq 0) {
    git -C $repoRoot lfs install --local | Out-Null
    Write-Host "Git LFS enabled for this repo."
}
else {
    Write-Host "WARNING: Git LFS is not installed. Install it from https://git-lfs.com and run this script again." -ForegroundColor Yellow
}

Write-Host "UnityYAMLMerge configured: $mergeExe" -ForegroundColor Green
git -C $repoRoot config --local --get-regexp '^(merge|mergetool)\.'
