<#
.SYNOPSIS
    Rewrites Unity YAML files (.unity, .asset, .meta, ...) on disk with LF line endings,
    as .gitattributes now requires. Run once if Unity's settings files keep showing up
    as changed with an empty diff.

.DESCRIPTION
    Only touches Unity YAML files that still have CRLF on disk, and only if none of them
    has uncommitted changes. If any of them does, it lists them and stops without
    changing anything. Other files (scripts, images, ...) are never touched.
    Close Unity before running it.

.PARAMETER DryRun
    Only show which files would be rewritten.

.EXAMPLE
    .\Tools\fix-line-endings.ps1
.EXAMPLE
    .\Tools\fix-line-endings.ps1 -DryRun
#>
param(
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

# Same file types as the eol=lf rules in .gitattributes.
$patterns = @('unity', 'prefab', 'asset', 'mat', 'anim', 'controller', 'meta', 'physicMaterial',
              'lighting', 'renderTexture', 'mixer', 'overrideController', 'mask', 'spriteatlas') |
            ForEach-Object { ":(glob)**/*.$_" }

$repoRoot = git rev-parse --show-toplevel
if ($LASTEXITCODE -ne 0) { throw 'Run this from inside the Cranium Crashout repo.' }
Set-Location $repoRoot

# --- refuse while Unity is open, it could rewrite files in between ---
if (Get-Process -Name 'Unity' -ErrorAction SilentlyContinue) {
    Write-Host 'Unity is running. Close it and run this script again.' -ForegroundColor Red
    exit 1
}

# --- refuse if any Unity YAML file has real changes (staged or not) ---
# Not "git status": it reports CRLF-only files as modified too (their size changed).
# "git diff" compares the content, and CRLF-only differences vanish because of eol=lf.
$changed = @(git -c core.safecrlf=false diff --name-only -- $patterns) +
           @(git -c core.safecrlf=false diff --cached --name-only -- $patterns) |
           Sort-Object -Unique
if ($changed) {
    Write-Host 'These Unity files have uncommitted changes:' -ForegroundColor Red
    $changed | ForEach-Object { Write-Host "  $_" }
    Write-Host 'Commit or stash them first. Nothing was changed.' -ForegroundColor Red
    exit 1
}

# --- find the ones that still have CRLF on disk ---
# Format: "i/lf    w/crlf  attr/text eol=lf      <TAB>path"
$toFix = git ls-files --eol -- $patterns |
         Where-Object { $_ -match '^\S+\s+w/(crlf|mixed)\s' } |
         ForEach-Object { ($_ -split "`t", 2)[1] }

if (-not $toFix) {
    Write-Host 'All Unity YAML files already have LF. Nothing to do.' -ForegroundColor Green
    exit 0
}

Write-Host "$(@($toFix).Count) Unity files have CRLF on disk."
if ($DryRun) {
    $toFix | ForEach-Object { Write-Host "  $_" }
    Write-Host 'Dry run, nothing was changed.'
    exit 0
}

# --- rewrite them from the repo ---
# git skips files it considers unchanged, so delete them first. Safe: they are all
# unchanged (checked above), so the copy in the repo is identical apart from line endings.
# Done in small batches, passed as arguments (piping into git can add a BOM to the first path).
$toFix = @($toFix)
for ($i = 0; $i -lt $toFix.Count; $i += 50) {
    $batch = $toFix[$i..([Math]::Min($i + 49, $toFix.Count - 1))]
    $batch | ForEach-Object { Remove-Item -LiteralPath $_ }
    git checkout -- $batch
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'git checkout failed. Restore these files with "git checkout -- <file>":' -ForegroundColor Red
        $batch | ForEach-Object { Write-Host "  $_" }
        exit 1
    }
}

# --- verify ---
$left = git ls-files --eol -- $patterns | Where-Object { $_ -match '^\S+\s+w/(crlf|mixed)\s' }
if ($left) {
    Write-Host "$(@($left).Count) files still have CRLF:" -ForegroundColor Red
    $left | ForEach-Object { Write-Host "  $_" }
    exit 1
}
Write-Host "Done: $(@($toFix).Count) files rewritten with LF." -ForegroundColor Green
