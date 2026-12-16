#!/usr/bin/perl
# Audit sonority-sequence / §18.6 : M4 (per-voice literal restatement) and M5 (whole-texture literal repeat).
#  - figure_restatements.csv and slice_repeats.csv aggregates
#  - M4 recomputed from notes.csv ; M5 recomputed from notes.csv (voice-exact) and from slices.csv (surface slices)
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub rd { my $l = shift; chomp $l; $l =~ s/\r$//; return split /,/, $l; }

# ---- mode per file ----
my %modeOf; open my $E, '<', "$R/skeleton_entries.csv" or die $!; <$E>; while (<$E>) { my @f = rd($_); $modeOf{$f[0]} = $f[1]; } close $E;

# ---- figure_restatements.csv ----
open my $FR, '<', "$R/figure_restatements.csv" or die $!; <$FR>;
my (%kind, %kindStm, %rgPos, %rgMode, %fileKey, %rgNC);
while (<$FR>) { my @f = rd($_); # File,Mode,Voice,Position,Kind,NoteCount,Statements,StartTick,Measure
  $kind{$f[4]}++; $kindStm{$f[4]}{$f[6]}++; if ($f[4] eq 'rest-group') { $rgPos{$f[3]}++; $rgMode{$f[1]}++; $rgNC{$f[5]}++; }
  $fileKey{$f[4]}{"$f[0]|$f[2]|$f[7]"} = $f[6]; }
close $FR;
print "FIGURE_RESTATEMENTS by kind: ", join(', ', map { "$_=$kind{$_}" } sort keys %kind), "\n";
for my $k (sort keys %kindStm) { print "  $k statements: ", join(', ', map { "$_ x$kindStm{$k}{$_}" } sort keys %{$kindStm{$k}}), "\n"; }
print "  rest-group by position: ", join(', ', map { "$_=$rgPos{$_}" } sort keys %rgPos), "\n";
print "  rest-group by note count: ", join(', ', map { "$_:$rgNC{$_}" } sort { $a <=> $b } keys %rgNC), "\n";

# ---- notes.csv ----
open my $N, '<', "$R/notes.csv" or die $!; my $h = <$N>;
my (%notesFile, %voiceNotes, $nTot, %vpos, %fileEnd);
while (<$N>) { my @f = rd($_); # File,Voice,Rank,Position,OnTick,DurTicks,Pitch,Name,Measure,Beat,PhraseIndex,ScoreIndex
  $nTot++; $notesFile{$f[0]}++; my $vk = "$f[0]|$f[1]|$f[2]"; push @{$voiceNotes{$vk}}, [$f[4], $f[5], $f[6]]; $vpos{$vk} = $f[3];
  my $end = $f[4] + $f[5]; $fileEnd{$f[0]} = $end if !exists $fileEnd{$f[0]} || $end > $fileEnd{$f[0]}; }
close $N;
print "NOTES total = $nTot ; files = ", scalar(keys %notesFile), " ; voices = ", scalar(keys %voiceNotes), "\n";
my %notesMode; $notesMode{$modeOf{$_} // 'NO-MODE'} += $notesFile{$_} for keys %notesFile;
print "  rest-group restatements per 1,000 notes by mode:\n";
printf "    %-12s %3d / %6d notes = %.3f per 1,000\n", $_, $rgMode{$_}||0, $notesMode{$_}, 1000*($rgMode{$_}||0)/$notesMode{$_} for sort keys %notesMode;
printf "  all rest-group per 1,000 notes = %.3f\n", 1000*$kind{'rest-group'}/$nTot;

# ---- M4 recomputation ----
my (%rg, %rgStm, %rgByNC, %rgPosMine, %win, %winStm, %rgMineKey, %winMineKey, %winEvery);
for my $vk (sort keys %voiceNotes) {
  my ($file, $voice, $rank) = split /\|/, $vk;
  my @n = sort { $a->[0] <=> $b->[0] } @{$voiceNotes{$vk}};
  # rest-delimited groups
  my @groups; my @cur; my $prevEnd;
  for my $x (@n) { if (defined $prevEnd && $x->[0] > $prevEnd) { push @groups, [@cur]; @cur = (); } push @cur, $x; my $e = $x->[0]+$x->[1]; $prevEnd = (defined $prevEnd && $prevEnd > $e && @cur > 1) ? $prevEnd : $e; }
  push @groups, [@cur] if @cur;
  my @sig = map { join(' ', map { "$_->[2]:$_->[1]" } @$_) } @groups;
  # consecutive identical groups
  my $i = 0;
  while ($i < @groups - 1) {
    if ($sig[$i] eq $sig[$i+1]) { my $k = $i+1; while ($k+1 < @groups && $sig[$k+1] eq $sig[$i]) { $k++; } my $stm = $k - $i + 1; my $nc = scalar @{$groups[$i]};
      $rg{all}++; $rgStm{$stm}++; $rgByNC{$nc}++; if ($nc >= 4) { $rg{ge4}++; $rgPosMine{$vpos{$vk}}++; $rgMineKey{"$file|$voice|$groups[$i][0][0]"} = $stm; $rgMineKey{"2nd:$file|$voice|$groups[$i+1][0][0]"} = $stm; }
      $i = $k + 1; } else { $i++; }
  }
  # windows inside one group
  for my $g (@groups) { my @s = map { "$_->[2]:$_->[1]" } @$g;
    for my $w (3, 4, 5) { my $j = 0;
      while ($j + 2*$w <= @s) {
        my $a = join(' ', @s[$j..$j+$w-1]); my $b = join(' ', @s[$j+$w..$j+2*$w-1]);
        if ($a eq $b) { $winEvery{$w}++; my $stm = 2; while ($j + ($stm+1)*$w <= @s && join(' ', @s[$j+$stm*$w..$j+($stm+1)*$w-1]) eq $a) { $stm++; }
          $win{$w}++; $winStm{$w}{$stm}++; $winMineKey{$w}{"$file|$voice|$g->[$j][0]"} = $stm; $winMineKey{$w}{"2nd:$file|$voice|$g->[$j+$w][0]"} = $stm; $j += $stm*$w; }
        else { $j++; }
      } } }
}
printf "M4 RECOMPUTED rest-group restatements: all sizes %d ; note count >= 4 : %d\n", $rg{all}||0, $rg{ge4}||0;
print "  by note count: ", join(', ', map { "$_:$rgByNC{$_}" } sort { $a <=> $b } keys %rgByNC), "\n";
print "  statements (all sizes): ", join(', ', map { "$_ x$rgStm{$_}" } sort keys %rgStm), "\n";
print "  position (nc>=4): ", join(', ', map { "$_=$rgPosMine{$_}" } sort keys %rgPosMine), "\n";
my $m1 = grep { exists $fileKey{'rest-group'}{$_} } grep { !/^2nd:/ } keys %rgMineKey; my $m2 = grep { exists $fileKey{'rest-group'}{substr($_,4)} } grep { /^2nd:/ } keys %rgMineKey;
printf "  file rest-group rows matched by (file,voice,start of FIRST statement) = %d ; by start of SECOND statement = %d ; file rows = %d\n", $m1, $m2, scalar keys %{$fileKey{'rest-group'}};
for my $w (3, 4, 5) { printf "  window-%d: non-overlapping occurrences %d (every position %d) ; statements %s ; file rows %d ; matched by first-start %d, by second-start %d\n", $w, $win{$w}||0, $winEvery{$w}||0,
  join('/', map { "$_ x$winStm{$w}{$_}" } sort keys %{$winStm{$w}||{}}), scalar keys %{$fileKey{"window-$w"}||{}},
  scalar(grep { exists $fileKey{"window-$w"}{$_} } grep { !/^2nd:/ } keys %{$winMineKey{$w}||{}}), scalar(grep { exists $fileKey{"window-$w"}{substr($_,4)} } grep { /^2nd:/ } keys %{$winMineKey{$w}||{}}); }
# which file rows are unmatched
for my $k ('rest-group') { my @um = grep { !exists $rgMineKey{$_} } keys %{$fileKey{$k}}; print "  file $k rows not found by first-start: ", scalar(@um), (@um ? "  e.g. $um[0]" : ''), "\n"; }
for my $w (3, 4, 5) { my @um = grep { !exists $winMineKey{$w}{$_} } keys %{$fileKey{"window-$w"}}; print "  file window-$w rows not found by first-start: ", scalar(@um), (@um ? "  e.g. $um[0]" : ''), "\n"; }

# ---- slice_repeats.csv ----
open my $SR, '<', "$R/slice_repeats.csv" or die $!; <$SR>;
my (%srFiles, $srTot, $srM13, %srWin, %srKey);
while (<$SR>) { my @f = rd($_); $srTot++; $srFiles{$f[0]}++; $srM13++ if $f[4] <= 3; $srWin{$f[2]}++; $srKey{"$f[0]|$f[3]"}++; }
close $SR;
printf "SLICE_REPEATS rows = %d ; windows %s ; distinct files = %d ; in measures 1-3 = %d ; measure 1 = %d\n", $srTot, join('/', map { "$_=$srWin{$_}" } keys %srWin), scalar(keys %srFiles), $srM13, scalar(grep { 1 } ());

# ---- M5 from notes.csv (voice-exact) ----
sub m5notes { my ($W, $grid) = @_;  # window length, grid step
  my ($count, $matchT, $matchTm, %perFile) = (0, 0, 0);
  my %byFile; for my $vk (keys %voiceNotes) { my ($file) = split /\|/, $vk; push @{$byFile{$file}}, $vk; }
  for my $file (keys %byFile) {
    my %sig;  # window start -> signature string
    for my $vk (sort @{$byFile{$file}}) {
      for my $x (@{$voiceNotes{$vk}}) { my ($on, $dur, $p) = @$x; my $end = $on + $dur;
        my $ws = int($on / $grid) * $grid; $ws -= $grid while $ws > $on; # windows starting at multiples of grid that overlap the note
        for (my $s = int(($on - $W + $grid) / $grid) * $grid; $s < $end; $s += $grid) { next if $s < 0 || $s + $W <= $on;
          my $a = $on > $s ? $on : $s; my $b = $end < $s + $W ? $end : $s + $W; next if $b <= $a;
          $sig{$s} .= sprintf("%s:%d:%d:%d:%d;", $vk, $a - $s, $b - $a, $p, $on >= $s ? 1 : 0); } } }
    for my $s (sort { $a <=> $b } keys %sig) { my $prev = $s - $W; next unless exists $sig{$prev};
      if ($sig{$s} eq $sig{$prev}) { $count++; $perFile{$file}++; $matchT++ if $srKey{"$file|$s"}; $matchTm++ if $srKey{"$file|$prev"}; } }
  }
  return ($count, $matchT, $matchTm, scalar(keys %perFile), $perFile{(grep { /Sicut_cervus/ } keys %perFile)[0] // ''} // 0);
}
for my $spec ([768, 768, 'semibreve on semibreve grid'], [1536, 1536, 'breve on breve grid'], [1536, 768, 'breve on semibreve grid']) {
  my ($c, $mt, $mtm, $nf, $motet) = m5notes($spec->[0], $spec->[1]);
  printf "M5 from notes.csv, %-28s : repeats = %d in %d files (motet %d) ; rows of slice_repeats matched with Tick = second window %d / Tick = first window %d\n", $spec->[2], $c, $nf, $motet, $mt, $mtm;
}

# ---- M5 from slices.csv ----
open my $S, '<', "$R/slices.csv" or die $!; <$S>;
my %sl; while (<$S>) { my @f = rd($_); push @{$sl{$f[0]}}, [$f[1], $f[2], $f[7], $f[6], $f[5]]; } close $S;  # start, dur, pitches, attacks, voices
sub m5slices { my ($W, $grid, $requireSound) = @_; my ($count, $mt, $mtm, %perFile) = (0, 0, 0);
  for my $file (keys %sl) { my %sig; my %sound;
    for my $x (@{$sl{$file}}) { my ($on, $dur, $pit, $att, $vo) = @$x; my $end = $on + $dur;
      for (my $s = int(($on - $W + $grid) / $grid) * $grid; $s < $end; $s += $grid) { next if $s < 0 || $s + $W <= $on;
        my $a = $on > $s ? $on : $s; my $b = $end < $s + $W ? $end : $s + $W; next if $b <= $a;
        $sig{$s} .= sprintf("%d:%d:%s:%d;", $a - $s, $b - $a, $pit, $on >= $s ? $att : 0); $sound{$s} = 1 if $vo > 0; } }
    for my $s (sort { $a <=> $b } keys %sig) { my $prev = $s - $W; next unless exists $sig{$prev}; next if $requireSound && !$sound{$s};
      if ($sig{$s} eq $sig{$prev}) { $count++; $perFile{$file}++; $mt++ if $srKey{"$file|$s"}; $mtm++ if $srKey{"$file|$prev"}; } } }
  return ($count, $mt, $mtm, scalar(keys %perFile), $perFile{(grep { /Sicut_cervus/ } keys %perFile)[0] // ''} // 0); }
for my $spec ([768, 768, 'semibreve on semibreve grid'], [1536, 1536, 'breve on breve grid'], [1536, 768, 'breve on semibreve grid']) {
  my ($c, $mt, $mtm, $nf, $motet) = m5slices($spec->[0], $spec->[1], 1);
  printf "M5 from slices.csv, %-27s : repeats = %d in %d files (motet %d) ; matched Tick=second %d / first %d\n", $spec->[2], $c, $nf, $motet, $mt, $mtm;
}
