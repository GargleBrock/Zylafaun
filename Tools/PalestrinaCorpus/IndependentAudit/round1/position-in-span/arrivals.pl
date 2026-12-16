#!/usr/bin/perl
# arrivals.pl - recompute table 5 (elision, general pause, voices at the arrival) from notes.csv
# and cadences.csv, compare per arrival with positional_arrivals.csv, and recompute table 6
# (time-weighted sounding voices per decile) from notes.csv and positional_spans.csv.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $me  = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/position-in-span";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my (%spans, %cad, %arrFile);
{ my ($fh, $ix) = openhdr("$res/positional_spans.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; push @{$spans{$f[$ix->{File}]}}, [$f[$ix->{StartTick}], $f[$ix->{EndTick}], $f[$ix->{BelowDecileFloor}] eq 'True' ? 1 : 0] } }
{ my ($fh, $ix) = openhdr("$res/cadences.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; next if $f[$ix->{Susp}] eq 'None'; push @{$cad{$f[$ix->{File}]}}, [$f[$ix->{Tick}], $f[$ix->{Evaded}] eq 'True' ? 1 : 0] } }
{ my ($fh, $ix) = openhdr("$res/positional_arrivals.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; push @{$arrFile{$f[$ix->{File}]}{$f[$ix->{Tick}]}}, { ev => $f[$ix->{Evaded}], q => $f[$ix->{QuartersToNearestEntry}], sb => $f[$ix->{EntryWithinSemibreveAfter}], br => $f[$ix->{EntryWithinBreveAfter}], gp => $f[$ix->{GeneralPause}], va => $f[$ix->{VoicesAtArrival}], vm => $f[$ix->{VoicesAfterMinim}] } } }

my %T; # table 5 accumulators by set (resolved/evaded) and movement-set (all / with-spans)
my (%dec, $decTicks, %arrv, %cmp);
sub addT { my ($set, $k, $v) = @_; $T{$set}{$k} += $v }
sub median { my @s = sort { $a <=> $b } @{$_[0]}; my $n = @s; return 'n/a' unless $n; $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2 }
my %medians;
my $curFile = ''; my @cur;
sub process_file {
  my ($file, $notes) = @_;  # [rank, on, dur, phrase]
  # timeline of sounding voices
  my %delta; for (@$notes) { $delta{$_->[1]}++; $delta{$_->[1] + $_->[2]}-- }
  my @ticks = sort { $a <=> $b } keys %delta; my @cnt; my $c = 0; for (@ticks) { $c += $delta{$_}; push @cnt, $c }
  my $find = sub { my $t = shift; my ($lo, $hi) = (0, $#ticks); return -1 if $t < $ticks[0]; while ($lo < $hi) { my $m = int(($lo+$hi+1)/2); if ($ticks[$m] <= $t) { $lo = $m } else { $hi = $m - 1 } } $lo };
  my $voicesAt = sub { my $i = $find->(shift); $i < 0 ? 0 : $cnt[$i] };
  my $integrate = sub { my ($a, $b) = @_; my $i = $find->($a); my $sum = 0; my $pos = $a;
    if ($i < 0) { $i = 0; $pos = $ticks[0] < $b ? $ticks[0] : $b }
    while ($pos < $b) { my $next = $i + 1 <= $#ticks ? $ticks[$i+1] : $b; $next = $b if $next > $b; $sum += $cnt[$i] * ($next - $pos); $pos = $next; $i++; last if $i > $#ticks } $sum };
  my $minOver = sub { my ($a, $b) = @_; my $i = $find->($a); return 0 if $i < 0; my $min = $cnt[$i]; my $j = $i + 1; while ($j <= $#ticks && $ticks[$j] < $b) { $min = $cnt[$j] if $cnt[$j] < $min; $j++ } $min };
  my $silenceLen = sub { my ($a, $b) = @_; my $i = $find->($a); my $best = 0; my $pos = $a; if ($i < 0) { $i = 0; $pos = $ticks[0] }
    while ($pos < $b && $i <= $#ticks) { my $next = $i + 1 <= $#ticks ? $ticks[$i+1] : $b; $next = $b if $next > $b; if ($cnt[$i] == 0) { my $len = $next - $pos; $best = $len if $len > $best } $pos = $next; $i++ } $best };
  # phrase entries: first note of each (rank, phrase)
  my %seen; my @entries; for (@$notes) { my $k = "$_->[0]|$_->[3]"; next if $seen{$k}++; push @entries, $_->[1] } @entries = sort { $a <=> $b } @entries;
  my $hasSpans = exists $spans{$file};
  for my $cd (@{$cad{$file} || []}) { my ($t, $ev) = @$cd; my $set = $ev ? 'evaded' : 'resolved';
    my @sets = ($set); push @sets, "$set/with-spans" if $hasSpans;
    my ($near, $any, $sb0, $sb1, $br0, $br1) = (undef, 0, 0, 0, 0, 0);
    for my $e (@entries) { my $off = $e - $t; next if $off < -384; last if $off > 1536; $any = 1; $near = $off if !defined $near || abs($off) < abs($near) || (abs($off) == abs($near) && $off > $near);
      $sb0 = 1 if $off >= 0 && $off <= 768; $sb1 = 1 if $off > 0 && $off <= 768; $br0 = 1 if $off >= 0 && $off <= 1536; $br1 = 1 if $off > 0 && $off <= 1536 }
    my $va = $voicesAt->($t); my $vm = $voicesAt->($t + 384);
    my $gpAny = $minOver->($t, $t + 768) == 0 ? 1 : 0; my $gpQ = $silenceLen->($t, $t + 768) >= 192 ? 1 : 0; my $gpAnyExcl = $minOver->($t + 1, $t + 768) == 0 ? 1 : 0;
    for my $s (@sets) { addT($s, 'n', 1); addT($s, 'any', $any); addT($s, 'sb0', $sb0); addT($s, 'sb1', $sb1); addT($s, 'br0', $br0); addT($s, 'br1', $br1); addT($s, 'va', $va); addT($s, 'vm', $vm); addT($s, 'gpAny', $gpAny); addT($s, 'gpQ', $gpQ); addT($s, 'gpAnyExcl', $gpAnyExcl); push @{$medians{$s}}, $near / 192 if defined $near }
    # compare with the file's row(s) at this tick
    if (my $rows = $arrFile{$file}{$t}) { my $r = $rows->[0]; $cmp{rows}++;
      $cmp{'va-agree'}++ if $r->{va} == $va; $cmp{'vm-agree'}++ if $r->{vm} == $vm;
      $cmp{'q-agree'}++ if (defined $near ? sprintf("%.2f", $near/192) + 0 : '') eq ($r->{q} eq '' ? '' : $r->{q} + 0);
      $cmp{'q-empty-vs-mine-' . (defined $near ? 'defined' : 'empty')}++ if $r->{q} eq '';
      $cmp{'sb0-agree'}++ if ($r->{sb} eq 'True') == $sb0; $cmp{'sb1-agree'}++ if ($r->{sb} eq 'True') == $sb1;
      $cmp{'br0-agree'}++ if ($r->{br} eq 'True') == $br0; $cmp{'br1-agree'}++ if ($r->{br} eq 'True') == $br1;
      $cmp{'gpAny-agree'}++ if ($r->{gp} eq 'True') == $gpAny; $cmp{'gpQ-agree'}++ if ($r->{gp} eq 'True') == $gpQ; $cmp{'gpAnyExcl-agree'}++ if ($r->{gp} eq 'True') == $gpAnyExcl;
      $cmp{'file-gp-true'}++ if $r->{gp} eq 'True'; $cmp{'mine-gpAny-true'}++ if $gpAny; $cmp{'mine-gpQ-true'}++ if $gpQ; }
    else { $cmp{'cadence-not-in-arrivals-file'}++ }
  }
  # table 6
  for my $sp (@{$spans{$file} || []}) { my ($s, $e, $below) = @$sp;
    $arrv{n}++; $arrv{va} += $voicesAt->($e); $arrv{vm} += $voicesAt->($e + 384);
    next if $below; my $len = $e - $s;
    for my $d (0..9) { my $a = $s + $len * $d / 10; my $b = $s + $len * ($d + 1) / 10;
      # integrate over fractional boundaries: use integer-tick walk with fractional ends
      my ($ia, $ib) = (int($a), int($b)); my $sum = 0;
      if ($ia == $ib) { $sum = $voicesAt->($ia) * ($b - $a) } else {
        $sum += $voicesAt->($ia) * ($ia + 1 - $a) if $a > $ia; my $from = $a > $ia ? $ia + 1 : $ia;
        $sum += $integrate->($from, $ib); $sum += $voicesAt->($ib) * ($b - $ib) if $b > $ib }
      $dec{$d}{sum} += $sum; $dec{$d}{ticks} += $b - $a } }
}
my ($fh, $ix) = openhdr("$res/notes.csv");
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $rank, $on, $dur, $phrase) = @f[$ix->{File}, $ix->{Rank}, $ix->{OnTick}, $ix->{DurTicks}, $ix->{PhraseIndex}];
  if ($file ne $curFile) { process_file($curFile, \@cur) if @cur; @cur = (); $curFile = $file } push @cur, [$rank, $on, $dur, $phrase] }
process_file($curFile, \@cur) if @cur;
print "TABLE 5 (per suspension-cadence row in cadences.csv)\n";
for my $s (sort keys %T) { my $h = $T{$s}; my $n = $h->{n};
  printf "%-22s n=%d  any entry in [-1 minim,+1 breve] %.1f%%  within semibreve after: [0,4q] %.1f%% (0,4q] %.1f%%  within breve after: [0,8q] %.1f%% (0,8q] %.1f%%  nearest entry median %s q  general pause: any instant %.2f%%, >=1 quarter %.2f%%, excluding the instant itself %.2f%%  voices at arrival %.3f  one minim later %.3f\n",
    $s, $n, 100*$h->{any}/$n, 100*$h->{sb0}/$n, 100*$h->{sb1}/$n, 100*$h->{br0}/$n, 100*$h->{br1}/$n, median($medians{$s}), 100*$h->{gpAny}/$n, 100*$h->{gpQ}/$n, 100*$h->{gpAnyExcl}/$n, $h->{va}/$n, $h->{vm}/$n }
print "per-arrival comparison with positional_arrivals.csv: ", join('; ', map {"$_=$cmp{$_}"} sort keys %cmp), "\n";
print "TABLE 6 time-weighted voices per decile: ", join(' ', map { sprintf "%.3f", $dec{$_}{sum}/$dec{$_}{ticks} } 0..9), "\n";
print "  decile ticks: ", join(' ', map { sprintf "%.0f", $dec{$_}{ticks} } 0..9), "\n";
printf "  at arrival (span ends, n=%d) %.3f; one minim later %.3f\n", $arrv{n}, $arrv{va}/$arrv{n}, $arrv{vm}/$arrv{n};
