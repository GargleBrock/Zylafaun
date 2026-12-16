#!/usr/bin/perl
# 03_score_csv_check.pl -- does section 17 quote crossing_prevalence.csv / crossing_episodes.csv correctly?
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub openCsv { my ($name) = @_; open my $fh, '<', "$res/$name" or die "$name: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }
sub pct { my ($a, $b) = @_; return $b ? sprintf('%.2f%%', 100*$a/$b) : 'n/a'; }
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n;
  return $n % 2 ? $s[($n-1)/2] : sprintf('%s (middle values %s, %s)', ($s[$n/2-1]+$s[$n/2])/2, $s[$n/2-1], $s[$n/2]); }
sub pctile { my ($p, @v) = @_; my @s = sort { $a <=> $b } @v; my $n = @s; return 'n/a' unless $n;
  my $k = int($p*$n + 0.999999) - 1; $k = 0 if $k < 0; $k = $n-1 if $k > $n-1;   # nearest-rank
  my $pos = $p*($n-1); my $lo = int($pos); my $hi = $lo+1 > $n-1 ? $n-1 : $lo+1; my $interp = $s[$lo] + ($pos-$lo)*($s[$hi]-$s[$lo]);
  return sprintf('%s (nearest-rank; interpolated %.2f)', $s[$k], $interp); }

# ---------- prevalence ----------
my ($fh, $ix) = openCsv('crossing_prevalence.csv');
my (%agg, %filesCrossedAdj, %filesCrossedAny, %filesAdj, %pairEp, %pctBad);
my $rows = 0;
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1; $rows++;
  my ($file,$kind,$class,$eq,$both,$cr,$cpct,$un,$ep) = @v[$ix->{File},$ix->{PairKind},$ix->{PairClass},$ix->{EqualNamed},$ix->{BothSoundingTicks},$ix->{CrossedTicks},$ix->{CrossedPct},$ix->{UnisonTicks},$ix->{Episodes}];
  my $eqk = $eq eq 'True' ? 'equal' : 'diff';
  for my $key ("$kind|all|all", "$kind|$eqk|all", "$kind|all|$class", "$kind|$eqk|$class") {
    $agg{$key}{both} += $both; $agg{$key}{cr} += $cr; $agg{$key}{un} += $un; $agg{$key}{ep} += $ep; $agg{$key}{rows}++; }
  if ($kind eq 'adjacent') { $filesAdj{$file}++; $filesCrossedAdj{$file}++ if $cr > 0; }
  $filesCrossedAny{$file}++ if $cr > 0;
  $pairEp{"$file|$v[$ix->{UpperScoreIndex}]|$v[$ix->{LowerScoreIndex}]"} = $ep;
  if ($both > 0) { my $my = 100*$cr/$both; $pctBad{"$file $v[$ix->{UpperScoreIndex}]-$v[$ix->{LowerScoreIndex}] file=$cpct mine=$my"}++ if abs($my - $cpct) > 0.0015; }
}
close $fh;
print "=== crossing_prevalence.csv: $rows rows; CrossedPct disagreeing with CrossedTicks/BothSoundingTicks beyond rounding: ", scalar(keys %pctBad), "\n";
print "   e.g. $_\n" for (sort keys %pctBad)[0..4];
for my $key (sort keys %agg) { my $a = $agg{$key};
  printf "%-45s rows %5d both %12d crossed %s unison %s written %s episodes %d\n", $key, $a->{rows}, $a->{both}, pct($a->{cr},$a->{both}), pct($a->{un},$a->{both}), pct($a->{both}-$a->{cr}-$a->{un},$a->{both}), $a->{ep}; }
printf "movements with an adjacent pair row: %d; with adjacent crossing (CrossedTicks>0): %d; with crossing in any pair: %d (doc: 1,300 of 1,319)\n",
  scalar(keys %filesAdj), scalar(keys %filesCrossedAdj), scalar(keys %filesCrossedAny);
my $otob = $agg{'adjacent|all|outer-top/outer-bottom'}{both} || 0;
printf "adjacent outer-top/outer-bottom both-sounding ticks: %d = %.2f bars of 1536 (doc: 3 bars)\n", $otob, $otob/1536;

