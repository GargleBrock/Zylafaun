#!/usr/bin/perl
# §7.3 coupling, §7.4 chord-change metre + block bass, §7.5 openings/deciles/cadence windows/D-open — from slices.csv, triad_runs.csv, cadences.csv
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'NA' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2; }
sub pctl { my ($p, @v) = @_; my @s = sort { $a <=> $b } @v; my $n = @s; my $nr = $s[int($p*$n + 0.999999) - 1]; my $x = $p*($n-1); my $lo = int($x); my $hi = $lo < $n-1 ? $lo+1 : $lo; my $li = $s[$lo] + ($x-$lo)*($s[$hi]-$s[$lo]); return $nr == $li ? "$nr" : "$nr (nearest-rank) / $li (interp)"; }
sub p { sprintf('%.2f%%', 100*shift) }
my %pcmap = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub midi { my $n = shift; $n =~ /^([A-G])([#b]?)(-?\d+)$/ or die "bad pitch $n"; my $v = $pcmap{$1}; $v++ if $2 eq '#'; $v-- if $2 eq 'b'; return $v + 12*($3+1); }

# blocks per file
my %blocks; my $sumcc = 0;
open my $T, '<', "$res/triad_runs.csv" or die; my $h = <$T>;
while (<$T>) { chomp; tr/\r//d; my @c = split /,/; next unless $c[11] eq 'True'; push @{$blocks{$c[0]}}, [$c[1], $c[2]]; $sumcc += $c[6]; }
close $T; printf "blocks loaded: %d, sum ChordChanges %d\n", scalar(map { @$_ } values %blocks), $sumcc;
# cadences per file: suspension cadences (Susp ne None), and non-evaded subset
my (%cadAll, %cadNE, %cadAny);
open my $C, '<', "$res/cadences.csv" or die; $h = <$C>;
my ($ncadS, $ncadSNE, $ncadAll) = (0,0,0);
while (<$C>) { chomp; tr/\r//d; my @c = split /,/; my ($f,$tick,$ev,$susp) = @c[0,1,7,9]; $ncadAll++; push @{$cadAny{$f}}, $tick;
  next if $susp eq 'None'; $ncadS++; push @{$cadAll{$f}}, $tick; if ($ev eq 'False') { $ncadSNE++; push @{$cadNE{$f}}, $tick; } }
close $C; print "cadence rows $ncadAll; with suspension $ncadS; suspension and not evaded $ncadSNE\n";

# stream slices grouped by file
my (%seen, @cur, $curf);
my (%kN, %kT); # 7.3
my (%openClass, @firstT, @firstT0); # 7.5
my (@decT, @decD, @decTot) = ((0)x10, (0)x10, (0)x10);      # exact time split
my (@decTs, @decDs, @decTots) = ((0)x10, (0)x10, (0)x10);   # whole slice assigned by its start tick
my (@decTm, @decDm, @decTotm) = ((0)x10, (0)x10, (0)x10);   # whole slice assigned by its midpoint
my ($dopenTot, $dopenLe3, $dopen5, $dopen4, $dopenOther, $dopenN, $dopenLe3N) = (0,0,0,0,0,0,0);
my %win; # cadence windows: key -> [Ttick, tot]
# window definitions: [name, map, lo, hi] -> window [t+lo, t+hi)
my @winDefs = (['susp(all) ±192', \%cadAll, -192, 192], ['any cadence ±192', \%cadAny, -192, 192],
  ['NE ±192', \%cadNE, -192, 192], ['NE ±96', \%cadNE, -96, 96], ['NE [0,192)', \%cadNE, 0, 192], ['NE [-192,0)', \%cadNE, -192, 0], ['NE ±384', \%cadNE, -384, 384], ['NE [0,384)', \%cadNE, 0, 384], ['NE ±768', \%cadNE, -768, 768]);
for my $lo (-768, -576, -384, -288, -192, -96, 0) { for my $hi (0, 96, 192, 288, 384, 576, 768) { next unless $hi > $lo; push @winDefs, ["grid NE [$lo,$hi)", \%cadNE, $lo, $hi]; push @winDefs, ["grid all-susp [$lo,$hi)", \%cadAll, $lo, $hi]; } }
# cadence sub-populations (non-evaded suspension cadences): FullStop true/false, movement-final excluded
my (%cadFS, %cadNFS, %cadNotFinal);
open $C, '<', "$res/cadences.csv" or die; $h = <$C>; while (<$C>) { chomp; tr/\r//d; my @c = split /,/; next unless $c[9] ne 'None' && $c[7] eq 'False'; if ($c[25] eq 'True') { push @{$cadFS{$c[0]}}, $c[1] } else { push @{$cadNFS{$c[0]}}, $c[1] } push @{$cadNotFinal{$c[0]}}, $c[1] unless $c[24] eq 'True'; } close $C;
push @winDefs, ['NE FullStop ±192', \%cadFS, -192, 192], ['NE not-FullStop ±192', \%cadNFS, -192, 192], ['NE not-movement-final ±192', \%cadNotFinal, -192, 192];
my %winS; # slice-based variants: name -> [Tticks, ticks, Tcount, count]
my (%beatR, %beatRQ, %beatRQ32v, %beatR32, %bassR, $bassDesc, $bassMoves, $nchR, $nchRQ) = ((),(),(),(),(),0,0,0,0);
my %file32; # files whose max Beat < 7 (bars of 6 quarters or fewer)

sub beatclass { my $b = shift; return 'strong' if $b == 1 || $b == 5; return 'weak' if $b == 3 || $b == 7; return 'off'; }
sub beatclass32 { my $b = shift; return 'strong' if $b == 1; return 'weak' if $b == 3 || $b == 5; return 'off'; } # alternative reading for 3/2 bars

sub process_file {
  my ($f, $sl) = @_; return unless @$sl;
  @$sl = sort { $a->[0] <=> $b->[0] } @$sl;
  my $fs = $sl->[0][0]; my $fe = $sl->[-1][0] + $sl->[-1][1]; my $span = $fe - $fs;
  my $maxbeat = 0; for (@$sl) { $maxbeat = $_->[2] if $_->[2] > $maxbeat } my $is32 = $maxbeat < 7; $file32{$f} = 1 if $is32;
  # openings
  $openClass{$sl->[0][6]}++;
  my ($ft) = grep { $_->[6] eq 'T' } @$sl; if ($ft) { push @firstT, ($ft->[0]-$fs)/192; push @firstT0, $ft->[0]/192; }
  # deciles and D-open
  for my $s (@$sl) { my ($st,$du,$cls,$voices) = ($s->[0],$s->[1],$s->[6],$s->[3]); my $en = $st+$du;
    for my $d (0..9) { my $b0 = $fs + $span*$d/10; my $b1 = $fs + $span*($d+1)/10; my $o = (($en < $b1 ? $en : $b1) - ($st > $b0 ? $st : $b0)); next if $o <= 0;
      $decTot[$d] += $o; $decT[$d] += $o if $cls eq 'T'; $decD[$d] += $o if $cls eq 'D-open'; }
    my $ds = int(($st-$fs)*10/$span); $ds = 9 if $ds > 9; $decTots[$ds] += $du; $decTs[$ds] += $du if $cls eq 'T'; $decDs[$ds] += $du if $cls eq 'D-open';
    my $dm = int(($st+$du/2-$fs)*10/$span); $dm = 9 if $dm > 9; $decTotm[$dm] += $du; $decTm[$dm] += $du if $cls eq 'T'; $decDm[$dm] += $du if $cls eq 'D-open';
    if ($cls eq 'D-open') { $dopenTot += $du; $dopenN++; if ($voices <= 3) { $dopenLe3 += $du; $dopenLe3N++ }
      my @p = map { midi($_) } split / /, $s->[5]; my ($lo) = sort { $a <=> $b } @p; my %pcs; $pcs{$_ % 12}++ for @p; my @other = grep { $_ != $lo % 12 } keys %pcs;
      if (@other == 1) { my $iv = ($other[0] - $lo) % 12; if ($iv == 7) { $dopen5 += $du } elsif ($iv == 5) { $dopen4 += $du } else { $dopenOther += $du } } else { $dopenOther += $du } } }
  # cadence windows (time within the union of windows)
  for my $wd (@winDefs) { my ($name, $map, $lo, $hi) = @$wd; next unless $map->{$f}; my @iv = map { [$_+$lo, $_+$hi] } @{$map->{$f}};
    @iv = sort { $a->[0] <=> $b->[0] } @iv; my @m; for (@iv) { if (@m && $_->[0] <= $m[-1][1]) { $m[-1][1] = $_->[1] if $_->[1] > $m[-1][1] } else { push @m, [@$_] } }
    for my $s (@$sl) { my ($st,$en,$cls) = ($s->[0], $s->[0]+$s->[1], $s->[6]);
      for my $m (@m) { next if $m->[1] <= $st; last if $m->[0] >= $en; my $o = (($en < $m->[1] ? $en : $m->[1]) - ($st > $m->[0] ? $st : $m->[0])); next if $o <= 0; $win{$name}[1] += $o; $win{$name}[0] += $o if $cls eq 'T'; } } }
  # per-cadence mean of the T share in [t-192, t+192) (non-evaded suspension cadences), instead of the pooled share
  if ($cadNE{$f}) { for my $t (@{$cadNE{$f}}) { my ($tt, $tot) = (0,0); for my $s (@$sl) { my ($st,$en) = ($s->[0], $s->[0]+$s->[1]); next if $en <= $t-192; last if $st >= $t+192; my $o = (($en < $t+192 ? $en : $t+192) - ($st > $t-192 ? $st : $t-192)); next if $o <= 0; $tot += $o; $tt += $o if $s->[6] eq 'T'; } if ($tot) { push @{$winS{'per-cadence mean, ±192'}}, $tt/$tot } } }
  # slice-based cadence variants (non-evaded suspension cadences)
  if ($cadNE{$f}) { my @ct = sort { $a <=> $b } @{$cadNE{$f}};
    for my $s (@$sl) { my ($st,$du,$cls) = ($s->[0], $s->[1], $s->[6]); my $en = $st+$du; my $isT = $cls eq 'T' ? 1 : 0;
      my ($near, $contains, $starts, $startsAfter) = (0,0,0,0);
      for my $t (@ct) { last if $t > $en + 192; $near = 1 if abs($t-$st) <= 192; $contains = 1 if $st <= $t && $t < $en; $starts = 1 if $t == $st; $startsAfter = 1 if $st >= $t && $st < $t+192; }
      for my $v (['slice starts within ±192', $near], ['slice contains arrival', $contains], ['slice starts at arrival', $starts], ['slice starts in [t,t+192)', $startsAfter]) { next unless $v->[1];
        $winS{$v->[0]}[1] += $du; $winS{$v->[0]}[0] += $du*$isT; $winS{$v->[0]}[3]++; $winS{$v->[0]}[2] += $isT; } } }
  # chord changes inside blocks
  for my $b (@{$blocks{$f} || []}) { my ($bs,$be) = @$b; my @in = grep { $_->[0] >= $bs && $_->[0] < $be } @$sl;
    for my $i (1..$#in) { my ($pr,$cu) = ($in[$i-1],$in[$i]); next unless $cu->[6] eq 'T' && $pr->[6] eq 'T';
      my $chR = $cu->[7] ne $pr->[7]; my $chRQ = $chR || $cu->[8] ne $pr->[8];
      if ($chRQ) { $nchRQ++; $beatRQ{beatclass($cu->[2])}++; $beatRQ32v{ $is32 ? beatclass32($cu->[2]) : beatclass($cu->[2]) }++; }
      next unless $chR; $nchR++; my $bc = beatclass($cu->[2]); $beatR{$bc}++; $beatR32{$bc}++ if $is32;
      my ($lp) = sort { $a <=> $b } map { midi($_) } split / /, $pr->[5]; my ($lc) = sort { $a <=> $b } map { midi($_) } split / /, $cu->[5];
      my $d = $lc - $lp; my $ad = abs($d); my $k = $ad == 0 ? 'hold' : ($ad <= 2 ? 'step' : ($ad == 5 || $ad == 7 ? '4th/5th' : ($ad == 3 || $ad == 4 ? '3rd' : ($ad == 8 || $ad == 9 ? '6th' : ($ad % 12 == 0 ? 'octave' : "other($ad)")))));
      $bassR{$k}++; if ($d != 0) { $bassMoves++; $bassDesc++ if $d < 0 } } }
}

open my $S, '<', "$res/slices.csv" or die; $h = <$S>;
while (<$S>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($f,$st,$du,$beat,$voices,$att,$pitches,$cls,$root,$qual) = @c[0,1,2,4,5,6,7,9,11,10];
  my $k = $att >= 5 ? '5+' : $att; $kN{$k}++; $kT{$k}++ if $cls eq 'T';
  if (defined $curf && $f ne $curf) { die "file $f not contiguous" if $seen{$f}; process_file($curf, \@cur); @cur = (); }
  $curf = $f; $seen{$f} = 1; push @cur, [$st,$du,$beat,$voices,$att,$pitches,$cls,$root,$qual]; }
process_file($curf, \@cur); close $S;

print "\n7.3 P(T | Attacks = k):\n"; for my $k (sort { ($a eq '5+' ? 5 : $a) <=> ($b eq '5+' ? 5 : $b) } keys %kN) { printf "  k=%s  n %d  T %d  P %s\n", $k, $kN{$k}, $kT{$k}||0, p(($kT{$k}||0)/$kN{$k}); }
print "\n7.5 opening sonority class of first slice: ", join(', ', map { "$_=$openClass{$_} (".p($openClass{$_}/1319).")" } sort keys %openClass), "\n";
printf "first complete triad offset from first sound: n %d, median %s q, p90 %s, max %s;  from tick 0: median %s, p90 %s, max %s\n", scalar(@firstT), median(@firstT), pctl(0.9,@firstT), (sort { $b <=> $a } @firstT)[0], median(@firstT0), pctl(0.9,@firstT0), (sort { $b <=> $a } @firstT0)[0];
print "\nT share by decile (exact time split):   ", join(' ', map { sprintf('%d:%s', $_+1, p($decT[$_]/$decTot[$_])) } 0..9), "\n";
print "T share by decile (slice by start tick): ", join(' ', map { sprintf('%d:%s', $_+1, p($decTs[$_]/$decTots[$_])) } 0..9), "\n";
print "T share by decile (slice by midpoint):   ", join(' ', map { sprintf('%d:%s', $_+1, p($decTm[$_]/$decTotm[$_])) } 0..9), "\n";
print "D-open share by decile (exact):          ", join(' ', map { sprintf('%d:%s', $_+1, p($decD[$_]/$decTot[$_])) } 0..9), "\n";
print "D-open share by decile (by start tick):  ", join(' ', map { sprintf('%d:%s', $_+1, p($decDs[$_]/$decTots[$_])) } 0..9), "\n";
printf "\nD-open time: total %d ticks (%d slices); <=3 voices %s of time, %s of slices; voiced 5th above bass %s, 4th %s, other %s\n", $dopenTot, $dopenN, p($dopenLe3/$dopenTot), p($dopenLe3N/$dopenN), p($dopen5/$dopenTot), p($dopen4/$dopenTot), p($dopenOther/$dopenTot);
print "\nT share within cadence windows (time inside the window union; NE = non-evaded suspension cadences, n $ncadSNE):\n"; for my $wd (@winDefs) { my $n = $wd->[0]; next unless $win{$n}; printf "  %-26s window ticks %9d, T share %s\n", $n, $win{$n}[1], p($win{$n}[0]/$win{$n}[1]); }
print "T share, slice-based (NE):\n"; for my $n (sort keys %winS) { my $w = $winS{$n}; if ($n =~ /per-cadence/) { my $s = 0; $s += $_ for @$w; printf "  %-26s mean of per-cadence shares %s (n %d), median %s\n", $n, p($s/@$w), scalar(@$w), p(median(@$w)); next } printf "  %-26s time-weighted %s (ticks %d); slice-count %s (slices %d)\n", $n, p($w->[0]/$w->[1]), $w->[1], p($w->[2]/$w->[3]), $w->[3]; }
printf "\nchord changes inside blocks (root change): %d (sum of ChordChanges column %d); root-or-quality change: %d\n", $nchR, $sumcc, $nchRQ;
print "  beat class (root change; brief's definition beats 1,5 strong / 3,7 weak): ", join(', ', map { "$_=$beatR{$_} (".p($beatR{$_}/$nchR).")" } sort keys %beatR), "\n";
my $n32 = 0; $n32 += $_ for values %beatR32; printf "  of which in movements with bars shorter than 8 quarters (3/2, 2/2; %d movements): %d changes: %s\n", scalar(keys %file32), $n32, join(', ', map { "$_=$beatR32{$_}" } sort keys %beatR32);
my %b42; for (keys %beatR) { $b42{$_} = $beatR{$_} - ($beatR32{$_}||0) } my $n42 = $nchR - $n32; print "  4/2 movements only: ", join(', ', map { "$_=$b42{$_} (".p($b42{$_}/$n42).")" } sort keys %b42), "\n";
print "  beat class (root-or-quality change, brief's definition): ", join(', ', map { "$_=$beatRQ{$_} (".p($beatRQ{$_}/$nchRQ).")" } sort keys %beatRQ), "\n";
print "  beat class (root-or-quality change, 3/2 bars: strong = beat 1 only, weak = 3 and 5): ", join(', ', map { "$_=$beatRQ32v{$_} (".p($beatRQ32v{$_}/$nchRQ).")" } sort keys %beatRQ32v), "\n";
print "  block bass at root changes: ", join(', ', map { "$_=$bassR{$_} (".p($bassR{$_}/$nchR).")" } sort keys %bassR), "\n";
printf "  bass moves %d, descending %d = %s\n", $bassMoves, $bassDesc, p($bassDesc/$bassMoves);
