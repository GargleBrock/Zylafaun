# Internal-voice line battery (2026-08-10, ordered with the line-shape
# formalization; ruling C39.4 in the counterpoint thread names the order):
# the section-3.3 contour/extrema battery, run separately for the OUTER-TOP,
# INTERNAL, and OUTER-BOTTOM voices of each movement, so "internal lines are
# freer" becomes measured differences instead of doctrine.
#
# A pass over the analyzer's existing Results files - no score is re-read.
# Voice position is read from the Position column the analyzer stamps on
# every note. A phrase = the notes sharing (File, Voice, Rank,
# PhraseIndex), kept when it has >= 4 notes (the 3.3 convention). Rank is
# part of the key because two voices in one movement may share a name. Measures
# per phrase: how often the maximum is touched (once / twice / more), the
# first-touch position of the maximum in BOTH senses — its ordinal among the
# phrase's notes and its onset's share of the phrase's onset span, which are
# different numbers on two thirds of the corpus's phrases — whether the
# minimum sits at the first or last note, and the final approach (repeat /
# step / leap, with the descending-step share). Output:
# Results\line_battery_by_voice_position.csv and the printed summary; the
# numbers land in Design, etc\PALESTRINA_CORPUS_HEURISTICS.md section 3.4.

$resultsDir = Join-Path $PSScriptRoot "Results"
$notes = Import-Csv (Join-Path $resultsDir "notes.csv")

# Voice position now comes from the analyzer, which stamps it on every note (ISS-162), so this
# script and the analyzer's own by-position rows cannot disagree about which voice is which.
#
# It used to be derived here, keyed on the voice NAME alone, and that was wrong on this corpus:
# many movements carry two voices with the SAME label (tenor/tenor, calto/calto — see section
# 8.1's equal-named pairs). The name key collapsed each such pair into one entry, and the phrase
# grouping below collapsed their phrases together, so a "phrase" could hold notes from two
# different voices and its contour was a fiction. It cost 7,836 internal phrases: 18,701 reported
# against the 26,537 that exist.

function Get-Median([System.Collections.ArrayList]$values) {
    $v = @($values | Sort-Object)
    $c = $v.Count
    $raw = if ($c % 2) { $v[($c - 1) / 2] } else { ($v[$c / 2 - 1] + $v[$c / 2]) / 2 }
    return [Math]::Round($raw, 3)
}

$stats = @{}
foreach ($p in "outer-top", "internal", "outer-bottom") {
    $stats[$p] = [pscustomobject]@{
        Phrases = 0; MaxOnce = 0; MaxTwice = 0
        PeakPositions = New-Object System.Collections.ArrayList
        PeakTimePositions = New-Object System.Collections.ArrayList
        MinAtEdge = 0; MinAtFinal = 0
        FinalRepeat = 0; FinalStep = 0; FinalStepDown = 0; FinalLeap = 0
    }
}