# ---------- episodes ----------
($fh, $ix) = openCsv('crossing_episodes.csv');
my (@adj, @diffAdj, @nonadj, %cnt, %pairCount, $dqBad, $maxRow, $maxNon, $maxNonRow);
$rows = 0; $dqBad = 0;
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1; $rows++;
  my %r; $r{$_} = $v[$ix->{$_}] for keys %$ix;
  $dqBad++ if abs($r{DurQuarters}*192 - $r{DurTicks}) > 0.5;
  if ($r{PairKind} eq 'adjacent') {
    push @adj, $r{DurTicks}; push @diffAdj, $r{DurTicks} if $r{EqualNamed} eq 'False';
    $pairCount{"$r{File}|$r{UpperScoreIndex}|$r{LowerScoreIndex}"}++;
    $cnt{class}{$r{PairClass}}++; $cnt{classEq}{"$r{PairClass}|$r{EqualNamed}"}++;
    $cnt{entry}{$r{Entry}}++; $cnt{exit}{$r{Exit}}++; $cnt{exitState}{$r{ExitState}}++; $cnt{station}{$r{Station}}++;
    $cnt{nearLower}++ if $r{NearLowerEntry} eq 'True'; $cnt{nearUpper}++ if $r{NearUpperEntry} eq 'True';
    $cnt{nearEither}++ if $r{NearLowerEntry} eq 'True' || $r{NearUpperEntry} eq 'True';
    $cnt{entryExit}{"$r{Entry}|$r{Exit}"}++;
    $cnt{entryExitState}{"$r{Entry}|$r{ExitState}"}++;
    $cnt{files}{$r{File}}++;
    if (!$maxRow || $r{DurTicks} > $maxRow->{DurTicks}) { $maxRow = \%r; }
  } else {
    push @nonadj, $r{DurTicks}; $cnt{nonFiles}{$r{File}}++;
    if (!$maxNonRow || $r{DurTicks} > $maxNonRow->{DurTicks}) { $maxNonRow = \%r; }
  }
}
close $fh;
printf "\n=== crossing_episodes.csv: %d rows; adjacent %d (doc 23,855); non-adjacent %d (doc 9,576); DurQuarters*192 != DurTicks in %d rows\n", $rows, scalar(@adj), scalar(@nonadj), $dqBad;
printf "movements with adjacent episodes: %d; with any episode: %d\n", scalar(keys %{$cnt{files}}), scalar(keys %{{%{$cnt{files}}, %{$cnt{nonFiles}}}});
# episodes column vs row count per pair
my ($pairsOk, $pairsBad) = (0,0);
for my $k (keys %pairEp) { next unless exists $pairCount{$k} || $pairEp{$k} > 0; if (($pairCount{$k}||0) == $pairEp{$k}) { $pairsOk++ } else { $pairsBad++ } }
printf "pairs where prevalence Episodes == episode rows: %d ok, %d mismatched\n", $pairsOk, $pairsBad;
sub durStats { my ($label, @d) = @_; my $n = @d;
  my @q = map { $_/192 } @d;
  printf "\n--- %s: n=%d\n", $label, $n;
  printf "median quarters: %s; p90: %s; max: %s\n", median(@q), pctile(0.9, @q), (sort { $b <=> $a } @q)[0];
  my %b1 = (le=>[0,0,0,0], lt=>[0,0,0,0]);
  for my $t (@d) { my $i = $t <= 384 ? 0 : $t <= 768 ? 1 : $t <= 1536 ? 2 : 3; $b1{le}[$i]++; my $j = $t < 384 ? 0 : $t < 768 ? 1 : $t < 1536 ? 2 : 3; $b1{lt}[$j]++; }
  for my $c (qw(le lt)) { printf "buckets (%s): up to minim %s (%d), minim-semibreve %s (%d), semibreve-breve %s (%d), longer than breve %s (%d)\n", $c eq 'le' ? 'boundary goes to the shorter bucket, d<=384 etc.' : 'boundary goes to the longer bucket, d<384 etc.',
    pct($b1{$c}[0],$n), $b1{$c}[0], pct($b1{$c}[1],$n), $b1{$c}[1], pct($b1{$c}[2],$n), $b1{$c}[2], pct($b1{$c}[3],$n), $b1{$c}[3]; }
  my ($lt4,$le4,$lt8,$le8) = (0,0,0,0); for my $t (@d) { $lt4++ if $t < 768; $le4++ if $t <= 768; $lt8++ if $t < 1536; $le8++ if $t <= 1536; }
  printf "share shorter than 4q %s; at most 4q %s; shorter than 8q %s; at most 8q %s\n", pct($lt4,$n), pct($le4,$n), pct($lt8,$n), pct($le8,$n);
}
durStats('ADJACENT episodes', @adj);
durStats('ADJACENT differently-named episodes', @diffAdj);
durStats('NON-ADJACENT episodes', @nonadj);
printf "\nlongest adjacent episode: %s | m.%s tick %s | %s (si %s) over %s (si %s) | %s | EqualNamed %s | %d ticks = %s q = %.2f bars\n", map { defined $_ ? $_ : '?' }
  $maxRow->{File}, $maxRow->{Measure}, $maxRow->{StartTick}, $maxRow->{UpperVoice}, $maxRow->{UpperScoreIndex}, $maxRow->{LowerVoice}, $maxRow->{LowerScoreIndex}, $maxRow->{PairClass}, $maxRow->{EqualNamed}, $maxRow->{DurTicks}, $maxRow->{DurQuarters}, $maxRow->{DurTicks}/1536;
