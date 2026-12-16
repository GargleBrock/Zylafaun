# Installs the repository's pre-commit identity guard, generates its pattern file,
# and sets the anonymous commit identity.
#
# Run this once per clone:
#     powershell -ExecutionPolicy Bypass -File Tools\install-git-hooks.ps1
#
# Everything it writes lives in .git, which "git clone" does not carry. A fresh clone
# therefore has no hook and commits under whatever global identity the machine holds,
# until this is run.
#
# All worktrees share one .git directory, so installing once covers every one.
#
# The pattern file is generated here rather than kept in the repository, because the
# terms it must search for ARE the personal information — writing them into a tracked
# file would put them back into the very repository the guard exists to keep clean.
# They are derived from this machine's own git identity and account name.
#
#   -ExtraPattern   additional terms to forbid, beyond the derived ones. Repeatable.
#                   Use for anything not derivable, such as a former machine name or
#                   a private word that should never be published.

param(
    [string[]]$ExtraPattern = @()
)

$ErrorActionPreference = 'Stop'

$publicName  = 'GargleBrock'
$publicEmail = '136826653+GargleBrock@users.noreply.github.com'

$repoRoot  = (git rev-parse --show-toplevel) -replace '/', '\'
$commonDir = (git rev-parse --git-common-dir) -replace '/', '\'
if (-not [System.IO.Path]::IsPathRooted($commonDir)) { $commonDir = Join-Path $repoRoot $commonDir }

# ------------------------------------------------------------------ the hook
$hooksDir = Join-Path $commonDir 'hooks'
if (-not (Test-Path $hooksDir)) { New-Item -ItemType Directory -Path $hooksDir | Out-Null }

$source = Join-Path $repoRoot 'Tools\git-hooks\pre-commit'
$target = Join-Path $hooksDir 'pre-commit'

# Write with LF endings and no byte-order mark. Git for Windows runs hooks through its
# bundled bash, which fails on CRLF with "bad interpreter".
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$text = ([System.IO.File]::ReadAllText($source)) -replace "`r`n", "`n"
[System.IO.File]::WriteAllText($target, $text, $utf8NoBom)

# ---------------------------------------------------------- the pattern file
# Derive the forbidden terms from the machine rather than hard-coding them.
$terms = New-Object System.Collections.Generic.List[string]

$globalName = (git config --global user.name)
if ($globalName -and $globalName -ne $publicName) { $terms.Add($globalName) }

$globalEmail = (git config --global user.email)
if ($globalEmail -and $globalEmail -ne $publicEmail) {
    $terms.Add($globalEmail)
    $local = $globalEmail.Split('@')[0]
    if ($local) { $terms.Add($local) }
}

if ($env:USERNAME)     { $terms.Add($env:USERNAME) }
if ($env:COMPUTERNAME) { $terms.Add($env:COMPUTERNAME) }

# Split on commas as well as taking separate elements. Invoking this script with
# "powershell -File" passes -ExtraPattern a,b,c as the single string "a,b,c" rather
# than as three arguments, so without this the whole list becomes one useless term.
foreach ($e in $ExtraPattern) {
    if (-not $e) { continue }
    foreach ($part in ($e -split ',')) {
        $part = $part.Trim()
        if ($part) { $terms.Add($part) }
    }
}

# Deduplicate by value, then longest first so the reported match is the most specific.
# Note: "Sort-Object -Property Length -Unique" would deduplicate by LENGTH and silently
# drop distinct terms that happen to be the same number of characters.
$terms = $terms | Where-Object { $_.Length -ge 4 } | Select-Object -Unique |
         Sort-Object -Property Length -Descending

$escaped = $terms | ForEach-Object { [regex]::Escape($_) }
$plain = ($escaped -join '|')

# Terms guarded in UTF-16 only. The separate words of the person's name go here and
# NOT in the plain list: a surname on its own is a normal word that appears in
# legitimate prose (this repository cites the musicologist Anthony F. Carver), but a
# UTF-16 run of it only ever comes from embedded file metadata. Embedded creator
# fields do not always hold the full name in the order the git config gives it.
$utf16Only = New-Object System.Collections.Generic.List[string]
if ($globalName) {
    foreach ($word in ($globalName -split '\s+')) {
        if ($word.Length -ge 4) { $utf16Only.Add($word) }
    }
}

$utf16Terms = @($terms) + @($utf16Only) | Select-Object -Unique |
              Sort-Object -Property Length -Descending

# UTF-16LE form: each term with a null byte after every character, as embedded
# image metadata stores them.
$utf16 = ($utf16Terms | ForEach-Object {
    ($_.ToCharArray() | ForEach-Object { [regex]::Escape([string]$_) + '\x00' }) -join ''
}) -join '|'

$patternFile = Join-Path $commonDir 'identity-guard.patterns'
[System.IO.File]::WriteAllText($patternFile, "$plain`n$utf16`n", $utf8NoBom)

# ------------------------------------------------------------------ identity
git config --local user.name  $publicName
git config --local user.email $publicEmail

Write-Output "pre-commit hook:  $target"
Write-Output "pattern file:     $patternFile"
Write-Output "terms guarded:    $($terms.Count)  (not listed here, and not tracked by git)"
Write-Output "commit identity:  $publicName <$publicEmail>"
Write-Output ""
Write-Output "Verify with:  git config user.name; git config user.email"
