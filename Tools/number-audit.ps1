<#
.SYNOPSIS
  Reports the next free ruling (D) and issue (ISS) number, and flags number
  collisions between threads, across EVERY worktree at once.

.DESCRIPTION
  Written after the eighteenth merge (2026-08-08), where two threads had each opened
  an ISS-137 the same day. The by-eye check missed it for a reason no amount of care
  would have fixed: the counterpoint thread's ISS-137 was opened AND CLOSED the same
  day, so it had already moved to ISSUES_RESOLVED.md and appeared in no tree's open
  ISSUES.md. Scanning the highest OPEN number cannot see a same-day open-and-close.

  So this reads BOTH issue ledgers, in EVERY worktree, and both of the heading forms
  RULINGS.md uses in practice ("**D111 ..." and "## D111 - ...").

  Everything already in the TRUNK (the worktree on master) is the common baseline
  every thread shares, so it is never reported - unless a thread carries a trunk
  number under a DIFFERENT title, which is a collision with the trunk (checked since
  2026-10-09, after the trunk's own D344 and wip/piano-roll's D344 reached a merge
  unreported). What is reported is what each thread has added since:

    NEXT FREE   the first number above everything used anywhere. Allocate from this.
    COLLISION   one number carrying DIFFERENT titles in two threads. The real fault:
                two threads named two different things the same. Resolve BEFORE
                merging, on citation weight, in the losing thread's own tree.
    COPY        one number carrying the SAME title in two threads - one thread holds
                a copy of another thread's entry. Harmless while the text stays
                identical (it merges to one copy), and a conflict in a place nobody
                would think to look the moment either side edits it. Seen for real at
                the eighteenth merge: wip/row-studio carried copies of the piano-roll
                thread's D111 and D112.

  Numbers deliberately used twice, with his word behind them, are listed in $Expected
  and reported as EXPECTED, not as faults.

.EXAMPLE
  powershell -File Tools\number-audit.ps1
#>

[CmdletBinding()]
param()

# Deliberate duplicates. Not faults.
$Expected = @{
    'ISS-077' = 'used twice historically (joins/splices, resolved; synth-plugin hosting, parked) - kept as-is, noted at the top of ISSUES.md'
}

