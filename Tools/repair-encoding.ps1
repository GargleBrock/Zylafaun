# repair-encoding.ps1 - finds and repairs character-encoding damage in the repo's
# tracked text files. Run it after any bulk edit made with PowerShell's
# Get-Content/Set-Content, which is what causes fault 2 below, and after a full
# merge, which can bring damaged copies in from another branch.
#
# It repairs two distinct faults in one pass:
#
#   FAULT 1  A file written in Windows-1252 instead of UTF-8. Its high bytes are
#            single CP1252 characters, so the file is not valid UTF-8 at all and
#            every tool that reads it as UTF-8 shows replacement characters.
#            Repair: read as CP1252, write as UTF-8.
#
#   FAULT 2  Double-encoded UTF-8 ("mojibake"): correct UTF-8 bytes were once read
#            as CP1252 and written back out as UTF-8, so the file is valid UTF-8 of
#            the WRONG characters - an em dash becomes three characters.
#            Repair: reverse only the runs that decode back to one code point,
#            leaving correctly-encoded text in the same file untouched.
#
# Usage:
#   Tools\repair-encoding.ps1                    report only, all tracked text files
#   Tools\repair-encoding.ps1 -Apply             write the repairs
#   Tools\repair-encoding.ps1 -Staged            check only the files staged for commit
#   Tools\repair-encoding.ps1 -Since <commit>    check only files changed since <commit>
#
# -Staged is what the pre-commit hook runs (report-only, never -Apply from the hook):
# it lists the added/copied/modified/renamed files in the index and checks each one's
# WORKING-TREE bytes. Known gap, accepted: if the staged copy of a file differs from
# the disk copy (a file re-edited after "git add" and not re-added), the disk copy is
# what gets judged. In this project files are always added whole and committed at once,
# so the two match.
#
# -Since <commit> is the cheap merge-time form: it checks only the tracked text files
# that differ between <commit> and the working tree (git diff --name-only <commit>),
# which after a merge is exactly the set the merge brought in. The corpus CSVs that
# never change are skipped, which is where the whole-repository scan spends its time.
# Files deleted since <commit> are skipped. A full no-switch scan remains correct any
# time doubt exists.
#
# Exit code 1 when damage is found (so it can gate a merge or a commit), 0 when clean.
#
# After -Apply, run it again: a correct repair is stable and the second run must
# report nothing. Line counts never change - the repair substitutes characters
# and never adds or removes a line.

param([switch]$Apply, [switch]$Staged, [string]$Since)

$ErrorActionPreference = 'Stop'

$root = (& git rev-parse --show-toplevel) -replace '/', '\'
Set-Location $root

$textExt = '.md', '.cs', '.xaml', '.json', '.ps1', '.txt', '.csv', '.xml', '.config', '.yml', '.sln', '.csproj', '.py', '.pl'

$utf8Strict = New-Object System.Text.UTF8Encoding($false, $true)
$utf8NoBom  = New-Object System.Text.UTF8Encoding($false)
$cp1252     = [System.Text.Encoding]::GetEncoding(1252)

# Reverses double-encoding within a string, one run at a time. A run of 2, 3 or 4
# characters is reversed only when every character is a single CP1252 byte, the
# round trip through CP1252 is exact, the first byte is a UTF-8 lead byte, and the
# bytes form exactly one valid UTF-8 code point. Anything failing those tests is
# copied through untouched, so correctly-encoded text cannot be damaged.
function Repair-Mojibake {
    param([string]$Text)

    $out = New-Object System.Text.StringBuilder
    $i = 0
    $fixed = 0

    while ($i -lt $Text.Length) {
        $matched = $false

        foreach ($len in 4, 3, 2) {
            if ($i + $len -gt $Text.Length) { continue }
            $run = $Text.Substring($i, $len)

            $bytes = $cp1252.GetBytes($run)
            if ($bytes.Length -ne $len) { continue }
            if ($cp1252.GetString($bytes) -cne $run) { continue }
            if ($bytes[0] -lt 0xC2) { continue }

            try { $decoded = $utf8Strict.GetString($bytes) } catch { continue }
            if ($utf8NoBom.GetBytes($decoded).Length -ne $len) { continue }

            $cpCount = 0
            for ($k = 0; $k -lt $decoded.Length; $k++) {
                if (-not [System.Char]::IsLowSurrogate($decoded[$k])) { $cpCount++ }
            }
            if ($cpCount -ne 1) { continue }

            [void]$out.Append($decoded)
            $i += $len
            $fixed++
            $matched = $true
            break
        }

        if (-not $matched) {
            [void]$out.Append($Text[$i])
            $i++
        }
    }

    return @{ Text = $out.ToString(); Fixed = $fixed }
}