foreach ($ph in ($notes | Group-Object File, Voice, Rank, PhraseIndex)) {
    if ($ph.Count -lt 4) { continue }
    $seq = $ph.Group | Sort-Object { [long]$_.OnTick }
    $pitches = @($seq | ForEach-Object { [int]$_.Pitch })
    $pos = $seq[0].Position
    $s = $stats[$pos]
    $s.Phrases++

    $mm = $pitches | Measure-Object -Maximum -Minimum
    $maxTouches = @($pitches | Where-Object { $_ -eq $mm.Maximum }).Count
    if ($maxTouches -eq 1) { $s.MaxOnce++ } elseif ($maxTouches -eq 2) { $s.MaxTwice++ }
    # TWO peak positions, because they are two different quantities and the document conflated
    # them until 2026-08-16. The NOTE-INDEX position is the peak's ordinal among the phrase's
    # notes; the TIME position is its onset's share of the phrase's onset span, which is what the
    # analyzer's phrase_extrema.csv MaxPosFirst column holds and what section 3.3 reports. They
    # disagree on 29,642 of the corpus's 45,026 phrases, because a phrase's notes are not of
    # equal length. Both are reported so neither section can quote the other's number.
    $firstMax = [Array]::IndexOf($pitches, [int]$mm.Maximum)
    [void]$s.PeakPositions.Add($firstMax / [double]($pitches.Count - 1))
    $firstTick = [long]$seq[0].OnTick
    $lastTick = [long]$seq[-1].OnTick
    $span = $lastTick - $firstTick
    [void]$s.PeakTimePositions.Add($(if ($span -le 0) { 0.5 } else { ([long]$seq[$firstMax].OnTick - $firstTick) / [double]$span }))

    $firstMin = [Array]::IndexOf($pitches, [int]$mm.Minimum)
    $lastMin = [Array]::LastIndexOf($pitches, [int]$mm.Minimum)
    if ($firstMin -eq 0 -or $lastMin -eq $pitches.Count - 1) { $s.MinAtEdge++ }
    if ($lastMin -eq $pitches.Count - 1) { $s.MinAtFinal++ }

    $approach = $pitches[-1] - $pitches[-2]
    $a = [Math]::Abs($approach)
    if ($a -eq 0) { $s.FinalRepeat++ }
    elseif ($a -le 2) { $s.FinalStep++; if ($approach -lt 0) { $s.FinalStepDown++ } }
    else { $s.FinalLeap++ }
}

$rows = @()
"Internal-voice line battery (phrases >= 4 notes)"
"{0,-13} {1,7} {2,9} {3,10} {4,10} {5,9} {6,10} {7,10} {8,9} {9,11} {10,9}" -f `
    "position", "phrases", "max-once%", "max<=2x%", "peak-note", "peak-time", "min@edge%", "min@final%", "final-rpt%", "final-step%", "(down%)"
foreach ($p in "outer-top", "internal", "outer-bottom") {
    $s = $stats[$p]
    if ($s.Phrases -eq 0) { continue }
    # Medians at THREE decimals, and the true even-count average. Two decimals were enough to
    # make the top and internal rows look different (0.28 against 0.29) and that difference was
    # quoted in section 3.4 as a finding. Corrected 2026-08-16.
    $med = Get-Median $s.PeakPositions
    $medTime = Get-Median $s.PeakTimePositions
    $row = [pscustomobject]@{
        Position = $p; Phrases = $s.Phrases
        MaxOncePct = [Math]::Round(100.0 * $s.MaxOnce / $s.Phrases, 1)
        MaxAtMostTwicePct = [Math]::Round(100.0 * ($s.MaxOnce + $s.MaxTwice) / $s.Phrases, 1)
        PeakNoteIndexMedian = $med
        PeakTimePositionMedian = $medTime
        MinAtEdgePct = [Math]::Round(100.0 * $s.MinAtEdge / $s.Phrases, 1)
        MinAtFinalPct = [Math]::Round(100.0 * $s.MinAtFinal / $s.Phrases, 1)
        FinalRepeatPct = [Math]::Round(100.0 * $s.FinalRepeat / $s.Phrases, 1)
        FinalStepPct = [Math]::Round(100.0 * $s.FinalStep / $s.Phrases, 1)
        FinalStepDownPct = [Math]::Round(100.0 * $s.FinalStepDown / $s.Phrases, 1)
        FinalLeapPct = [Math]::Round(100.0 * $s.FinalLeap / $s.Phrases, 1)
    }
    $rows += $row
    "{0,-13} {1,7} {2,9} {3,10} {4,10} {5,9} {6,10} {7,10} {8,9} {9,11} {10,9}" -f `
        $row.Position, $row.Phrases, $row.MaxOncePct, $row.MaxAtMostTwicePct,
        $row.PeakNoteIndexMedian, $row.PeakTimePositionMedian, $row.MinAtEdgePct, $row.MinAtFinalPct,
        $row.FinalRepeatPct, $row.FinalStepPct, $row.FinalStepDownPct
}
$rows | Export-Csv (Join-Path $resultsDir "line_battery_by_voice_position.csv") -NoTypeInformation -Encoding utf8
