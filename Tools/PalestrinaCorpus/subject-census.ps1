# Subject census (2026-08-10, ordered for the free-fabric mode's Phase 2):
# how many DISTINCT soggetti each movement's points of imitation reduce to,
# and how new subjects vs repeats distribute across the movement's
# beginning / middle / end (terciles of the movement's tick span).
#
# A new pass over the analyzer's existing Results files — no score is
# re-read. A "point" is an imitation_entries.csv cluster with >= 2 entries
# (singleton clusters are entries that matched nothing). Two points carry
# the SAME subject when their representative heads match by the detector's
# own entry rule: first four intervals equal in direction and within one
# semitone, extended transitively (union-find). The representative head is
# the earliest entry's. Movement length comes from notes.csv (last note
# end). Output: Results\subject_census.csv (one row per movement) and a
# printed summary; the numbers land in Design, etc\
# PALESTRINA_CORPUS_HEURISTICS.md §9.1.

$resultsDir = Join-Path $PSScriptRoot "Results"
$entries = Import-Csv (Join-Path $resultsDir "imitation_entries.csv")
$notes = Import-Csv (Join-Path $resultsDir "notes.csv")

# Movement end tick per file.
$movementEnd = @{}
foreach ($n in $notes) {
    $end = [long]$n.OnTick + [long]$n.DurTicks
    if (-not $movementEnd.ContainsKey($n.File) -or $movementEnd[$n.File] -lt $end) {
        $movementEnd[$n.File] = $end
    }
}

function Test-HeadsMatch([int[]]$a, [int[]]$b) {
    if ($a.Count -lt 4 -or $b.Count -lt 4) { return $false }
    for ($i = 0; $i -lt 4; $i++) {
        if ([Math]::Sign($a[$i]) -ne [Math]::Sign($b[$i])) { return $false }
        if ([Math]::Abs($a[$i] - $b[$i]) -gt 1) { return $false }
    }
    return $true
}

$rows = @()
$mixedHeadClusters = 0
$totPoints = 0; $totDistinct = 0; $totRepeats = 0
$terPoints = @(0, 0, 0); $terNew = @(0, 0, 0); $terRepeat = @(0, 0, 0)
$openReturnsEnd = 0; $movementsWithPoints = 0
$pointsPerMovement = @(); $distinctPerMovement = @()

foreach ($fileGroup in ($entries | Group-Object File | Sort-Object Name)) {
    $file = $fileGroup.Name
    $points = @()
    foreach ($cluster in ($fileGroup.Group | Group-Object Cluster)) {
        if ($cluster.Count -lt 2) { continue }   # singleton = no imitation
        $ordered = $cluster.Group | Sort-Object { [long]$_.Tick }, { [int]$_.Rank }
        if (($cluster.Group.Head | Sort-Object -Unique).Count -gt 1) { $mixedHeadClusters++ }
        $head = @($ordered[0].Head -split ' ' | ForEach-Object { [int]$_ })
        $points += [pscustomobject]@{
            Tick = [long]$ordered[0].Tick
            Head = $head
            Subject = -1
        }
    }
    if ($points.Count -eq 0) { continue }
    $movementsWithPoints++
    $points = @($points | Sort-Object Tick)

    # Union-find over the movement's points by the head-match rule.
    $parent = 0..($points.Count - 1)
    function Find($i) { while ($parent[$i] -ne $i) { $i = $parent[$i] }; $i }
    for ($i = 0; $i -lt $points.Count; $i++) {
        for ($j = $i + 1; $j -lt $points.Count; $j++) {
            if (Test-HeadsMatch $points[$i].Head $points[$j].Head) {
                $ri = Find $i; $rj = Find $j
                if ($ri -ne $rj) { $parent[$rj] = $ri }
            }
        }
    }
    for ($i = 0; $i -lt $points.Count; $i++) { $points[$i].Subject = Find $i }

    $length = $movementEnd[$file]
    $seen = @{}
    $ter = @{ P = @(0, 0, 0); N = @(0, 0, 0); R = @(0, 0, 0) }
    $openingSubject = $points[0].Subject
    $openingReturns = $false
    foreach ($pt in $points) {
        $t = [Math]::Min(2, [Math]::Floor(3 * $pt.Tick / [double]$length))
        $ter.P[$t]++
        if ($seen.ContainsKey($pt.Subject)) {
            $ter.R[$t]++
            if ($pt.Subject -eq $openingSubject -and $t -eq 2) { $openingReturns = $true }
        } else {
            $ter.N[$t]++
            $seen[$pt.Subject] = $true
        }
    }
    $distinct = $seen.Count
    if ($openingReturns) { $openReturnsEnd++ }

    $totPoints += $points.Count; $totDistinct += $distinct
    $totRepeats += $points.Count - $distinct
    for ($t = 0; $t -lt 3; $t++) {
        $terPoints[$t] += $ter.P[$t]; $terNew[$t] += $ter.N[$t]; $terRepeat[$t] += $ter.R[$t]
    }
    $pointsPerMovement += $points.Count; $distinctPerMovement += $distinct

    $rows += [pscustomobject]@{
        File = $file
        Points = $points.Count
        DistinctSubjects = $distinct
        BeginPoints = $ter.P[0]; BeginNew = $ter.N[0]
        MiddlePoints = $ter.P[1]; MiddleNew = $ter.N[1]
        EndPoints = $ter.P[2]; EndNew = $ter.N[2]
        OpeningSubjectReturnsInEnd = $openingReturns
    }
}

$rows | Export-Csv (Join-Path $resultsDir "subject_census.csv") -NoTypeInformation -Encoding utf8

function Median($xs) { $s = @($xs | Sort-Object); $s[[int]([Math]::Floor($s.Count / 2))] }

""
"Subject census - $movementsWithPoints movements with points, $totPoints points"
"Mixed-head clusters (representative = earliest entry): $mixedHeadClusters"
"Points per movement: median $(Median $pointsPerMovement), min $(($pointsPerMovement | Measure-Object -Minimum).Minimum), max $(($pointsPerMovement | Measure-Object -Maximum).Maximum)"
"Distinct subjects per movement: median $(Median $distinctPerMovement), min $(($distinctPerMovement | Measure-Object -Minimum).Minimum), max $(($distinctPerMovement | Measure-Object -Maximum).Maximum)"
"Repeated-subject points: $totRepeats of $totPoints ($([Math]::Round(100.0 * $totRepeats / $totPoints, 1))%)"
"By tercile (points / new subjects / repeats):"
"  beginning: $($terPoints[0]) / $($terNew[0]) / $($terRepeat[0])"
"  middle:    $($terPoints[1]) / $($terNew[1]) / $($terRepeat[1])"
"  end:       $($terPoints[2]) / $($terNew[2]) / $($terRepeat[2])"
"Opening subject returns in the end tercile: $openReturnsEnd of $movementsWithPoints movements"