if ($Staged) {
    $candidates = & git diff --cached --name-only --diff-filter=ACMR
} elseif ($Since) {
    $candidates = & git diff --name-only $Since
    if ($LASTEXITCODE -ne 0) { "Cannot resolve -Since '$Since'."; exit 2 }
} else {
    $candidates = & git ls-files
}
$files = $candidates | Where-Object { $textExt -contains [System.IO.Path]::GetExtension($_).ToLower() }

$cp1252Fixed = @()
$mojibakeFixed = @()
$failed = @()

foreach ($rel in $files) {
    $full = Join-Path $root $rel
    if (-not (Test-Path -LiteralPath $full)) { continue }

    $bytes = [System.IO.File]::ReadAllBytes($full)
    if ($bytes.Length -eq 0) { continue }

    # A UTF-16 file is a different matter and is left alone.
    if ($bytes.Length -ge 2 -and (($bytes[0] -eq 0xFF -and $bytes[1] -eq 0xFE) -or ($bytes[0] -eq 0xFE -and $bytes[1] -eq 0xFF))) { continue }
    $hasBom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)

    $text = $null
    try { $text = $utf8Strict.GetString($bytes) }
    catch {
        # FAULT 1. Only when the CP1252 reading is exact - every byte round-trips.
        $asCp = $cp1252.GetString($bytes)
        if ($cp1252.GetBytes($asCp).Length -ne $bytes.Length) { $failed += $rel; continue }

        $lines = ($asCp -split '\r?\n' | Where-Object { $_ -match '[^\x00-\x7F]' }).Count
        $cp1252Fixed += [pscustomobject]@{ File = $rel; Lines = $lines }
        if ($Apply) { [System.IO.File]::WriteAllText($full, $asCp, $utf8NoBom) }
        continue
    }

    # FAULT 2. A mojibake run always begins with a character in U+00C2..U+00FF
    # (a UTF-8 lead byte 0xC2..0xFF decoded as CP1252 maps to exactly that range),
    # so a file containing none of those - every plain-ASCII file - cannot hold
    # one, and the per-character walk below is skipped.
    if ($hasBom) { $text = $text.Substring(1) }
    if ($text -notmatch '[\xC2-\xFF]') { continue }
    $result = Repair-Mojibake -Text $text
    if ($result.Fixed -eq 0) { continue }

    $mojibakeFixed += [pscustomobject]@{ File = $rel; Runs = $result.Fixed }
    if ($Apply) {
        $enc = if ($hasBom) { New-Object System.Text.UTF8Encoding($true) } else { $utf8NoBom }
        [System.IO.File]::WriteAllText($full, $result.Text, $enc)
    }
}

if ($Apply) { "APPLIED`n" } else { "REPORT ONLY - nothing written (pass -Apply to repair)`n" }

"FAULT 1 - Windows-1252 files, not valid UTF-8 : $($cp1252Fixed.Count)"
if ($cp1252Fixed.Count -gt 0) { $cp1252Fixed | Format-Table -AutoSize }

"FAULT 2 - double-encoded (mojibake) files     : $($mojibakeFixed.Count)"
if ($mojibakeFixed.Count -gt 0) { $mojibakeFixed | Format-Table -AutoSize }

if ($failed.Count -gt 0) {
    "COULD NOT READ CLEANLY - left untouched, look at these by hand: $($failed.Count)"
    $failed
}

$total = $cp1252Fixed.Count + $mojibakeFixed.Count + $failed.Count
if ($total -eq 0) {
    $scope = if ($Staged) { "every staged text file ($(@($files).Count) checked)" }
             elseif ($Since) { "every text file changed since $Since ($(@($files).Count) checked)" }
             else { "every tracked text file" }
    "Clean - $scope is valid, singly-encoded UTF-8."
}
exit ([int]($total -gt 0))