function Get-Worktrees {
    $list = @()
    $path = $null
    foreach ($line in (git worktree list --porcelain 2>$null)) {
        if ($line -match '^worktree\s+(.+)$') { $path = ($matches[1] -replace '/', '\') }
        elseif ($line -match '^branch\s+refs/heads/(.+)$' -and $path) {
            $list += [pscustomobject]@{ Path = $path; Branch = $matches[1]; Name = (Split-Path $path -Leaf) }
            $path = $null
        }
    }
    return $list
}

# One record per entry heading: its number, which file it sits in, and its title.
function Read-Entries {
    param([string]$Tree)

    $found = @()

    $rulings = Join-Path $Tree 'RULINGS.md'
    if (Test-Path $rulings) {
        foreach ($line in (Get-Content $rulings -Encoding UTF8)) {
            # Both forms seen in practice: "**D111. text", "**D111 (date). text", "## D111 - text".
            if ($line -match '^(?:\*\*|##\s*)D(\d+)\s*(?:\.|\(|-|\u2014)?\s*(.*)$') {
                $title = $matches[2]
                # An amendment or addendum does not claim the number - it qualifies an entry.
                # Any ordinal counts ("first amendment", "forty-fifth amendment"): until
                # 2026-10-25 "first" was missing, so a new first amendment read as a collision.
                if ($title -match '^(amendment|addendum|second|third|fourth|fifth|sixth|seventh|eighth)') { continue }
                if ($title -match '^[A-Za-z-]+\s+(amendment|addendum)\b') { continue }
                $found += [pscustomobject]@{
                    Number = 'D' + $matches[1]
                    Kind   = 'D'
                    File   = 'RULINGS.md'
                    Title  = ($title -replace '[\*_`#]', '').Trim().ToLower()
                }
            }
        }
    }

    foreach ($f in @('ISSUES.md', 'ISSUES_RESOLVED.md')) {
        $path = Join-Path $Tree $f
        if (-not (Test-Path $path)) { continue }
        foreach ($line in (Get-Content $path -Encoding UTF8)) {
            if ($line -match '^#{2,}\s*ISS-(\d+)\s*(?:\u2014|-|:)?\s*(.*)$') {
                $title = $matches[2]
                # Archival sub-headings under a live entry do not claim the number.
                if ($title -match '^(ORIGINAL RECORD|earlier diagnosis trail)') { continue }
                $found += [pscustomobject]@{
                    Number = 'ISS-' + ([int]$matches[1]).ToString('000')
                    Kind   = 'ISS'
                    File   = $f
                    Title  = ($title -replace '[\*_`#]', '' -replace '\u2705.*$', '').Trim().ToLower()
                }
            }
        }
    }
    return $found
}

function Format-Number {
    param([string]$Kind, [int]$Value)
    if ($Kind -eq 'D') { return 'D' + $Value }
    return 'ISS-' + $Value.ToString('000')
}

$trees = Get-Worktrees
$trunk = $trees | Where-Object { $_.Branch -eq 'master' } | Select-Object -First 1
$threads = $trees | Where-Object { $_.Branch -ne 'master' }

Write-Output "Scanning $($trees.Count) worktree(s) - RULINGS.md, ISSUES.md, ISSUES_RESOLVED.md"
if ($trunk) { Write-Output "Trunk (baseline, not reported): $($trunk.Name) on $($trunk.Branch)" }
Write-Output ""

# The trunk's numbers are the shared baseline every thread inherits - by number AND
# title. A thread that runs ON master (the Neurokinesthetics-as-Motion threads do) can coin a number
# directly in the trunk after another thread has coined the same number on its branch,
# and a baseline keyed by number alone swallows that: seen for real on 2026-10-09, when
# the trunk's D344 (the jolt's three rises) and wip/piano-roll's D344 (the roll's
# accessories hide with its tab) reached the merge unreported. So a trunk entry and a
# thread entry sharing a number under different titles is a COLLISION like any other,
# the trunk standing as one of the two trees. A number may head more than one trunk
# entry (ISS-236 lists thirteen), so every trunk title of a number is baseline.
$baseline = @{}
$trunkEntries = @()
if ($trunk) {
    foreach ($e in (Read-Entries -Tree $trunk.Path)) {
        if (-not $baseline.ContainsKey($e.Number)) { $baseline[$e.Number] = @() }
        $baseline[$e.Number] += $e.Title
        $trunkEntries += [pscustomobject]@{
            Number = $e.Number; Kind = $e.Kind; Title = $e.Title
            File = $e.File; Tree = $trunk.Name; Branch = $trunk.Branch
        }
    }
}

# Per thread, only what it has added since the trunk. An entry carrying a trunk number
# under a different title is not inherited: the trunk's own entries of that number go in
# beside it, once, so the collision check below sees both sides.
$added = @()
$trunkSideIn = @{}
foreach ($t in $threads) {
    foreach ($e in (Read-Entries -Tree $t.Path)) {
        if ($baseline.ContainsKey($e.Number)) {
            if ($baseline[$e.Number] -contains $e.Title) { continue }
            if (-not $trunkSideIn.ContainsKey($e.Number)) {
                $trunkSideIn[$e.Number] = $true
                $added += @($trunkEntries | Where-Object { $_.Number -eq $e.Number })
            }
        }
        $added += [pscustomobject]@{
            Number = $e.Number; Kind = $e.Kind; Title = $e.Title
            File = $e.File; Tree = $t.Name; Branch = $t.Branch
        }
    }
}

# The highest number in use ANYWHERE - baseline and every thread - fixes the next free one.
$everything = @()
foreach ($t in $trees) { $everything += Read-Entries -Tree $t.Path }

$problems = 0

foreach ($kind in @('D', 'ISS')) {
    $ofKind = $everything | Where-Object { $_.Kind -eq $kind }
    if (-not $ofKind) { continue }

    $highest = ($ofKind | ForEach-Object { [int]($_.Number -replace '[^\d]', '') } | Measure-Object -Maximum).Maximum
    Write-Output ("NEXT FREE {0,-4}: {1}   (highest in use anywhere: {2})" -f $kind, (Format-Number $kind ($highest + 1)), $highest)

    $new = $added | Where-Object { $_.Kind -eq $kind }
    $newOffTrunk = @($new | Where-Object { $_.Branch -ne 'master' })
    if ($newOffTrunk.Count -gt 0) {
        $unmerged = ($newOffTrunk | Select-Object -ExpandProperty Number -Unique | Sort-Object) -join ', '
        Write-Output "  unmerged $kind entries: $unmerged"
    }

    foreach ($group in ($new | Group-Object Number | Where-Object { $_.Count -gt 1 })) {
        if ($Expected.ContainsKey($group.Name)) {
            Write-Output "  EXPECTED  $($group.Name) - $($Expected[$group.Name])"
            continue
        }
        $titles = $group.Group | Select-Object -ExpandProperty Title -Unique
        $treeNames = $group.Group | Select-Object -ExpandProperty Tree -Unique
        if ($treeNames.Count -lt 2) { continue }

        if ($titles.Count -gt 1) {
            $problems++
            Write-Output "  COLLISION $($group.Name) carries $($titles.Count) different titles:"
            foreach ($e in $group.Group) { Write-Output "              [$($e.Tree) / $($e.File)] $($e.Title)" }
        }
        else {
            Write-Output "  COPY      $($group.Name) - the same entry stands in: $($treeNames -join ', ')"
        }
    }
    Write-Output ""
}

if ($problems -gt 0) {
    Write-Output "$problems collision(s). Resolve on citation weight, in the LOSING thread's own tree, BEFORE merging."
    exit 1
}
Write-Output "No collisions."
exit 0
