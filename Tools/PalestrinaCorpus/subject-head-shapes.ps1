# Subject head shapes (2026-08-10, ordered with the subject census; feeds the
# free-fabric mode's Phase 2 in the ctp tree): the interval nature, ambitus,
# contour, and opening rhythm of the 386 points' soggetto HEADS.
#
# A pass over the analyzer's existing Results files - no score is re-read.
# LIMIT: the analyzer stored each entry's first up-to-6 intervals and first
# up-to-4 durations, so this describes subject OPENINGS (5-7 tones), never
# whole subjects. A point's representative head is its earliest entry's
# (same convention as subject-census.ps1). Output: per-point rows in
# Results\subject_head_shapes.csv and the printed tables; the numbers land
# in Design, etc\PALESTRINA_CORPUS_HEURISTICS.md section 9.2.

$resultsDir = Join-Path $PSScriptRoot "Results"
$entries = Import-Csv (Join-Path $resultsDir "imitation_entries.csv")

$names = @{ 0 = "repeat"; 1 = "half step"; 2 = "whole step"; 3 = "minor third";
            4 = "major third"; 5 = "fourth"; 6 = "tritone"; 7 = "fifth";
            8 = "minor sixth"; 9 = "major sixth"; 12 = "octave" }
function ClassOf($v) {
    $a = [Math]::Abs($v)
    if ($names.ContainsKey($a)) { $names[$a] } else { "other ($a)" }
}

$heads = @()
foreach ($cluster in ($entries | Group-Object File, Cluster)) {
    if ($cluster.Count -lt 2) { continue }   # singleton = no imitation
    $first = $cluster.Group | Sort-Object { [long]$_.Tick }, { [int]$_.Rank } | Select-Object -First 1
    $ints = @($first.Head -split ' ' | ForEach-Object { [int]$_ })
    $durs = @($first.HeadDurs -split ' ' | ForEach-Object { [double]$_ })
    $pitch = 0; $line = @(0); foreach ($i in $ints) { $pitch += $i; $line += $pitch }
    $mm = $line | Measure-Object -Maximum -Minimum
    $dirs = @($ints | Where-Object { $_ -ne 0 } | ForEach-Object { [Math]::Sign($_) })
    $turns = 0; for ($i = 1; $i -lt $dirs.Count; $i++) { if ($dirs[$i] -ne $dirs[$i - 1]) { $turns++ } }
    $heads += [pscustomobject]@{
        File = $first.File; Cluster = $first.Cluster
        Head = $first.Head; HeadDurs = $first.HeadDurs
        SpanSemitones = $mm.Maximum - $mm.Minimum
        DirectionChanges = $turns
        FirstInterval = $ints[0]
        FirstDurQuarters = $durs[0]
        LongFirstOpening = ($durs[0] -ge 2 -and $durs.Count -gt 1 -and $durs[0] -gt $durs[1])
        Ints = $ints; Durs = $durs
    }
}

$heads | Select-Object File, Cluster, Head, HeadDurs, SpanSemitones, DirectionChanges,
    FirstInterval, FirstDurQuarters, LongFirstOpening |
    Export-Csv (Join-Path $resultsDir "subject_head_shapes.csv") -NoTypeInformation -Encoding utf8

$n = $heads.Count
""
"Subject head shapes - $n representative heads (one per point)"
""
$rows = @(); foreach ($h in $heads) { foreach ($i in $h.Ints) { $rows += [pscustomobject]@{ V = $i; C = ClassOf $i } } }
"All head intervals (n=$($rows.Count)): class, count, share, up/down"
$rows | Group-Object C | Sort-Object Count -Descending | ForEach-Object {
    $u = ($_.Group | Where-Object { $_.V -gt 0 }).Count
    $d = ($_.Group | Where-Object { $_.V -lt 0 }).Count
    "  $($_.Name): $($_.Count) ($([Math]::Round(100.0 * $_.Count / $rows.Count, 1))%)  up $u down $d"
}
""
$f = @(); foreach ($h in $heads) { $f += [pscustomobject]@{ V = $h.FirstInterval; C = ClassOf $h.FirstInterval } }
"First interval of each head (n=$n)"
$f | Group-Object C | Sort-Object Count -Descending | ForEach-Object {
    $u = ($_.Group | Where-Object { $_.V -gt 0 }).Count
    $d = ($_.Group | Where-Object { $_.V -lt 0 }).Count
    "  $($_.Name): $($_.Count) ($([Math]::Round(100.0 * $_.Count / $n, 1))%)  up $u down $d"
}
""
$spans = @($heads | ForEach-Object { $_.SpanSemitones } | Sort-Object)
"Head ambitus (semitones): median $($spans[[int]($n / 2)]), p10 $($spans[[int]($n * 0.1)]), p90 $($spans[[int]($n * 0.9)]), max $($spans[-1])"
$heads | Group-Object SpanSemitones | Sort-Object { [int]$_.Name } | ForEach-Object { "  span $($_.Name): $($_.Count)" }
""
$mono = ($heads | Where-Object { $_.DirectionChanges -eq 0 }).Count
$one = ($heads | Where-Object { $_.DirectionChanges -eq 1 }).Count
"Contour direction changes: none $mono, one $one, two+ $($n - $mono - $one)"
$up = ($heads | Where-Object { $_.FirstInterval -gt 0 }).Count
$down = ($heads | Where-Object { $_.FirstInterval -lt 0 }).Count
"First move: up $up ($([Math]::Round(100.0 * $up / $n, 1))%), down $down ($([Math]::Round(100.0 * $down / $n, 1))%), repeat $($n - $up - $down) ($([Math]::Round(100.0 * ($n - $up - $down) / $n, 1))%)"
""
$d1 = @($heads | ForEach-Object { $_.FirstDurQuarters })
$dRest = @($heads | ForEach-Object { $_.Durs | Select-Object -Skip 1 })
$long = ($heads | Where-Object { $_.LongFirstOpening }).Count
"Opening rhythm (quarters): first tone median $((@($d1 | Sort-Object))[[int]($n / 2)]), mean $([Math]::Round(($d1 | Measure-Object -Average).Average, 2)); tones 2-4 mean $([Math]::Round(($dRest | Measure-Object -Average).Average, 2))"
"Long-first openings (first tone >= half note AND longer than its successor): $long ($([Math]::Round(100.0 * $long / $n, 1))%)"