printf "longest non-adjacent episode: %s | m.%s | %s over %s | %s q\n", $maxNonRow->{File}, $maxNonRow->{Measure}, $maxNonRow->{UpperVoice}, $maxNonRow->{LowerVoice}, $maxNonRow->{DurQuarters};
print "\n--- adjacent episode counts by PairClass (doc: internal/internal 16,478 of 23,855; outer-bottom 2,530)\n";
printf "   %-28s %6d\n", $_, $cnt{class}{$_} for sort keys %{$cnt{class}};
printf "   %-28s %6d\n", $_, $cnt{classEq}{$_} for sort keys %{$cnt{classEq}};
for my $k (qw(entry exit exitState station)) { print "--- adjacent $k counts:\n"; my $tot = 0; $tot += $_ for values %{$cnt{$k}};
  printf "   %-22s %6d  %s\n", $_, $cnt{$k}{$_}, pct($cnt{$k}{$_}, $tot) for sort { $cnt{$k}{$b} <=> $cnt{$k}{$a} } keys %{$cnt{$k}}; }
print "--- adjacent Entry x Exit:\n";
printf "   %-36s %6d\n", $_, $cnt{entryExit}{$_} for sort keys %{$cnt{entryExit}};
# single-mover analysis
for my $variant (['upper-moves/lower-moves only', 0], ['including re-entry as single mover', 1]) {
  my ($same,$other,$both,$tot) = (0,0,0,0);
  for my $k (keys %{$cnt{entryExit}}) { my ($en,$ex) = split /\|/, $k; next if $ex eq 'rest';
    next unless $en eq 'upper-moves' || $en eq 'lower-moves' || ($variant->[1] && $en eq 're-entry');
    my $c = $cnt{entryExit}{$k}; $tot += $c;
    if ($ex eq 'both-yield') { $both += $c }
    elsif (($en eq 'upper-moves' && $ex eq 'upper-yields') || ($en eq 'lower-moves' && $ex eq 'lower-yields')) { $same += $c }
    elsif ($en eq 're-entry') { $other += 0; $same += 0; $cnt{reentryNonRest} += $c; }
    else { $other += $c } }
  printf "--- single-mover entries not ended by rest (%s): n=%d same returns %s, other yields %s, both %s%s\n", $variant->[0], $tot, pct($same,$tot), pct($other,$tot), pct($both,$tot),
    $variant->[1] ? " (re-entry single-yield rows $cnt{reentryNonRest} unassignable)" : ''; }
my $na = scalar @adj;
printf "--- near entry (adjacent): lower %d %s; upper %d %s; either %d %s (doc 30.7 / 23.0 / 48.7)\n", $cnt{nearLower}, pct($cnt{nearLower},$na), $cnt{nearUpper}, pct($cnt{nearUpper},$na), $cnt{nearEither}, pct($cnt{nearEither},$na);
